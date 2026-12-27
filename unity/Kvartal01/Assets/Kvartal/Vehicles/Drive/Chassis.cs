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
        /// <summary>Punctured tyre: rides on a smaller radius, grips less and drags.</summary>
        public bool Flat;
        public double Spin;
        public double Travel;
        public double LoadN;
        public double Slip;
        public double SlipRatio;
        public double SlipAngle;
        public int Surface;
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

        public DriveMode Mode { get; private set; } = DriveMode.Park;
        public double Steer;
        public double Gas;
        public double Brake;
        public bool Hand;
        public int Gear = 1;
        public double Rpm = 850.0;
        /// <summary>Forward speed in m/s (negative in reverse).</summary>
        public double Speed;
        public double Shift;
        public int Contacts;
        /// <summary>0 = sound, 1 = wrecked. Set by the host from impacts and bullet hits.</summary>
        public double EngineDamage;
        public bool EngineFailed => EngineDamage >= Spec.EngineFail;
        /// <summary>Share of engine torque left: full until the radiator goes, none once the engine fails.</summary>
        public double EnginePower => EngineFailed ? 0.0 : Mathf.Lerp(1.0, Spec.EngineLimp,
            Mathf.Clamp((EngineDamage - Spec.EngineHurt) / (Spec.EngineFail - Spec.EngineHurt), 0, 1));

        /// <summary>Body impact point, normal, impulse and slip for sound and camera.</summary>
        public event Action<Vector3, Vector3, double, double> Impact;
        /// <summary>Suspension bottoming point and travel speed.</summary>
        public event Action<Vector3, double> Bottomed;

        private double _rest;
        private double _hitDelay;
        private double _reverseDelay;
        // x = throttle, y = brake, z = steering
        private Vector3 _pedals = Vector3.Zero;
        private double _spinInput;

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
            _rest = 0;
            _pedals = Vector3.Zero;
            Hand = Mode == DriveMode.Park;
            Brake = 0;
            // A parked car sleeps instead of freezing: a collision wakes it and can push it.
            Body.Sleeping = Hand && Mathf.Length(Body.LinearVelocity) < 0.015 && Mathf.Length(Body.AngularVelocity) < 0.02;
        }

        /// <summary>Lets the air out of one tyre (hub order FL, RL, FR, RR) until <see cref="Reset"/>.</summary>
        public void Puncture(int wheel)
        {
            if (Wheels[wheel].Flat) return;
            Wheels[wheel].Flat = true;
            Body.Sleeping = false; // A parked car must settle onto the rim.
        }

        /// <summary>Clears controls, gear and damage after the host puts the car back on its wheels.</summary>
        public void Reset()
        {
            Steer = Gas = Shift = Speed = 0;
            Gear = 1;
            Rpm = 850;
            _reverseDelay = _hitDelay = _spinInput = 0;
            EngineDamage = 0;
            foreach (var w in Wheels)
            {
                w.Toe = w.Travel = w.Speed = w.Spin = w.Slip = w.LoadN = 0;
                w.Flat = false;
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

        private double Power(double dt)
        {
            var spec = Spec;
            double v = Math.Abs(Speed);
            double limit = spec.MaxSteerDeg * Math.PI / 180.0 / (1.0 + 0.009 * v * v);
            // A held key asks for full lock. Past the angle the tyres can follow, the car only slides.
            double reach = Math.Atan(spec.Wheelbase * spec.Grip[0] * 9.8 / Math.Max(1.0, v * v));
            limit = Math.Min(limit, reach + spec.SteerSlipDeg * Math.PI / 180.0);
            double target = -_pedals.Z * limit;
            double rate = Math.Abs(target) < Math.Abs(Steer) || target * Steer < 0 ? 2.1 : 1.33;
            Steer = Mathf.MoveToward(Steer, target, rate * dt / (1.0 + 0.055 * v));
            Shift = Math.Max(Shift - dt, 0);
            // Stop before reversing direction.
            double opposite = Gear > 0 ? _pedals.Y : _pedals.X;
            _reverseDelay = opposite > 0.12 && v < 0.16 && !Hand ? _reverseDelay + dt : 0.0;
            if (_reverseDelay > 0.36)
            {
                Gear = Gear > 0 ? -1 : 1;
                _reverseDelay = 0;
                Shift = 0.24;
                Brake = 0; // The other pedal is the brake now.
            }
            double pedal = Gear > 0 ? _pedals.Y : _pedals.X;
            // Keys are on or off; the brake pressure builds up and releases over a short time.
            Brake = Mode == DriveMode.Park ? 1 :
                Mathf.MoveToward(Brake, pedal, (pedal > Brake ? spec.BrakeApply : spec.BrakeRelease) * dt);
            Gas = Mathf.MoveToward(Gas, Brake < 0.01 ? (Gear > 0 ? _pedals.X : _pedals.Y) : 0.0, dt * 4.4);
            double factor = spec.FinalDrive * spec.Transfer;
            double ratio = (Gear < 0 ? spec.Reverse : spec.Gears[Gear - 1]) * factor;
            double shaft = v * 60.0 / (2.0 * Math.PI * spec.Radius);
            if (Gear > 0 && Shift <= 0)
            {
                if (Gear < spec.Gears.Length && shaft * ratio > 3050 + 1700 * Gas)
                {
                    Gear += 1;
                    Shift = 0.42;
                }
                else if (Gear > 1 && shaft * ratio < 1350 + 420 * Gas && shaft * factor * spec.Gears[Gear - 2] < 3550)
                {
                    Gear -= 1;
                    Shift = 0.36;
                }
            }
            double clutch = 1.0 - Mathf.Smoothstep(0, 0.28, Shift);
            // A dead engine only turns with the wheels in gear, so the needle falls to zero at rest.
            double desired = EngineFailed ? 0.0 : Math.Max(850 + Gas * 800, shaft * ratio + _spinInput);
            Rpm = Mathf.MoveToward(Rpm, Math.Min(6100, desired), dt * 7200);
            double drag = spec.EngineBrake * (1.0 - Gas) * Mathf.Smoothstep(1, 3, v) * Mathf.Sign(Speed);
            return (spec.Nm(Rpm) * EnginePower * Gas * Math.Sign(Gear) - drag) * ratio * spec.Efficiency * clutch / spec.Radius;
        }

        private static readonly double[] ProbeT = { 0.0, 0.39, -0.39, 0.74, -0.74, 0.0, 0.0 };

        private Vector3 PointVelocity(Vector3 point) =>
            Body.LinearVelocity + Vector3.Cross(Body.AngularVelocity, point - ToWorld(Spec.Com));

        private void Contact(Wheel w, Vector3 up, double dt)
        {
            var spec = Spec;
            Vector3 center = ToWorld(w.Hub);
            Vector3 side = Vector3.Cross(w.Heading, up);
            double best = -spec.Droop;
            double r = spec.Radius - (w.Flat ? spec.FlatDrop : 0.0);
            w.Touching = false;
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
            w.Travel = Mathf.Clamp(best, -spec.Droop, spec.Bump);
            w.LoadN = 0;
            if (!w.Touching) return;
            w.Surface = Ground.Surface(w.Point);
            int axle = w.Hub.Z > 0 ? 1 : 0;
            double rate = Mathf.Clamp((w.Travel - old) / dt, -1.8, 2.5);
            double mass = Body.Mass;
            double preload = mass * 9.8 * 0.5 * (0.5 + Mathf.Sign(w.Hub.Z) * spec.Com.Z / spec.Wheelbase);
            double stop = Math.Max(0, best - spec.Bump * 0.82);
            double spring = axle == 0 ? spec.Spring.X : spec.Spring.Y;
            w.LoadN = preload + spring * w.Travel + stop * spec.BumpStop;
            w.LoadN += rate * (rate > 0 ? spec.Compression : spec.Rebound);
            if (w.Travel > spec.Bump * 0.8 && old <= spec.Bump * 0.8 && rate > 0.7)
                Bottomed?.Invoke(w.Point, rate);
        }

        private void Tyre(Wheel w, Wheel opposite, double power, double dt)
        {
            var spec = Spec;
            double mass = Body.Mass;
            if (!w.Touching)
            {
                w.Slip = 0;
                w.SlipRatio = 0;
                w.SlipAngle = 0;
                w.Spin -= w.Speed * dt / spec.Radius;
                return;
            }
            bool front = w.Hub.Z < 0;
            double bar = (front ? spec.Antiroll.X : spec.Antiroll.Y) * (w.Travel - opposite.Travel);
            w.LoadN = Mathf.Clamp(w.LoadN + bar, 0, mass * 12.0);
            Vector3 f = Mathf.Normalized(Mathf.Slide(w.Heading, w.Normal));
            Vector3 side = Vector3.Cross(f, w.Normal);
            Vector3 vel = PointVelocity(w.Point);
            double vx = Mathf.Dot(vel, f);
            double vy = Mathf.Dot(vel, side);
            double share = front ? spec.FrontShare : 1.0 - spec.FrontShare;
            double drive = power * share * 0.5;
            double stopping = Brake * spec.Brakes * (front ? spec.Bias : 1.0 - spec.Bias) * 0.5;
            if (Hand && !front) stopping += spec.Handbrake * 0.5;
            bool hold = Hand || Brake > 0.01 || (Gas < 0.01 && Math.Abs(Speed) < 0.28);
            if (hold && Math.Abs(Speed) < 0.28) stopping = Math.Max(stopping, mass * 1.6);
            double limit = Math.Max(1, w.LoadN * spec.Grip[w.Surface] * (w.Flat ? spec.FlatGrip : 1.0));
            double rolling = (spec.Rolling[w.Surface] + (w.Flat ? spec.FlatRolling : 0.0)) * w.LoadN;
            // Near zero speed, cap force by the stopping impulse and compensate for slope.
            double normalMass = mass / Math.Max(Contacts, 1);
            double gravityF = -9.8 * normalMass * f.Y;       // gravity.dot(f), gravity = DOWN * 9.8 * m
            double gravityS = -9.8 * normalMass * side.Y;    // gravity.dot(side)
            double stopForce = vx * normalMass * 0.38 / dt + gravityF;
            double longitudinal = drive - Mathf.Clamp(stopForce, -stopping - rolling, stopping + rolling);
            double corner = spec.CornerStiffness * limit / Math.Max(2.0, Math.Abs(vx));
            double lateral = -vy * Math.Min(normalMass * 0.30 / dt, corner) - gravityS * Mathf.Clamp(1.0 - Math.Abs(vx), 0, 1);
            double usage = Math.Sqrt(longitudinal * longitudinal + lateral * lateral) / limit;
            double cap = limit * Mathf.Lerp(1, spec.Slide, Mathf.Smoothstep(1.0, 2.8, usage));
            var force = Mathf.LimitLength(new Vector2((float)longitudinal, (float)lateral), cap);
            w.Slip = Math.Max(0, usage - 0.85);
            double spin = Mathf.Clamp((longitudinal - force.X) / limit, -1, 1);
            w.Speed = vx + spin * Math.Min(9, Math.Abs(vx) + Gas * 4);
            if (Hand && !front) w.Speed = 0;
            w.SlipRatio = (w.Speed - vx) / Math.Max(0.8, Math.Max(Math.Abs(vx), Math.Abs(w.Speed)));
            w.SlipAngle = Math.Atan2(vy, Math.Max(0.8, Math.Abs(vx)));
            _spinInput += Math.Abs(w.Speed - vx) * share * 60.0 * Gas;
            Body.ApplyForce(w.Normal * (float)w.LoadN + f * force.X + side * force.Y, w.Point - Body.Position);
            w.Spin = Mathf.Wrap(w.Spin - w.Speed * dt / spec.Radius, -Math.PI, Math.PI);
        }

        /// <summary>One physics step (port of _physics_process). Call before the engine step.</summary>
        public void Step(double dt)
        {
            // Forces would wake a sleeping body, so a resting car gets none until input or a collision.
            if (Body.Sleeping) return;
            Vector3 up = Axis(Vector3.UnitY);
            Vector3 back = Axis(Vector3.UnitZ);
            Speed = -Mathf.Dot(Body.LinearVelocity, back);
            double drive = Power(dt);
            _spinInput = 0;
            Contacts = 0;
            foreach (var w in Wheels)
            {
                w.Angle = 0;
                if (w.Hub.Z < 0 && Math.Abs(Steer) > 0.0001)
                    w.Angle = Math.Atan(Spec.Wheelbase / (Spec.Wheelbase / Math.Tan(Steer) + w.Hub.X));
                w.Angle += w.Toe;
                w.Heading = -Mathf.Rotated(back, up, w.Angle);
                Contact(w, up, dt);
                Contacts += w.Touching ? 1 : 0;
            }
            for (int i = 0; i < 4; i++) Tyre(Wheels[i], Wheels[i ^ 2], drive, dt);
            Vector3 v = Body.LinearVelocity;
            Body.ApplyCentralForce(-v * (Mathf.Length(v) * 0.63f));
            _hitDelay = Math.Max(0, _hitDelay - dt);
            bool idle = _pedals == Vector3.Zero && Gas == 0 && Math.Abs(Steer) < 0.001;
            if (idle && Contacts >= 3 && Mathf.Length(Body.LinearVelocity) < 0.015 && Mathf.Length(Body.AngularVelocity) < 0.02)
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
                if ((side == 0 ? d0 : d1) >= Spec.TyreBurstDv) Puncture(side * 2);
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
