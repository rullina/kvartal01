using System;
using System.Numerics;

namespace Kvartal.Vehicles.Drive.Tests
{
    /// <summary>Плоскость-земля: точка и нормаль. Луч попадает, если начинается над плоскостью.</summary>
    public sealed class PlaneGround : IGroundProbe
    {
        public Vector3 Point = Vector3.Zero;
        public Vector3 Normal = Vector3.UnitY;
        public int SurfaceKind;

        public bool Raycast(Vector3 from, Vector3 to, out GroundRayHit hit)
        {
            hit = default;
            float a = Mathf.Dot(from - Point, Normal);
            float b = Mathf.Dot(to - Point, Normal);
            if (a < 0f || b > 0f || a == b) return false; // только сверху вниз, через плоскость
            float t = a / (a - b);
            hit.Position = from + (to - from) * t;
            hit.Normal = Normal;
            return true;
        }

        public int Surface(Vector3 point) => SurfaceKind;
    }

    /// <summary>
    /// Простое твёрдое тело для стенда (замена RigidBody3D/Jolt): масса, полный тензор инерции из двух боксов
    /// кузова, полунеявный Эйлер, гравитация 9,8, демпфирование вращения 0,22. Только колёсные силы держат машину.
    /// </summary>
    public sealed class RigidBodyStand : IChassisBody
    {
        public double Mass { get; }
        public Quaternion Rotation { get; set; } = Quaternion.Identity;
        private Vector3 _linear;
        /// <summary>Как в движке: задать скорость спящему телу значит разбудить его.</summary>
        public Vector3 LinearVelocity
        {
            get => _linear;
            set { _linear = value; if (value != Vector3.Zero) Sleeping = false; }
        }
        public Vector3 AngularVelocity { get; set; }
        public bool Sleeping { get; set; }
        public bool Frozen { get; set; }
        public double AngularDamp = 0.22;

        private readonly Vector3 _com;
        private Vector3 _comWorld;
        private readonly double[,] _inertia = new double[3, 3];
        private readonly double[,] _inverse = new double[3, 3];
        private Vector3 _force;
        private Vector3 _torque;

        public Vector3 Position => _comWorld - Vector3.Transform(_com, Rotation);

        public RigidBodyStand(DriveSpec spec, Vector3 position)
        {
            Mass = spec.Kg;
            _com = spec.Com;
            _comWorld = position + _com;
            BuildInertia(spec);
        }

        public void SetPosition(Vector3 position) => _comWorld = position + Vector3.Transform(_com, Rotation);

        private void BuildInertia(DriveSpec spec)
        {
            var s = spec.Size;
            // Те же два бокса, что у chassis.gd: нижний корпус и кабина.
            var boxes = new[]
            {
                (size: new Vector3(s.X, 0.66f, s.Z), at: new Vector3(0, 0.62f, 0)),
                (size: new Vector3(s.X * 0.91f, s.Y - 0.95f, s.Z * 0.66f), at: new Vector3(0, (s.Y + 0.95f) * 0.5f, s.Z * 0.10f)),
            };
            double volume = 0;
            foreach (var b in boxes) volume += (double)b.size.X * b.size.Y * b.size.Z;
            foreach (var b in boxes)
            {
                double m = Mass * ((double)b.size.X * b.size.Y * b.size.Z) / volume;
                double x = b.size.X, y = b.size.Y, z = b.size.Z;
                Vector3 d = b.at - _com;
                double d2 = (double)d.X * d.X + (double)d.Y * d.Y + (double)d.Z * d.Z;
                double[] diag = { m / 12 * (y * y + z * z), m / 12 * (x * x + z * z), m / 12 * (x * x + y * y) };
                double[] dv = { d.X, d.Y, d.Z };
                for (int i = 0; i < 3; i++)
                    for (int j = 0; j < 3; j++)
                        _inertia[i, j] += (i == j ? diag[i] + m * d2 : 0) - m * dv[i] * dv[j];
            }
            Invert3(_inertia, _inverse);
        }

        private static void Invert3(double[,] a, double[,] r)
        {
            double det = a[0, 0] * (a[1, 1] * a[2, 2] - a[1, 2] * a[2, 1])
                       - a[0, 1] * (a[1, 0] * a[2, 2] - a[1, 2] * a[2, 0])
                       + a[0, 2] * (a[1, 0] * a[2, 1] - a[1, 1] * a[2, 0]);
            r[0, 0] = (a[1, 1] * a[2, 2] - a[1, 2] * a[2, 1]) / det;
            r[0, 1] = (a[0, 2] * a[2, 1] - a[0, 1] * a[2, 2]) / det;
            r[0, 2] = (a[0, 1] * a[1, 2] - a[0, 2] * a[1, 1]) / det;
            r[1, 0] = (a[1, 2] * a[2, 0] - a[1, 0] * a[2, 2]) / det;
            r[1, 1] = (a[0, 0] * a[2, 2] - a[0, 2] * a[2, 0]) / det;
            r[1, 2] = (a[0, 2] * a[1, 0] - a[0, 0] * a[1, 2]) / det;
            r[2, 0] = (a[1, 0] * a[2, 1] - a[1, 1] * a[2, 0]) / det;
            r[2, 1] = (a[0, 1] * a[2, 0] - a[0, 0] * a[2, 1]) / det;
            r[2, 2] = (a[0, 0] * a[1, 1] - a[0, 1] * a[1, 0]) / det;
        }

        private static Vector3 Mul(double[,] m, Vector3 v) => new Vector3(
            (float)(m[0, 0] * v.X + m[0, 1] * v.Y + m[0, 2] * v.Z),
            (float)(m[1, 0] * v.X + m[1, 1] * v.Y + m[1, 2] * v.Z),
            (float)(m[2, 0] * v.X + m[2, 1] * v.Y + m[2, 2] * v.Z));

        public void ApplyForce(Vector3 force, Vector3 offset)
        {
            // offset от начала тела; момент считается относительно центра масс.
            Vector3 comOffset = Vector3.Transform(_com, Rotation);
            _force += force;
            _torque += Vector3.Cross(offset - comOffset, force);
        }

        public void ApplyCentralForce(Vector3 force) => _force += force;

        /// <summary>Один шаг движка: гравитация, интегрирование, сброс сил.</summary>
        public void Integrate(double dt)
        {
            if (Frozen || Sleeping)
            {
                _force = Vector3.Zero;
                _torque = Vector3.Zero;
                return;
            }
            float h = (float)dt;
            _force += new Vector3(0, (float)(-9.8 * Mass), 0);
            LinearVelocity += _force * (float)(1.0 / Mass) * h;
            var inv = Quaternion.Inverse(Rotation);
            Vector3 w = Vector3.Transform(AngularVelocity, inv);
            Vector3 t = Vector3.Transform(_torque, inv);
            Vector3 iw = Mul(_inertia, w);
            Vector3 alpha = Mul(_inverse, t - Vector3.Cross(w, iw));
            w += alpha * h;
            AngularVelocity = Vector3.Transform(w, Rotation) * (float)Math.Max(0.0, 1.0 - AngularDamp * dt);
            _comWorld += LinearVelocity * h;
            var spin = new Quaternion(AngularVelocity.X, AngularVelocity.Y, AngularVelocity.Z, 0f) * Rotation;
            Rotation = Quaternion.Normalize(new Quaternion(
                Rotation.X + 0.5f * h * spin.X, Rotation.Y + 0.5f * h * spin.Y,
                Rotation.Z + 0.5f * h * spin.Z, Rotation.W + 0.5f * h * spin.W));
            _force = Vector3.Zero;
            _torque = Vector3.Zero;
        }
    }

    /// <summary>Машина на стенде: шаг шасси, затем шаг тела, как порядок _physics_process и интегрирования в движке.</summary>
    public sealed class Rig
    {
        public readonly DriveSpec Spec;
        public readonly RigidBodyStand Body;
        public readonly Chassis Car;
        public readonly double Dt;
        public int Ticks;

        public Rig(DriveSpec spec, IGroundProbe ground, Vector3 at, double dt = 1.0 / 60.0, bool parked = false)
        {
            Spec = spec;
            Dt = dt;
            Body = new RigidBodyStand(spec, at);
            Car = new Chassis(spec, Body, ground);
            if (!parked) Car.ChangeMode(DriveMode.Script);
        }

        public void Tick()
        {
            Car.Step(Dt);
            Body.Integrate(Dt);
            Ticks++;
        }

        public void Run(int ticks)
        {
            for (int i = 0; i < ticks; i++) Tick();
        }
    }
}
