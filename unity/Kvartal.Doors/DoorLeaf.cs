using System;
using System.Collections.Generic;
using Kvartal.Contracts;

namespace Kvartal.Doors
{
    /// <summary>Initial velocities passed to the host when a door leaf comes off its hinges (RigidBody, 14 kg, 40 s).</summary>
    public struct KnockResult
    {
        public Vec3 LinearVelocity;
        public Vec3 AngularVelocity;
    }

    /// <summary>
    /// Scene-independent state machine from scripts/school/door_leaf.gd. States are closed, opening, open, closing and knocked off.
    /// The leaf swings away from the opener with smootherstep acceleration and deceleration. Closing pauses while the player
    /// is in its path. Fully open leaves use GhostLayer. The host handles meshes, colliders and particles.
    /// </summary>
    public sealed class DoorLeaf : ISurface
    {
        public static readonly double OpenAngle = 105.0 * Math.PI / 180.0;
        public const double SwingTimeOpen = 0.8;     // seconds for the full 105° swing
        public const double SwingTimeClose = 0.65;
        public const int SolidLayer = 1 << (CollisionLayers.World - 1);
        public const int GhostLayer = 1 << (CollisionLayers.DoorGhost - 1);        // a fully open leaf pushes nothing but the F ray still detects it

        public string SurfaceMeta => SurfaceKinds.Wood;
        public bool IsVehicle => false;

        public double Hp = 160.0;
        public bool Knocked;
        public double Width = 1.0;
        public double Height = 2.15;
        public Basis3 BasisW = Basis3.Identity;
        public Xf ClosedXf = new Xf(Basis3.Identity, Vec3.Zero);
        public Xf GlobalTransform = new Xf(Basis3.Identity, Vec3.Zero);
        public Vec3 Hinge = Vec3.Zero;               // world position of the hinge on the −X edge of the leaf
        public double Angle;                          // current angle about the hinge
        public double Target;
        public int CollisionLayer = SolidLayer;

        double _from;
        double _t = 1.0;                              // motion progress from 0 to 1 (1 means stationary)
        double _dur = 0.7;

        /// <summary>SchoolDoorLeaf.make takes the bottom of the doorway in world space (pos), basis b, width w and height h. The leaf is slightly smaller than the opening.</summary>
        public static DoorLeaf Make(Vec3 pos, Basis3 b, double w, double h)
        {
            var d = new DoorLeaf();
            d.Width = w - 0.04;
            d.Height = h - 0.03;
            d.BasisW = b;
            d.ClosedXf = new Xf(b, pos + new Vec3(0f, (float)(h * 0.5), 0f));
            d.GlobalTransform = d.ClosedXf;
            d.Hinge = d.ClosedXf.Mul(new Vec3((float)(-d.Width * 0.5), 0f, 0f));
            return d;
        }

        public bool IsOpen { get { return Math.Abs(Target) > 0.01; } }

        public bool IsMoving { get { return _t < 1.0 || Math.Abs(Angle - Target) > 0.002; } }

        /// <summary>Progress (0…1) and duration of the current motion for tests and debugging.</summary>
        public double Progress { get { return _t; } }
        public double Duration { get { return _dur; } }

        /// <summary>Swing the leaf on its hinges. Transform = rotation about the vertical hinge axis · closed transform.</summary>
        public void SetAngle(double a)
        {
            Angle = a;
            Basis3 r = Basis3.AroundY(a);
            // Transform3D(R, hinge) * Transform3D(I, -hinge) * closed
            Vec3 moved = ClosedXf.Origin - Hinge;
            GlobalTransform = new Xf(r.Mul(ClosedXf.Basis), r.Mul(moved) + Hinge);
        }

        /// <summary>Open or close instantly without sound or animation to set the initial state when building the school.</summary>
        public void OpenNow(Vec3 from)
        {
            Vec3 n = ClosedXf.Basis.Z;
            Target = n.Dot(from - Hinge) > 0.0f ? OpenAngle : -OpenAngle;
            _t = 1.0;
            SetAngle(Target);
            UpdateLayer();
        }

        public void CloseNow()
        {
            Target = 0.0;
            _t = 1.0;
            SetAngle(0.0);
            UpdateLayer();
        }

        /// <summary>Closed and moving leaves are solid. Fully open leaves let AI pass through because AI without navigation walks straight and would get stuck.</summary>
        void UpdateLayer()
        {
            CollisionLayer = (IsOpen && !IsMoving) ? GhostLayer : SolidLayer;
        }

        /// <summary>Toggle the leaf. It opens away from the caller's position (from).</summary>
        public void Toggle(Vec3 from, IDoorHost host)
        {
            if (Knocked)
                return;
            CollisionLayer = SolidLayer;
            if (IsOpen)
            {
                Go(0.0, SwingTimeClose);
                host.Play("door_creak", GlobalTransform.Origin, -2.0);
            }
            else
            {
                Vec3 n = ClosedXf.Basis.Z;
                float side = n.Dot(from - Hinge);
                Go(side > 0.0f ? OpenAngle : -OpenAngle, SwingTimeOpen);
                host.Play("door_open", GlobalTransform.Origin, -3.0);
            }
        }

        /// <summary>Start a smooth swing to angle a. Duration scales with the remaining distance.</summary>
        void Go(double a, double fullTime)
        {
            _from = Angle;
            Target = a;
            _t = 0.0;
            _dur = Math.Max(0.2, fullTime * Math.Abs(a - Angle) / OpenAngle);
        }

        /// <summary>Open a closed door for passing fighters or Yarik. Never interrupt the player closing it.</summary>
        public bool OpenFor(Vec3 from, IDoorHost host)
        {
            if (Knocked || IsOpen || IsMoving)
                return false;
            Toggle(from, host);
            return true;
        }

        /// <summary>Will a walker at pos with planar velocity v hit this leaf within the lookahead distance (ahead, in meters)?</summary>
        public bool WalkerAhead(Vec3 pos, Vec3 v, double ahead)
        {
            Vec3 l = GlobalTransform.ToLocal(pos);
            if (l.Y < -Height * 0.5 - 0.6 || l.Y > Height * 0.5 - 0.3)
                return false;                         // the walker's feet must be on this floor
            if (Math.Abs(l.Z) > ahead || Math.Abs(l.X) > Width * 0.5 + 0.3)
                return false;
            Vec3 lv = GlobalTransform.Basis.InverseMul(v);
            return l.Z * lv.Z < -0.05f;               // moving toward the plane of the leaf
        }

        /// <summary>Pause closing while the player is in the door's path to avoid pushing or trapping them.</summary>
        public bool Blocked(IEnumerable<Vec3> players)
        {
            foreach (Vec3 p in players)
            {
                Vec3 l = GlobalTransform.ToLocal(p + new Vec3(0f, 0.9f, 0f));
                if (Math.Abs(l.Z) < 0.5 && Math.Abs(l.X) < Width * 0.5 + 0.1 && Math.Abs(l.Y) < Height * 0.5 + 0.1)
                    return true;
            }
            return false;
        }

        /// <summary>Advance the leaf one _physics_process step.</summary>
        public void PhysicsStep(double dt, IEnumerable<Vec3> players, IDoorHost host)
        {
            if (Knocked || _t >= 1.0)
                return;                               // stationary (external code such as a test may set the angle)
            if (Target == 0.0 && Blocked(players))
                return;
            _t = Math.Min(1.0, _t + dt / _dur);
            double k = _t * _t * _t * (_t * (_t * 6.0 - 15.0) + 10.0);   // smootherstep gives a gentle start and stop
            SetAngle(Lerp(_from, Target, k));
            if (_t >= 1.0)
            {
                SetAngle(Target);
                if (Target == 0.0)
                    host.Play("door_shut", GlobalTransform.Origin, -2.0);
                UpdateLayer();
            }
        }

        static double Lerp(double a, double b, double t) { return a + (b - a) * t; }

        /// <summary>A bullet deals 30 damage by default. At hp ≤ 0 the door flies off in the bullet's direction. Returning false lets Ballistics draw the hole.</summary>
        /// <summary>Handle a bullet hit via the shared <see cref="BulletHitInfo"/> contract in Kvartal.Contracts.</summary>
        public bool BulletHit(BulletHitInfo info, IDoorHost host, IRandom random, out KnockResult knock)
        {
            if (info == null)
            {
                knock = default(KnockResult);
                return false;
            }
            return BulletHit(info.Damage, info.Position, info.Velocity, host, random, out knock);
        }

        public bool BulletHit(double damage, Vec3 position, Vec3 velocity, IDoorHost host, IRandom random, out KnockResult knock)
        {
            knock = default(KnockResult);
            if (Knocked)
                return false;
            Hp -= damage;
            host.Chips(position, 6);
            if (Hp <= 0.0)
                knock = KnockOut(velocity.Normalized(), host, random);
            return false;
        }

        /// <summary>Knock the leaf off its hinges along dir or the wall normal so it falls into the corridor. Return zero velocities if already detached.</summary>
        public KnockResult KnockOut(Vec3 dir, IDoorHost host, IRandom random)
        {
            if (Knocked)
                return default(KnockResult);
            Knocked = true;
            if (dir.Length < 0.1f)
                dir = -BasisW.Z * 1.0f;
            var r = new KnockResult();
            Vec3 flat = new Vec3(dir.X, 0f, dir.Z).Normalized();
            r.LinearVelocity = flat * (float)random.RandfRange(5.0, 8.0) + new Vec3(0f, 1.5f, 0f);
            float ax = (float)random.RandfRange(-2.0, 2.0), ay = (float)random.RandfRange(-1.0, 1.0), az = (float)random.RandfRange(-3.0, 3.0);
            r.AngularVelocity = new Vec3(ax, ay, az);
            host.Chips(GlobalTransform.Origin, 24);
            host.Play("fence", GlobalTransform.Origin, 2.0);
            host.Shake(0.15);
            return r;
        }
    }
}
