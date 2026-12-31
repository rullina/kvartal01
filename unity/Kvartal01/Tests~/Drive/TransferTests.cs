using System;
using System.Numerics;

namespace Kvartal.Vehicles.Drive.Tests
{
    internal static class TransferTests
    {
        public static void Run(TestContext t)
        {
            foreach (int hz in new[] { 30, 50, 60, 120 })
            {
                var spec = DriveSpec.Niva();
                var high = new Rig(spec, new PlaneGround(), Vector3.Zero, 1.0 / hz);
                var low = new Rig(spec, new PlaneGround(), Vector3.Zero, 1.0 / hz);
                var car = low.Car;
                t.Check(car.TryToggleRange() && car.LowRange && !high.Car.LowRange, "independent range");
                t.Check(!car.TryToggleRange(), "range cannot bounce during shift");
                low.Run(hz);
                high.Run(hz);
                // Compare the same road speed below the automatic upshift point.
                for (int i = 0; i < hz; i++)
                    foreach (var rig in new[] { low, high })
                    {
                        rig.Body.LinearVelocity = new Vector3(0, rig.Body.LinearVelocity.Y, -3);
                        rig.Car.Command(.25, 0, 0, false);
                        rig.Tick();
                    }
                double rpmRatio = car.Rpm / high.Car.Rpm;
                t.Check(car.Gear == 1 && high.Car.Gear == 1 && Math.Abs(rpmRatio - spec.LowTransfer / spec.Transfer) < .02,
                    "transfer mechanically scales shaft speed");
                t.Check(low.Body.LinearVelocity.Z < high.Body.LinearVelocity.Z, "greater tractive force");
                t.Check(!car.TryToggleRange() && car.LowRange, "cannot shift while moving");
                low.Body.LinearVelocity = Vector3.UnitX;
                t.Check(!car.TryToggleRange(), "cannot shift sideways");
                low.Body.LinearVelocity = Vector3.Zero;
                car.Reset();
                t.Check(!car.LowRange && car.Gear == 1, "repair resets range");
                car.Command(0, 1, 0, false);
                low.Run(hz);
                t.Check(car.Gear == -1, "select reverse");
                low.Body.LinearVelocity = Vector3.Zero;
                t.Check(car.TryToggleRange() && car.Gear == -1, "keep reverse in low range");
                low.Run(hz);
                t.Check(car.Speed < -.25 && car.LowRange, "reverse drives in low");
                car.ChangeMode(DriveMode.Park);
                low.Body.LinearVelocity = Vector3.Zero;
                t.Check(!car.TryToggleRange(), "no range shift when parked");
                double ordinary = Climb(hz, false);
                double reduced = Climb(hz, true);
                Console.WriteLine($"[transfer] {hz} Hz rpmRatio={rpmRatio:F3} 10deg hill at 40% pedal for 3s high={ordinary:F2}m low={reduced:F2}m");
                t.Check(reduced > ordinary + 1.0 && reduced > 0.8, "low range improves hill start");
            }
            var uaz = new Rig(DriveSpec.Uaz(), new PlaneGround(), Vector3.Zero);
            t.Check(!uaz.Car.HasLowRange && !uaz.Car.TryToggleRange(), "patrol keeps its own spec");
        }

        static double Climb(int hz, bool low)
        {
            var q = Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)(Math.PI / 18));
            var up = Vector3.Transform(Vector3.UnitY, q);
            var rig = new Rig(DriveSpec.Niva(), new PlaneGround { Normal = up }, Vector3.Zero, 1.0 / hz);
            rig.Body.Rotation = q;
            rig.Body.SetPosition(Vector3.Zero);
            if (low) rig.Car.TryToggleRange();
            rig.Car.Command(0, 0, 0, true);
            rig.Run(hz);
            var at = rig.Body.Position;
            rig.Car.Command(.4, 0, 0, false);
            rig.Run(3 * hz);
            return Vector3.Dot(rig.Body.Position - at, Vector3.Transform(-Vector3.UnitZ, q));
        }
    }
}
