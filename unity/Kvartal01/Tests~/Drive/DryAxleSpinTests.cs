using System;
using System.Numerics;

namespace Kvartal.Vehicles.Drive.Tests
{
    internal static class DryAxleSpinTests
    {
        // Fixed body with independently measured forces. At zero road speed,
        // rolling resistance is zero, so -Fz * radius measures half-shaft torque.
        private sealed class Bench : IChassisBody, IGroundProbe
        {
            private readonly PlaneGround pad = new PlaneGround();
            public readonly Chassis Car;
            public readonly Vector3[] Forces = new Vector3[4];
            public bool LiftLeft;
            public float LeftHeight;
            public DriveSurface Kind;
            public double Mass => Car.Spec.Kg;
            public Vector3 Position => Vector3.Zero;
            public Quaternion Rotation => Quaternion.Identity;
            public Vector3 LinearVelocity { get; set; }
            public Vector3 AngularVelocity { get; set; }
            public bool Sleeping { get; set; }

            public Bench(int sign, bool low, int flatMask = 0)
            {
                var spec = DriveSpec.Niva();
                spec.OpenAxleDifferentials = true;
                Car = new Chassis(spec, this, this);
                Car.ChangeMode(DriveMode.Script);
                if (low && !Car.TryToggleRange()) throw new InvalidOperationException("Low range");
                Car.Gear = sign;
                Car.SetDamage(0, 0, flatMask);
                Car.Command(sign > 0 ? 1 : 0, sign < 0 ? 1 : 0, 0, false);
            }

            private static int Index(Vector3 p) => (p.X > 0 ? 2 : 0) + (p.Z > 0 ? 1 : 0);

            public bool Raycast(Vector3 from, Vector3 to, out GroundRayHit hit)
            {
                hit = default;
                bool leftFront = Index(from) == 0;
                pad.Point = leftFront ? LeftHeight * Vector3.UnitY : Vector3.Zero;
                return !(leftFront && LiftLeft) && pad.Raycast(from, to, out hit);
            }

            public int Surface(Vector3 point) => (int)Kind;
            public void ApplyForce(Vector3 force, Vector3 offset) => Forces[Index(offset)] += force;
            public void ApplyCentralForce(Vector3 force) { }

            public void Run(int ticks, int hz = 60)
            {
                for (int i = 0; i < ticks; i++)
                {
                    Array.Clear(Forces, 0, Forces.Length);
                    Car.Step(1.0 / hz);
                }
            }
        }

        private static bool Rolling(Wheel w) =>
            Math.Abs(w.Speed - w.GroundSpeed) < .00001 && Math.Abs(w.SlipRatio) < .00001;

        public static void Run(TestContext t)
        {
            foreach (int sign in new[] { 1, -1 })
            foreach (bool low in new[] { false, true })
            foreach (int hz in new[] { 30, 50, 60, 120 })
            {
                var healthy = new Bench(sign, low);
                healthy.Run(hz, hz);
                string id = $"dry spin gear={sign} low={low} hz={hz}";
                t.Check(Array.TrueForAll(healthy.Car.Wheels, Rolling), id + " healthy");
                for (int i = 0; i < 4; i++)
                    CheckFlat(t, healthy, sign, low, hz, i, id + " flat=" + i);
            }
            CheckBoundaries(t);
        }

        private static void CheckFlat(TestContext t, Bench healthy, int sign, bool low, int hz, int i, string id)
        {
            var flat = new Bench(sign, low, 1 << i);
            var car = flat.Car;
            var w = car.Wheels[i];
            int mate = i ^ 2;
            flat.Run(hz - 1, hz);
            double before = w.Spin;
            flat.Run(1, hz);
            double radius = car.Spec.Radius * Chassis.FlatRadiusRatio;
            double capacity = w.LoadN * car.Spec.Grip[(int)DriveSurface.Dry] * AxleTorque.FlatGripRatio;
            double force = -sign * flat.Forces[i].Z;
            double other = -sign * flat.Forces[mate].Z;
            t.Check(w.Touching && w.Mud == 0 && capacity > 0 && Math.Abs(force - capacity) < .01 &&
                Math.Abs(force * radius - other * car.Spec.Radius) < .01 &&
                other < -sign * healthy.Forces[mate].Z, id + " equal clipped torque");
            t.Check(sign * w.Speed > .5 && sign * w.SlipRatio > .1 && Rolling(car.Wheels[mate]),
                id + " only the limiting tyre spins");
            double delta = Math.IEEERemainder(w.Spin - before, 2 * Math.PI);
            t.Check(Math.Abs(delta + w.Speed / (hz * radius)) < 1e-8, id + " signed roll at flat radius");
            t.Check(flat.Forces[i ^ 1] == healthy.Forces[i ^ 1] && flat.Forces[mate ^ 1] == healthy.Forces[mate ^ 1],
                id + " other axle unchanged");

            // Moving above idle exposes any visual speed fed back into engine RPM.
            flat.LinearVelocity = -3 * sign * Vector3.UnitZ;
            var moving = new Bench(sign, low) { LinearVelocity = flat.LinearVelocity };
            moving.Run(hz, hz);
            flat.Run(hz, hz);
            t.Check(sign * (w.Speed - w.GroundSpeed) > .5 && Rolling(car.Wheels[mate]), id + " moving slip");
            t.Check(Math.Abs(car.Rpm - moving.Car.Rpm) < .001 &&
                Math.Abs(flat.Forces[i ^ 1].Z - moving.Forces[i ^ 1].Z) < .01, id + " no drive feedback");
        }

        private static void CheckBoundaries(TestContext t)
        {
            var b = new Bench(1, true) { LeftHeight = -.08f };
            var car = b.Car;
            var w = car.Wheels[0];
            b.Run(60);
            t.Check(w.LoadN > 0 && w.Speed > .5 && Rolling(car.Wheels[2]), "dry spin lower pad without puncture");
            b.LiftLeft = true;
            b.Run(1);
            t.Check(!w.Touching && w.LoadN == 0 && w.SlipRatio == 0 && b.Forces[0] == Vector3.Zero &&
                b.Forces[2].Z == 0 && b.Forces[1].Z < 0, "dry spin airborne axle has no traction");
            b.LiftLeft = false;
            car.SetDamage(0, 0, 1);
            b.Run(10);
            t.Check(w.Touching && w.LoadN == 0 && w.SlipRatio == 0 && b.Forces[0] == Vector3.Zero &&
                b.Forces[2].Z == 0, "dry spin unloaded contact has no traction");
            b.LeftHeight = 0;
            car.Command(.1, 0, 0, false);
            b.Run(60);
            t.Check(b.Forces[0].Z < 0 && Rolling(w), "dry spin under capacity");
            car.Command(1, 0, 0, false);
            b.Run(30);
            t.Check(w.Speed > .5, "dry spin restored");
            car.Command(0, 1, 0, false);
            b.Run(1);
            t.Check(car.Gas == 0 && car.Brake > 0 && Rolling(w), "dry spin service brake");
            car.Command(1, 0, 0, true);
            b.Run(30);
            t.Check(Rolling(w) && car.Wheels[1].Speed == 0, "dry spin handbrake");
            car.Command(1, 0, 0, false);
            b.Kind = DriveSurface.Wet;
            b.Run(30);
            t.Check(Rolling(w), "dry spin excluded on wet road");
            b.Kind = DriveSurface.Dry;
            car.Command(0, 0, 0, false);
            b.Run(20);
            t.Check(car.Gas == 0 && Rolling(w), "dry spin throttle released");
        }
    }
}
