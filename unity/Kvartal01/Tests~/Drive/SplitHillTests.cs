using System;
using System.Numerics;

namespace Kvartal.Vehicles.Drive.Tests
{
    internal static class SplitHillTests
    {
        // The crest side is grass, the downhill side is asphalt. Keep the
        // surface boundary stationary and intersect every ray with the same plane.
        sealed class Ramp : IGroundProbe
        {
            public readonly PlaneGround Plane = new PlaneGround();
            public Vector3 Uphill;
            public int Surface(Vector3 p) => (int)(Vector3.Dot(p, Uphill) > 0 ? DriveSurface.Grass : DriveSurface.Dry);
            public bool Raycast(Vector3 from, Vector3 to, out GroundRayHit hit) => Plane.Raycast(from, to, out hit);
        }

        static (double travel, double rollback, double speed) Launch(TestContext t, int hz, int sign, bool locked)
        {
            var spec = DriveSpec.Niva();
            spec.OpenAxleDifferentials = spec.SelectableCenterLock = true;
            Quaternion tilt = Quaternion.CreateFromAxisAngle(Vector3.UnitX, sign * 20 * MathF.PI / 180);
            var hill = new Ramp { Uphill = Vector3.Transform(-sign * Vector3.UnitZ, tilt) };
            hill.Plane.Normal = Vector3.Transform(Vector3.UnitY, tilt);
            var rig = new Rig(spec, hill, Vector3.Zero, 1.0 / hz);
            var car = rig.Car;
            rig.Body.Rotation = tilt;
            rig.Body.SetPosition(Vector3.Zero);
            car.ChangeMode(DriveMode.Driver);
            car.Gear = sign;
            car.Command(0, 0, 0, true);
            t.Check(car.TryToggleRange(), "ramp low range");
            rig.Run(hz);
            if (locked) t.Check(car.TryToggleCenterLock(), "ramp centre lock");
            rig.Run(hz);
            var start = rig.Body.Position;
            t.Check(car.Gear == sign && car.Contacts == 4 && car.LowRange && car.CenterLocked == locked &&
                start.Length() < .05f && Math.Abs(car.Speed) < .01, "settled ramp start");
            car.Command(sign > 0 ? 1 : 0, sign < 0 ? 1 : 0, 0, false);
            double travel = 0, rollback = 0;
            bool contact = true;
            for (int i = 0; i < hz * 4 / 5; ++i)
            {
                rig.Tick();
                travel = Vector3.Dot(rig.Body.Position - start, hill.Uphill);
                rollback = Math.Max(rollback, -travel);
                contact &= car.Contacts == 4;
                for (int wheel = 0; wheel < 4; ++wheel)
                {
                    bool uphill = (wheel % 2 == 0) == (sign > 0);
                    contact &= car.Wheels[wheel].LoadN > 0 &&
                        car.Wheels[wheel].Surface == (int)(uphill ? DriveSurface.Grass : DriveSurface.Dry);
                }
            }
            t.Check(contact && car.Gear == sign, "axles stay on their own surfaces during launch");
            return (travel, rollback, Vector3.Dot(rig.Body.LinearVelocity, hill.Uphill));
        }

        public static void Run(TestContext t)
        {
            foreach (int sign in new[] { 1, -1 })
            foreach (int hz in new[] { 30, 50, 60, 120 })
            {
                var free = Launch(t, hz, sign, false);
                var locked = Launch(t, hz, sign, true);
                Console.WriteLine($"[hillSplit] {hz} Hz sign={sign} free={free.travel:F3} m locked={locked.travel:F3} m rollback={free.rollback:F3}/{locked.rollback:F3} m uphill={free.speed:F3}/{locked.speed:F3} m/s");
                t.Check(locked.travel > free.travel + .1 && locked.speed > 0, "locked ramp launch");
                t.Check(locked.rollback < .05 && locked.rollback < free.rollback && locked.travel > .25,
                    "limited rollback on a split 20 degree hill");
            }
        }
    }
}
