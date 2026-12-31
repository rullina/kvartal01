using System;
using System.Numerics;

namespace Kvartal.Vehicles.Drive.Tests
{
    internal static class AxleTorqueTests
    {
        // Fixed body over four independent pads. At rest on level ground, -Fz
        // isolates tractive force without rolling resistance or chassis drag.
        internal sealed class Stand : IChassisBody, IGroundProbe
        {
            private readonly PlaneGround pad = new PlaneGround();
            public readonly Chassis Car;
            public readonly double[] Force = new double[4]; // FL, RL, FR, RR
            public int Air, Grass;
            public float RightFrontHeight;
            public double Mass { get; }
            public Vector3 Position => Vector3.Zero;
            public Quaternion Rotation { get; set; } = Quaternion.Identity;
            public Vector3 LinearVelocity { get; set; }
            public Vector3 AngularVelocity { get; set; }
            public bool Sleeping { get; set; }

            public Stand(DriveSpec spec)
            {
                Mass = spec.Kg;
                Car = new Chassis(spec, this, this);
                Car.ChangeMode(DriveMode.Script);
                Car.Command(1, 0, 0, false);
            }

            private static int Index(Vector3 p) => (p.X > 0 ? 2 : 0) + (p.Z > 0 ? 1 : 0);

            public bool Raycast(Vector3 from, Vector3 to, out GroundRayHit hit)
            {
                int i = Index(from);
                hit = default;
                pad.Point = i == 2 ? RightFrontHeight * Vector3.UnitY : Vector3.Zero;
                return (Air & (1 << i)) == 0 && pad.Raycast(from, to, out hit);
            }

            public int Surface(Vector3 p) =>
                (int)((Grass & (1 << Index(p))) == 0 ? DriveSurface.Dry : DriveSurface.Grass);

            public void ApplyForce(Vector3 force, Vector3 offset) => Force[Index(offset)] -= force.Z;
            public void ApplyCentralForce(Vector3 force) { }

            public void Run(int ticks = 60)
            {
                for (int i = 0; i < ticks; i++)
                {
                    Array.Clear(Force, 0, Force.Length);
                    Car.Step(1.0 / 60);
                }
            }
        }

        private static bool Near(double a, double b) => Math.Abs(a - b) < .01;

        public static void Run(TestContext t)
        {
            var spec = DriveSpec.Niva();
            t.Check(!spec.OpenAxleDifferentials && !DriveSpec.Uaz().OpenAxleDifferentials, "open axles opt in");
            var bench = new Stand(spec);
            var f = bench.Force;
            var car = bench.Car;
            t.Check(car.TryToggleRange(), "axle test selects low range");
            bench.Run();
            double dry = f[0];
            t.Check(dry > 0 && Near(dry, f[1]) && Near(dry, f[2]) && Near(dry, f[3]), "equal dry launch");
            bench.Air = 1;
            bench.Run(1);
            t.Check(f[0] == 0 && Near(f[2], dry), "default retains opposite drive");

            spec.OpenAxleDifferentials = true;
            bench.Run(1);
            t.Check(f[0] == 0 && f[2] == 0 && Near(f[1], dry) && Near(f[3], dry), "FL lift leaves rear only");
            bench.Air = 1 | 8;
            bench.Run(1);
            t.Check(car.Contacts == 2 && Array.TrueForAll(f, n => n == 0), "diagonal lift stops both axles");

            bench.Air = 0;
            bench.Run(1);
            t.Check(car.Contacts == 4 && Array.TrueForAll(f, n => Near(n, dry)), "drive returns on touchdown");
            bench.RightFrontHeight = -.08f;
            bench.Run(1);
            var right = car.Wheels[2];
            t.Check(right.Touching && right.LoadN == 0 && f[0] == 0 && f[2] == 0, "unloaded but still in reach");
            bench.Run(1);
            double limit = right.LoadN * spec.Grip[right.Surface];
            t.Check(limit > 0 && limit < dry && Near(f[0], limit) && Near(f[2], limit), "post-anti-roll limit");
            bench.RightFrontHeight = 0;
            foreach (int weak in new[] { 0, 2 })
            {
                bench.Grass = 1 << weak;
                bench.Run();
                double grass = car.Wheels[weak].LoadN * spec.Grip[(int)DriveSurface.Grass];
                t.Check(grass < dry && Near(f[0], grass) && Near(f[2], grass), "mixed grip front " + weak);
                t.Check(Near(f[1], dry) && Near(f[3], dry), "mixed grip preserves rear " + weak);
            }
            car.Gear = -1;
            car.Command(0, 1, 0, false);
            bench.Run();
            t.Check(f[0] < 0 && Near(f[0], f[2]) && f[1] < f[0], "reverse retains sign and weaker limit");
            bench.Grass = 0;
            car.SetDamage(0, 0, 1);
            bench.Run();
            t.Check(f[0] < 0 && Near(f[0] * Chassis.FlatRadiusRatio, f[2]), "flat tyre equal torque at unequal radii");

            car.SetDamage(0, 0, 0);
            spec.Grip[(int)DriveSurface.Grass] = 0;
            bench.Grass = 4;
            bench.Run();
            t.Check(f[0] == 0 && f[2] == 0 && f[1] < 0, "zero grip gives zero drive despite tyre divisor floor");
            bench.Grass = 0;
            bench.Air = 1;
            car.SetDamage(1, 0, 0);
            car.Gear = 1;
            bench.LinearVelocity = -Vector3.UnitZ * 6;
            bench.Run(12);
            t.Check(car.Brake == 1 && f[2] < -1000, "service brake still works opposite a lifted wheel");

            var patrol = new Stand(DriveSpec.Uaz());
            patrol.Car.Spec.OpenAxleDifferentials = true;
            patrol.Run();
            var p = patrol.Force;
            t.Check(p[0] == 0 && p[2] == 0 && p[1] > 0 && Near(p[1], p[3]), "patrol retains rear drive");
            patrol.Air = 2;
            patrol.Run(1);
            t.Check(Array.TrueForAll(p, n => n == 0), "no transfer to front on rear lift");

            foreach (int hz in new[] { 30, 50, 60, 120 })
                foreach (bool low in new[] { false, true })
                {
                    var stock = Launch(t, hz, low, false);
                    var open = Launch(t, hz, low, true);
                    t.Check(stock.Distance > 0 && stock.Speed > 0 && Math.Abs(open.Distance / stock.Distance - 1) < .01 &&
                        Math.Abs(open.Speed / stock.Speed - 1) < .01, $"dry launch within 1% at {hz} Hz low={low}");
                }
        }

        private static (double Distance, double Speed) Launch(TestContext t, int hz, bool low, bool open)
        {
            var spec = DriveSpec.Niva();
            spec.OpenAxleDifferentials = open;
            var rig = new Rig(spec, new PlaneGround(), Vector3.Zero, 1.0 / hz);
            if (low) t.Check(rig.Car.TryToggleRange() && rig.Car.LowRange, $"low launch at {hz} Hz open={open}");
            rig.Car.Command(0, 0, 0, true);
            rig.Run(hz);
            double start = rig.Body.Position.Z;
            rig.Car.Command(1, 0, 0, false);
            rig.Run(3 * hz);
            return (start - rig.Body.Position.Z, -rig.Body.LinearVelocity.Z);
        }
    }
}
