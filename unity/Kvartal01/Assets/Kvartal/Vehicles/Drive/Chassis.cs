using System;
using System.Collections.Generic;
using System.Numerics;
using Kvartal.Contracts;

namespace Kvartal.Vehicles.Drive
{
    public enum DriveMode { Park, Driver, Script }

    public sealed class Wheel
    {
        public Vector3 Hub;
        public Vector3 Point;
        public Vector3 Normal = Vector3.UnitY;
        public Vector3 Heading = -Vector3.UnitZ;
        public double Angle;
        /// <summary>Permanent wheel deflection after impact, rad.</summary>
        public double Toe;
        public double Spin;
        public double Travel;
        public double LoadN;
        public double Slip;
        public double SlipRatio;
        public double SlipAngle;
        public int Surface;
        // Fraction of soft ground under this loaded contact. Zero on a body support.
        public double Mud;
        public double MudSink, Rut, GroundSpeed;
        internal double ShearSpeed;
        internal bool Settling;
        public Vector3 MudPoint;
        public bool Touching;
        public double Speed;
    }

    /// <summary>
    /// Engine-independent chassis model ported from scripts/vehicles/drive/chassis.gd.
    /// Driver and script send pedal and steering inputs to the same body. The model probes the world via
    /// <see cref="IGroundProbe"/> and applies forces via <see cref="IChassisBody"/>. It models tire profile rays
    /// (7 probes per wheel), suspension with bump stops, an anti-roll bar and tire forces with a friction circle.
    /// Call <see cref="Step"/> before the engine's physics step, like Godot's _physics_process.
    /// </summary>
    public sealed class Chassis : ISurface
    {
        public static readonly int CollisionLayer = CollisionLayers.Vehicle;
        public static readonly int GroundMask = LayerMasks.WorldAndVehicle;

        public string SurfaceMeta => SurfaceKinds.Car;
        public bool IsVehicle => true;

        public readonly DriveSpec Spec;
        public readonly IChassisBody Body;
        public readonly IGroundProbe Ground;
        public readonly Wheel[] Wheels = new Wheel[4];
        public WheelSupportSet Supports { get; set; }
        public Func<Vector3, double> MudAt { get; set; }
        public Func<Vector3, double> RutAt { get; set; }
        public double MudDepthScale { get; set; } = 1;

        public void ClearMud()
        {
            foreach (var w in Wheels)
            {
                if (w.MudSink > 0)
                {
                    // Rebase the damper at J off. Let springs lift the resting car.
                    w.Travel = Math.Min(Spec.Bump, w.Travel + w.MudSink);
                    _rest = 0;
                    Body.Sleeping = false;
                }
                if (w.Mud > 0 || w.ShearSpeed != 0) w.Speed = w.GroundSpeed;
                MudContact.Release(w);
            }
        }

        public void RecheckMud()
        {
            foreach (var w in Wheels)
                if (w.MudSink > 0 || w.Mud > 0)
                {
                    _rest = 0;
                    Body.Sleeping = false;
                    return;
                }
        }

        private double TreadLimit(double radius)
        {
            double ratio = (Gear < 0 ? Spec.Reverse : Spec.Gears[Gear - 1]) * Spec.FinalDrive * (LowRange ? Spec.LowTransfer : Spec.Transfer);
            return 6100 * (2 * Math.PI / 60) * radius / Math.Max(1, ratio);
        }

        private bool Settling()
        {
            foreach (var w in Wheels) if (w.Settling) return true;
            return false;
        }

        public DriveMode Mode { get; private set; } = DriveMode.Park;
        public double Steer;
        public double Gas;
        public double Brake;
        public bool Hand;
        public int Gear = 1;
        public bool HasLowRange => Spec.LowTransfer > Spec.Transfer;
        public bool LowRange { get; private set; }
        public bool HasCenterLock => Spec.SelectableCenterLock && Spec.OpenAxleDifferentials && Spec.FrontShare == .5;
        public bool CenterLocked { get; private set; }

        public bool TryToggleCenterLock()
        {
            if (!HasCenterLock || !CanShiftTransfer || Gas > .01 || _pedals.X != _pedals.Y) return false;
            CenterLocked = !CenterLocked;
            BeginTransferShift();
            return true;
        }

        // Never queue a rejected shift. Speed is longitudinal and sampled on the last
        // step, so use the current body velocity even when sliding sideways.
        private bool CanShiftTransfer => Mode != DriveMode.Park && Shift <= 0 &&
            Body.LinearVelocity.LengthSquared() < 0.15f * 0.15f;

        public bool TryToggleRange()
        {
            if (!HasLowRange || !CanShiftTransfer) return false;
            LowRange = !LowRange;
            if (Gear > 0) Gear = 1;
            BeginTransferShift();
            return true;
        }

        private void BeginTransferShift()
        {
            _direction.Cancel();
            _spinInput = 0;
            Gas = 0;
            Shift = 0.32;
            Body.Sleeping = false;
            _rest = 0;
        }

        public double Rpm = 850.0;
        /// <summary>Forward speed in m/s (negative in reverse).</summary>
        public double Speed;
        public double Shift;
        public int Contacts;

        /// <summary>Body impact point, normal, impulse and slip for sound and camera.</summary>
        public event Action<Vector3, Vector3, double, double> Impact;
        /// <summary>Suspension bottoming point and travel speed.</summary>
        public event Action<Vector3, double> Bottomed;

        private double _rest;
        private double _hitDelay;
        private DirectionSelector _direction;
        // x = throttle, y = brake, z = steering
        private Vector3 _pedals = Vector3.Zero;
        private double _spinInput;
        private double _engineLoss;
        private double _pull;
        private int _flatMask;
        public const float FlatRadiusRatio = .82f;

        public Chassis(DriveSpec spec, IChassisBody body, IGroundProbe ground)
        {
            Spec = spec;
            Body = body;
            Ground = ground;
            for (int i = 0; i < 4; i++)
            {
                // Model order is front left, rear left, front right, rear right.
                float track = i % 2 == 0 ? spec.Tracks.X : spec.Tracks.Y;
                Wheels[i] = new Wheel
                {
                    Hub = new Vector3(track * (i < 2 ? -0.5f : 0.5f), (float)spec.Radius,
                        (float)(spec.Wheelbase * (i % 2 == 0 ? -0.5 : 0.5))),
                };
            }
            ChangeMode(DriveMode.Park);
        }

        private Vector3 Axis(Vector3 local) => Vector3.Transform(local, Body.Rotation);
        private Vector3 ToWorld(Vector3 local) => Body.Position + Axis(local);

        public void ChangeMode(DriveMode next)
        {
            Mode = next;
            _direction.Cancel();
            _rest = 0;
            _pedals = Vector3.Zero;
            Hand = Mode == DriveMode.Park;
            Brake = 0;
            // A parked car sleeps instead of freezing: a collision wakes it and can push it.
            Body.Sleeping = Hand && !Settling() && Mathf.Length(Body.LinearVelocity) < 0.015 && Mathf.Length(Body.AngularVelocity) < 0.02;
        }

        /// <summary>
        /// Replace the current damage. Engine loss ranges from 0 to 1 (failed), pull from -1 to 1
        /// (positive steers right). Flat tyre bits 0..3 correspond to FL, RL, FR, RR.
        /// </summary>
        public void SetDamage(double engineLoss, double pull, int flatMask)
        {
            _engineLoss = double.IsNaN(engineLoss) ? 0 : Mathf.Clamp(engineLoss, 0, 1);
            _pull = double.IsNaN(pull) ? 0 : Mathf.Clamp(pull, -1, 1);
            // Settle onto the rim once. Repeated hits must not keep waking a parked car.
            int next = flatMask & 15;
            if (_flatMask != next) Body.Sleeping = false;
            _flatMask = next;
        }

        /// <summary>Restore controls, gear and mechanics after the host puts the car back on its wheels.</summary>
        public void Reset()
        {
            ClearMud();
            SetDamage(0, 0, 0);
            Steer = Gas = Shift = Speed = 0;
            Gear = 1;
            LowRange = CenterLocked = false;
            Rpm = 850;
            _direction = default;
            _hitDelay = _spinInput = 0;
            // Park can sleep before the next probe. Discard samples from the old pose now.
            Contacts = 0;
            Vector3 forward = -Axis(Vector3.UnitZ);
            foreach (var w in Wheels)
            {
                w.Touching = false;
                w.Point = w.MudPoint = Vector3.Zero;
                w.Normal = Vector3.UnitY;
                w.Surface = default;
                w.Heading = forward;
                w.Angle = w.Toe = w.Travel = w.LoadN = 0;
                w.Speed = w.Spin = w.Slip = w.SlipRatio = w.SlipAngle = 0;
            }
            ChangeMode(Mode);
            Body.Sleeping = false;
        }

        public void Command(double accelerator, double stop, double turn, bool locked)
        {
            if (Mode == DriveMode.Park) return;
            _pedals = new Vector3((float)Mathf.Clamp(accelerator, 0, 1), (float)Mathf.Clamp(stop, 0, 1),
                (float)Mathf.Clamp(turn, -1, 1));
            Hand = locked;
            if (Body.Sleeping && _pedals != Vector3.Zero) Body.Sleeping = false;
        }

        private const double UpshiftTime = .42;
        private const double ClutchRamp = .28;
        private const float AirResistance = .63f;

        private bool CanPullNextLowGear(double nextRatio, double front, double rear)
        {
            if (Speed <= 0) return false;
            // With the centre open, an unloaded axle limits both ends even on level ground.
            double capacity = CenterLocked ? front + rear : 2 * Math.Min(front, rear);
            if (HasCenterLock && capacity <= 0) return false;
            // Use this step's loaded road plane. Body pitch alone includes acceleration squat.
            Vector3 normal = Vector3.Zero;
            double rolling = 0;
            foreach (var wheel in Wheels)
            {
                if (!wheel.Touching || wheel.LoadN <= 0) continue;
                normal += wheel.Normal * (float)wheel.LoadN;
                rolling += wheel.LoadN * Spec.Rolling[wheel.Surface] + MudContact.Resistance(wheel);
            }
            if (normal == Vector3.Zero) return false;
            double slope = Mathf.Normalized(Mathf.Slide(-Axis(Vector3.UnitZ), Mathf.Normalized(normal))).Y;
            if (slope <= 0) return true;

            // The smooth clutch ramp transmits half torque on average. Estimate road
            // speed when drive returns, then check the next gear at that lower rpm.
            double resistance = Body.Mass * 9.8 * slope + rolling + AirResistance * Speed * Speed;
            if (HasCenterLock && capacity <= resistance) return false;
            double coast = UpshiftTime - ClutchRamp * .5;
            double speed = Speed - resistance / Body.Mass * coast;
            double rpm = speed * 60 / (2 * Math.PI * Spec.Radius) * nextRatio;
            if (rpm < 1350 + 420 * Gas) return false;
            double torque = Spec.Nm(rpm) * Gas * (1 - _engineLoss) -
                Spec.EngineBrake * (1 - Gas) * Mathf.Smoothstep(1, 3, speed);
            return torque * nextRatio * Spec.Efficiency / Spec.Radius > resistance;
        }

        private void UpdateSteering(double dt)
        {
            var spec = Spec;
            double v = Math.Abs(Speed);
            double limit = spec.MaxSteerDeg * Math.PI / 180.0 / (1.0 + 0.009 * v * v);
            // A held key asks for full lock. Past the angle the tyres can follow, the car only slides.
            double reach = Math.Atan(spec.Wheelbase * spec.Grip[0] * 9.8 / Math.Max(1.0, v * v));
            limit = Math.Min(limit, reach + spec.SteerSlipDeg * Math.PI / 180.0);
            double target = -_pedals.Z * limit;
            // Fade in as the car rolls. Retain countersteering and the normal high-speed limit.
            if (_pull != 0)
                target = Mathf.Clamp(target - _pull * 0.18 * limit * Mathf.Smoothstep(0.25, 3, v), -limit, limit);
            Steer = SteeringResponse.Step(spec, Steer, target, limit, v, dt,
                Mode == DriveMode.Driver && _pedals.Z != 0);
        }

        private double Power(double dt, double frontLimit, double rearLimit)
        {
            var spec = Spec;
            double v = Math.Abs(Speed);
            Shift = Math.Max(Shift - dt, 0);
            double drivePedal = Gear > 0 ? _pedals.X : _pedals.Y;
            double pedal = Gear > 0 ? _pedals.Y : _pedals.X;
            if (_direction.TryChange(dt, Body.LinearVelocity.Length(), drivePedal, pedal, Hand, _engineLoss == 1))
            {
                Gear = Gear > 0 ? -1 : 1;
                Shift = 0.24;
                Brake = 0;
                pedal = drivePedal;
            }
            // Keys are on or off; the brake pressure builds up and releases over a short time.
            Brake = Mode == DriveMode.Park ? 1 :
                Mathf.MoveToward(Brake, pedal, (pedal > Brake ? spec.BrakeApply : spec.BrakeRelease) * dt);
            // A failed engine coasts on tyre and air resistance. Keep both brakes available.
            if (_engineLoss == 1)
            {
                Rpm = Gas = 0;
                return 0;
            }
            // Release the drivetrain as soon as the driver brakes. Otherwise the throttle
            // decay can overpower the first brake steps, especially in low range.
            bool braking = Hand || Brake >= 0.01;
            Gas = braking ? 0 :
                Mathf.MoveToward(Gas, Gear > 0 ? _pedals.X : _pedals.Y, dt * 4.4);
            double factor = spec.FinalDrive * (LowRange ? spec.LowTransfer : spec.Transfer);
            double ratio = (Gear < 0 ? spec.Reverse : spec.Gears[Gear - 1]) * factor;
            double shaft = v * 60.0 / (2.0 * Math.PI * spec.Radius);
            if (Gear > 0 && Shift <= 0)
            {
                if (!braking && Gear < spec.Gears.Length && shaft * ratio > 3050 + 1700 * Gas &&
                    (!LowRange || CanPullNextLowGear(spec.Gears[Gear] * factor, frontLimit, rearLimit)))
                {
                    Gear += 1;
                    Shift = UpshiftTime;
                }
                else if (Gear > 1 && shaft * ratio < 1350 + 420 * Gas && shaft * factor * spec.Gears[Gear - 2] < 3550)
                {
                    Gear -= 1;
                    Shift = 0.36;
                }
                // Start matching the selected low gear as soon as the clutch opens.
                if (LowRange && Shift > 0) ratio = spec.Gears[Gear - 1] * factor;
            }
            double clutch = 1.0 - Mathf.Smoothstep(0, ClutchRamp, Shift);
            // In low range a rollback against the selected drive direction
            // slips the clutch. Reverse road speed must not rev the engine to
            // its torque cut while the driver is trying to climb.
            double desired = Math.Max(850 + Gas * 800, shaft * ratio + _spinInput);
            if (LowRange && Gas > 0 && Gear * Speed < 0)
            {
                var peak = spec.Torque[0];
                foreach (var sample in spec.Torque)
                    if (sample.Y > peak.Y) peak = sample;
                desired = Math.Min(desired, peak.X);
            }
            Rpm = Mathf.MoveToward(Rpm, Math.Min(6100, desired), dt * 7200);
            double drag = spec.EngineBrake * (1.0 - Gas) * Mathf.Smoothstep(1, 3, v) * Mathf.Sign(Speed);
            double torque = spec.Nm(Rpm) * Gas * Math.Sign(Gear) * (1 - _engineLoss);
            return (torque - drag) * ratio * spec.Efficiency * clutch / spec.Radius;
        }

        private static readonly double[] ProbeT = { 0.0, 0.39, -0.39, 0.74, -0.74, 0.0, 0.0 };

        private Vector3 PointVelocity(Vector3 point) =>
            Body.LinearVelocity + Vector3.Cross(Body.AngularVelocity, point - ToWorld(Spec.Com));

        private void Contact(Wheel w, Vector3 up, double dt, bool flat, int index)
        {
            var spec = Spec;
            Vector3 center = ToWorld(w.Hub);
            Vector3 side = Vector3.Cross(w.Heading, up);
            double best = -spec.Droop;
            double r = AxleTorque.Radius(spec, flat);
            w.Touching = false;
            w.Mud = 0;
            bool onBody = false;
            // Tire profile envelope. Subtract arc height at the front and rear.
            // Account for rounded sidewalls at the shoulders.
            for (int i = 0; i < 7; i++)
            {
                double t = ProbeT[i];
                Vector3 offset = w.Heading * (float)(r * t);
                double lift = r * (1.0 - Math.Sqrt(1.0 - t * t));
                if (i >= 5)
                {
                    offset = side * (float)(spec.HalfWidth * (i == 5 ? 1 : -1));
                    lift = 0.018;
                }
                Vector3 from = center + offset + up * 0.16f;
                Vector3 to = center + offset - up * (float)(r + spec.Droop - lift);
                if (!Ground.Raycast(from, to, out var hit) || Mathf.Dot(hit.Normal, up) < 0.45) continue;
                double x = r - Mathf.Dot(center - hit.Position, up) - lift;
                if (x <= best) continue;
                best = x;
                w.Touching = true;
                w.Normal = hit.Normal;
                w.Point = hit.Position;
            }
            // Choose one support before spring, damping, bump stop and anti-roll.
            if (Supports != null &&
                Supports.TrySupport(index, center, w.Heading, up, r, spec.HalfWidth, best, out var hitBody))
            {
                best = hitBody.Travel;
                onBody = true;
                w.Touching = true;
                w.Normal = hitBody.Normal;
                w.Point = hitBody.Point;
            }
            // Vertical obstacle beside the sidewall, including low curbs.
            Vector3 shoulder = center + up * (float)(w.Travel - r * 0.72);
            Vector3 outward = side * (float)Mathf.Sign(w.Hub.X);
            if (Ground.Raycast(shoulder, shoulder + outward * (float)spec.HalfWidth, out var edge)
                && Mathf.Dot(edge.Normal, outward) < -0.6)
            {
                double depth = spec.HalfWidth - Mathf.DistanceTo(shoulder, edge.Position);
                double push = Mathf.Clamp(depth * 46000 + Mathf.Dot(PointVelocity(edge.Position), outward) * 1500, 0, Body.Mass * 4);
                Body.ApplyForce(edge.Normal * (float)push, edge.Position - Body.Position);
            }
            double old = w.Travel;
            double previousLoad = w.LoadN;
            w.LoadN = 0;
            if (!w.Touching)
            {
                w.Travel = -spec.Droop;
                MudContact.Release(w);
                return;
            }
            w.Surface = Ground.Surface(w.Point);
            int axle = w.Hub.Z > 0 ? 1 : 0;
            double mass = Body.Mass;
            double preload = mass * 9.8 * 0.5 * (0.5 + Mathf.Sign(w.Hub.Z) * spec.Com.Z / spec.Wheelbase);
            w.Rut = 0;
            if (onBody) MudContact.Release(w);
            else
            {
                // Keep the track on the actual hub path even when the winning ray
                // changes shoulder. Never lower an obstacle or a body support.
                w.MudPoint = center - up * (float)(r - best);
                if (MudAt != null && w.Normal.Y > .72f && up.Y > .45f)
                    w.Mud = Mathf.Clamp(MudAt(w.MudPoint), 0, 1);
                if (w.Mud > 0 && RutAt != null) w.Rut = Mathf.Clamp(RutAt(w.MudPoint), 0, 1);
                if (w.Mud > 0 || w.MudSink > 0)
                    best = MudContact.Support(w, previousLoad, preload, best, spec.Droop, MudDepthScale, dt);
            }
            w.Travel = Mathf.Clamp(best, -spec.Droop, spec.Bump);
            double rate = Mathf.Clamp((w.Travel - old) / dt, -1.8, 2.5);
            double stop = Math.Max(0, best - spec.Bump * 0.82);
            double spring = axle == 0 ? spec.Spring.X : spec.Spring.Y;
            w.LoadN = preload + spring * w.Travel + stop * spec.BumpStop;
            w.LoadN += rate * (rate > 0 ? spec.Compression : spec.Rebound);
            if (w.Travel > spec.Bump * 0.8 && old <= spec.Bump * 0.8 && rate > 0.7)
                Bottomed?.Invoke(w.Point, rate);
        }

        private bool IsFlat(int index) => (_flatMask & (1 << index)) != 0;

        private double AxleLimit(int left)
        {
            int right = left ^ 2;
            return AxleTorque.LimitN(Spec, Wheels[left], IsFlat(left), Wheels[right], IsFlat(right));
        }

        private (double Left, double Right) AxleForces(int left, double demand, double limit)
        {
            if (!Spec.OpenAxleDifferentials) return (demand * .5, demand * .5);
            double nm = Mathf.Clamp(demand, -limit, limit) * Spec.Radius * .5;
            return (nm / AxleTorque.Radius(Spec, IsFlat(left)), nm / AxleTorque.Radius(Spec, IsFlat(left ^ 2)));
        }

        // Estimate unloaded tread for rendering only. No contact means no
        // traction, engine feedback, skid effects or mud displacement.
        private double UnloadedTread(int index, double radius, double demand, double dt)
        {
            if (Brake >= .01 || (Hand && (index & 1) != 0)) return 0;
            double target = Speed;
            if (Gas >= .01 && demand * Gear > 0)
            {
                // A locked centre can turn freely only if both axles have a
                // free wheel. Otherwise use the road speed of the driven pair.
                int first = CenterLocked ? index & 1 : 0;
                int step = CenterLocked ? 2 : 1;
                int free = 0;
                for (int i = first; i < Wheels.Length; i += step)
                    if (Wheels[i].LoadN <= 0) ++free;
                if (!CenterLocked || Wheels[index ^ 1].LoadN <= 0 || Wheels[index ^ 3].LoadN <= 0)
                {
                    // Carrier speed is the mean shaft speed. Approximate loaded
                    // tyre speed with chassis speed and share the excess evenly.
                    int sign = Math.Sign(Gear);
                    double carrier = TreadLimit(Spec.Radius) * Rpm / 6100;
                    double excess = Math.Max(0, carrier - sign * Speed);
                    target += sign * excess * (Wheels.Length / step) / free * Gas;
                }
            }
            return Mathf.Lerp(Wheels[index].Speed, target * radius / Spec.Radius, 1 - Math.Exp(-dt / .10));
        }

        private void Tyre(int index, double drive, double dt, double axleDemand, double loadSum, double delivered)
        {
            var spec = Spec;
            Wheel w = Wheels[index];
            bool flat = IsFlat(index);
            double mass = Body.Mass;
            double radius = AxleTorque.Radius(spec, flat);
            bool front = w.Hub.Z < 0;
            if (!w.Touching || w.LoadN <= 0)
            {
                w.Mud = 0;
                w.Slip = 0;
                w.SlipRatio = 0;
                w.SlipAngle = 0;
                // Do not restart the unloaded tread while the car is overturned.
                if (Axis(Vector3.UnitY).Y < .25f) w.Speed = 0;
                else if (HasCenterLock) w.Speed = UnloadedTread(index, radius, axleDemand, dt);
                w.Spin = Mathf.Wrap(w.Spin - w.Speed * dt / radius, -Math.PI, Math.PI);
                return;
            }
            Vector3 f = Mathf.Normalized(Mathf.Slide(w.Heading, w.Normal));
            Vector3 side = Vector3.Cross(f, w.Normal);
            Vector3 vel = PointVelocity(w.Point);
            double vx = Mathf.Dot(vel, f);
            double vy = Mathf.Dot(vel, side);
            double share = front ? spec.FrontShare : 1.0 - spec.FrontShare;
            double stopping = Brake * spec.Brakes * (front ? spec.Bias : 1.0 - spec.Bias) * 0.5;
            if (Hand && !front) stopping += spec.Handbrake * 0.5;
            bool hold = Hand || Brake > 0.01 || (Gas < 0.01 && Math.Abs(Speed) < 0.28);
            // At rest the downhill tyres carry more weight. Equal force on the
            // light tyres could exhaust their grip while the other pair stayed idle.
            double normalMass = mass / Math.Max(Contacts, 1);
            double gravityMass = normalMass;
            double brakeRate = .38 / dt;
            if (hold && Math.Abs(Speed) < 0.28 && loadSum > 0)
            {
                gravityMass = mass * w.LoadN / loadSum;
                // Brake demand sets the sliding grip near the static limit.
                // Preserve the 50 Hz response per second in low range, capped
                // at one velocity correction for a long simulation step.
                if (LowRange) brakeRate = Math.Min(.38 * 50, 1 / dt);
                // Balance the service brake by load at walking speed. Light
                // pedal pressure in low range cannot supply a full hill hold.
                stopping = LowRange && !Hand ? Brake * spec.Brakes * w.LoadN / loadSum :
                    Math.Max(stopping, gravityMass * 6.4);
            }
            double limit = Math.Max(1, w.LoadN * spec.Grip[w.Surface]);
            double rolling = spec.Rolling[w.Surface] * w.LoadN;
            w.GroundSpeed = vx;
            if (w.Mud > 0) limit = w.LoadN * MudContact.Grip(spec.Grip[w.Surface], w.Mud);
            if (flat)
            {
                limit *= AxleTorque.FlatGripRatio;
                rolling += 0.105 * w.LoadN;
            }
            // Near zero speed, cap force by the stopping impulse and compensate for slope.
            double gravityF = -9.8 * gravityMass * f.Y;
            double gravityS = -9.8 * gravityMass * side.Y;
            // Near a standstill, rolling resistance opposes impending motion.
            // Gravity alone would make it push a driven car uphill on every step.
            double pending = gravityF;
            if (LowRange && !hold && delivered * f.Y > 0 && loadSum > 0)
                pending = (delivered - 9.8 * mass * f.Y) * w.LoadN / loadSum;
            double stopForce = vx * normalMass * brakeRate + pending;
            double longitudinal = drive - Mathf.Clamp(stopForce, -stopping - rolling, stopping + rolling);
            double corner = spec.CornerStiffness * limit / Math.Max(2.0, Math.Abs(vx));
            double lateral = -vy * Math.Min(normalMass * 0.30 / dt, corner) - gravityS * Mathf.Clamp(1.0 - Math.Abs(vx), 0, 1);
            double usage = Math.Sqrt(longitudinal * longitudinal + lateral * lateral) / limit;
            double cap = limit * Mathf.Lerp(1, spec.Slide, Mathf.Smoothstep(1.0, 2.8, usage));
            var force = Mathf.LimitLength(new Vector2((float)longitudinal, (float)lateral), cap);
            w.Slip = Math.Max(0, usage - 0.85);
            double spin = Mathf.Clamp((longitudinal - force.X) / limit, -1, 1);
            double slipRange = Math.Min(9, Math.Abs(vx) + Gas * 4);
            w.Speed = vx + spin * slipRange;
            if (w.Mud > 0 || w.ShearSpeed != 0)
            {
                // An open axle already clipped both shafts. Only an actually saturated
                // contact may turn its own unmet demand into wheel acceleration.
                double missed = 0;
                if (spec.OpenAxleDifferentials && Math.Abs(drive) >= limit * .995)
                {
                    double wanted = axleDemand * .5 * spec.Radius / radius;
                    missed = Math.Sign(drive) * Math.Max(0, Math.Abs(wanted) - Math.Abs(drive));
                }
                w.Speed = MudContact.Tread(w, vx, drive, longitudinal - force.X + missed, w.Speed,
                    Hand || Brake > .01 || Gas < .01 || drive * Gear <= 0, dt, TreadLimit(radius));
            }
            if (Hand && !front) w.Speed = 0;
            // Only the solver speed feeds the engine and next step's drive force.
            _spinInput += Math.Abs(w.Speed - vx) * share * 60.0 * Gas;
            if (spec.OpenAxleDifferentials && !Hand && Brake == 0 && Gas >= .01 && drive * Gear > 0 &&
                DryAxleSpin.IsLimiting(w, drive, limit))
            {
                double wanted = axleDemand * .5 * spec.Radius / radius;
                w.Speed = DryAxleSpin.Tread(w, drive, wanted, limit, slipRange, TreadLimit(radius));
            }
            w.SlipRatio = (w.Speed - vx) / Math.Max(0.8, Math.Max(Math.Abs(vx), Math.Abs(w.Speed)));
            w.SlipAngle = Math.Atan2(vy, Math.Max(0.8, Math.Abs(vx)));
            if (w.Mud > 0) force.X -= (float)MudContact.Drag(w, vx, normalMass, dt);
            Body.ApplyForce(w.Normal * (float)w.LoadN + f * force.X + side * force.Y, w.Point - Body.Position);
            w.Spin = Mathf.Wrap(w.Spin - w.Speed * dt / radius, -Math.PI, Math.PI);
        }

        /// <summary>One physics step (port of _physics_process). Call before the engine step.</summary>
        public void Step(double dt)
        {
            // Forces would wake a sleeping body, so a resting car gets none until input or a collision.
            Supports?.BeginStep();
            if (Body.Sleeping)
            {
                // The suspension retains its parked pose, but no new surface was sampled.
                foreach (var wheel in Wheels)
                {
                    wheel.Mud = wheel.Rut = wheel.GroundSpeed = wheel.ShearSpeed = 0;
                    if (MudAt == null) MudContact.Release(wheel);
                }
                return;
            }
            Supports?.Prepare?.Invoke();
            Vector3 up = Axis(Vector3.UnitY);
            Vector3 back = Axis(Vector3.UnitZ);
            Speed = -Mathf.Dot(Body.LinearVelocity, back);
            UpdateSteering(dt);
            Contacts = 0;
            for (int i = 0; i < Wheels.Length; i++)
            {
                Wheel w = Wheels[i];
                w.Angle = 0;
                if (w.Hub.Z < 0 && Math.Abs(Steer) > 0.0001)
                    w.Angle = Math.Atan(Spec.Wheelbase / (Spec.Wheelbase / Math.Tan(Steer) + w.Hub.X));
                w.Angle += w.Toe;
                w.Heading = -Mathf.Rotated(back, up, w.Angle);
                Contact(w, up, dt, IsFlat(i), i);
                Contacts += w.Touching ? 1 : 0;
            }
            // Finalize both contact loads before limiting either half-shaft.
            double loadSum = 0;
            for (int i = 0; i < Wheels.Length; i++)
            {
                Wheel w = Wheels[i];
                if (!w.Touching) continue;
                double bar = (w.Hub.Z < 0 ? Spec.Antiroll.X : Spec.Antiroll.Y) * (w.Travel - Wheels[i ^ 2].Travel);
                w.LoadN = Mathf.Clamp(w.LoadN + bar, 0, Body.Mass * 12.0);
                loadSum += w.LoadN;
                if (w.LoadN < MudContact.MinLoad) MudContact.Release(w);
            }
            // Decide the gear only after the current support and anti-roll loads are known.
            double frontLimit = Spec.OpenAxleDifferentials ? AxleLimit(0) : 0;
            double rearLimit = Spec.OpenAxleDifferentials ? AxleLimit(1) : 0;
            double drive = Power(dt, frontLimit, rearLimit);
            _spinInput = 0;
            double frontDemand = drive * Spec.FrontShare;
            double rearDemand = drive * (1.0 - Spec.FrontShare);
            if (HasCenterLock)
            {
                if (CenterLocked)
                {
                    double transfer = AxleTorque.TransferN(frontDemand, frontLimit, rearLimit);
                    frontDemand -= transfer;
                    rearDemand += transfer;
                }
                else
                {
                    // Equal torque with a free centre. Keep the actual demand for
                    // tread speed, but cap both outputs at the weaker axle.
                    frontLimit = rearLimit = Math.Min(frontLimit, rearLimit);
                }
            }
            var front = AxleForces(0, frontDemand, frontLimit);
            var rear = AxleForces(1, rearDemand, rearLimit);
            double delivered = front.Left + front.Right + rear.Left + rear.Right;
            Tyre(0, front.Left, dt, frontDemand, loadSum, delivered);
            Tyre(1, rear.Left, dt, rearDemand, loadSum, delivered);
            Tyre(2, front.Right, dt, frontDemand, loadSum, delivered);
            Tyre(3, rear.Right, dt, rearDemand, loadSum, delivered);
            if (Supports != null)
                for (int i = 0; i < Wheels.Length; i++) Supports.Load(i, Wheels[i].LoadN, dt, Wheels[i].Travel);
            Vector3 v = Body.LinearVelocity;
            Body.ApplyCentralForce(-v * (Mathf.Length(v) * AirResistance));
            _hitDelay = Math.Max(0, _hitDelay - dt);
            bool idle = _pedals == Vector3.Zero && Gas == 0 && Math.Abs(Steer) < 0.001;
            if (idle && !Settling() && Contacts >= 3 && Mathf.Length(Body.LinearVelocity) < 0.015 && Mathf.Length(Body.AngularVelocity) < 0.02)
            {
                _rest += dt;
                if (_rest > 0.5)
                {
                    if (Mode == DriveMode.Park || Contacts == 4) Body.Sleeping = true;
                }
            }
            else
            {
                _rest = 0;
            }
        }

        /// <summary>
        /// Processes body contacts per step (port of _integrate_forces). Accumulates impulses separately for each
        /// front hub (toe angle) and emits <see cref="Impact"/> at least 0.16 s apart.
        /// </summary>
        public void OnBodyContacts(IReadOnlyList<BodyContact> contacts)
        {
            if (contacts.Count == 0) return;
            Quaternion inverse = Quaternion.Inverse(Body.Rotation);
            double mass = Body.Mass;
            double d0 = 0, d1 = 0;
            foreach (var c in contacts)
            {
                Vector3 point = Vector3.Transform(c.Point - Body.Position, inverse);
                Vector3 n = Vector3.Transform(c.Normal, inverse);
                double normalDv = Math.Abs(Mathf.Dot(c.Impulse, c.Normal)) / mass;
                if (normalDv > 0.0)
                {
                    var delta = FrontImpact(point, n, normalDv);
                    d0 += delta.X;
                    d1 += delta.Y;
                }
                // The audio cooldown must never suppress the next physical impact.
                if (_hitDelay > 0) continue;
                double sliding = Mathf.Length(Mathf.Slide(c.RelativeVelocity, c.Normal));
                if (Mathf.Length(c.Impulse) < 30 && sliding < 1.5) continue;
                Impact?.Invoke(c.Point, c.Normal, Mathf.Length(c.Impulse), sliding);
                _hitDelay = 0.16;
            }
            for (int side = 0; side < 2; side++)
            {
                double amount = Mathf.Smoothstep(Spec.ToeThreshold, Spec.ToeSevere, side == 0 ? d0 : d1);
                if (amount <= 0) continue;
                var w = Wheels[side * 2];
                double limit = Spec.ToeLimitDeg * Math.PI / 180.0;
                w.Toe = -Mathf.Sign(w.Hub.X) * Math.Min(limit, Math.Abs(w.Toe) + amount * limit);
            }
        }

        /// <summary>
        /// A bumper corner or fender hit loads the nearest hub. Center hits, roof hits and
        /// vertical loads do not bend the tie rod. Both point and normal use vehicle axes.
        /// </summary>
        public Vector2 FrontImpact(Vector3 point, Vector3 normal, double normalDv)
        {
            int side = point.X > 0 ? 1 : 0;
            Vector3 hub = Wheels[side * 2].Hub;
            Vector3 offset = Vector3.Abs(point - hub);
            double lateral = Mathf.Smoothstep(0.25, 0.82, Math.Abs(point.X / hub.X));
            double along = 1.0 - Mathf.Smoothstep(0.65, 1.1, offset.Z);
            double height = 1.0 - Mathf.Smoothstep(0.42, 0.97, offset.Y);
            double horizontal = Math.Sqrt((double)normal.X * normal.X + (double)normal.Z * normal.Z);
            float value = (float)(normalDv * lateral * along * height * horizontal);
            return side == 0 ? new Vector2(value, 0) : new Vector2(0, value);
        }
    }
}
