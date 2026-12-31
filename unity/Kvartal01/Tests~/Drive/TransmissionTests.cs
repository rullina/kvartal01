using System;
using System.Numerics;

namespace Kvartal.Vehicles.Drive.Tests
{
    internal static class TransmissionTests
    {
        public static void Run(TestContext t)
        {
            foreach (int hz in new[] { 30, 50, 60, 120 })
            {
                foreach (bool locked in new[] { false, true })
                {
                    Climb(t, hz, 25, locked);
                    Climb(t, hz, 8, locked);
                    Climb(t, hz, -8, locked);
                }
                FirstTick(t, hz, 1, 5.8f);
                FirstTick(t, hz, 2, 3.5f);
                OpposingMotion(t, hz, 1);
                OpposingMotion(t, hz, -1);
                HighRange(t, hz, DriveSpec.Niva(), "Niva");
                HighRange(t, hz, DriveSpec.Uaz(), "UAZ");
            }
        }

        private static Rig LowRange(TestContext t, int hz, int degrees, bool locked)
        {
            var spec = DriveSpec.Niva();
            spec.OpenAxleDifferentials = spec.SelectableCenterLock = true;
            var tilt = Quaternion.CreateFromAxisAngle(Vector3.UnitX, degrees * MathF.PI / 180);
            var ground = new PlaneGround { Normal = Vector3.Transform(Vector3.UnitY, tilt) };
            var rig = new Rig(spec, ground, Vector3.Zero, 1.0 / hz);
            rig.Body.Rotation = tilt;
            rig.Body.SetPosition(Vector3.Zero);
            var car = rig.Car;
            car.ChangeMode(DriveMode.Driver);
            car.Command(0, 0, 0, true);
            t.Check(car.TryToggleRange(), "select low for transmission test");
            rig.Run(hz);
            if (locked)
            {
                t.Check(car.TryToggleCenterLock(), "lock centre for transmission test");
                rig.Run(hz);
            }
            car.Command(1, 0, 0, false);
            return rig;
        }

        private static void Climb(TestContext t, int hz, int degrees, bool locked)
        {
            var rig = LowRange(t, hz, degrees, locked);
            var car = rig.Car;
            int changes = 0;
            double slowest = double.PositiveInfinity;
            for (int i = 0; i < 12 * hz; ++i)
            {
                int gear = car.Gear;
                rig.Tick();
                if (gear != car.Gear) ++changes;
                if (i >= 6 * hz) slowest = Math.Min(slowest, car.Speed);
            }
            string id = $"[gear] {hz} Hz {degrees} deg locked={locked}";
            Console.WriteLine($"{id} shifts={changes} gear={car.Gear} min6s={slowest:F2} m/s");
            t.Check(car.LowRange && car.CenterLocked == locked && car.Contacts == 4, id + " transfer and contact");
            if (degrees == 25)
            {
                t.Check(changes == 0 && slowest > 5.5, id + " hold first when second cannot sustain the climb");
                CrestAndReverse(t, rig, hz, degrees, id);
            }
            else
                t.Check(car.Gear >= 2 && slowest > 6, id + " upshift on an easy grade");
        }

        private static void CrestAndReverse(TestContext t, Rig rig, int hz, int degrees, string id)
        {
            // Rotate the road and rig together. Keep speed, ride height and gearbox state across the crest.
            var level = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -degrees * MathF.PI / 180);
            var body = rig.Body;
            var position = Vector3.Transform(body.Position, level);
            body.Rotation = level * body.Rotation;
            body.SetPosition(position);
            body.LinearVelocity = Vector3.Transform(body.LinearVelocity, level);
            body.AngularVelocity = Vector3.Transform(body.AngularVelocity, level);
            ((PlaneGround)rig.Car.Ground).Normal = Vector3.UnitY;
            rig.Run(hz);
            var car = rig.Car;
            t.Check(car.Gear >= 2 && car.Speed > 7 && car.LowRange, id + " upshift after crest");
            car.Command(0, 1, 0, false);
            rig.Run(3 * hz);
            t.Check(car.Gear == -1 && car.Speed < -1 && car.LowRange, id + " brake to reverse after crest");
        }

        private static void HighRange(TestContext t, int hz, DriveSpec spec, string name)
        {
            var rig = new Rig(spec, new PlaneGround(), Vector3.Zero, 1.0 / hz);
            rig.Run(hz);
            rig.Car.Command(1, 0, 0, false);
            rig.Run(6 * hz);
            var car = rig.Car;
            Console.WriteLine($"[gear] {hz} Hz {name} high gear={car.Gear} v={car.Speed:F4} m/s rpm={car.Rpm:F2}");
            t.Check(car.Gear >= 2 && car.Speed > 10 && !car.LowRange, name + " ordinary upshift");
        }

        // A rollback with a selected low gear should slip the clutch,
        // not carry the engine through the torque cut in the wrong direction.
        private static void OpposingMotion(TestContext t, int hz, int gear)
        {
            var rig = LowRange(t, hz, 0, false);
            var car = rig.Car;
            car.Gear = gear;
            car.Gas = 1;
            car.Rpm = 1650;
            car.Command(gear == 1 ? 1 : 0, gear == -1 ? 1 : 0, 0, false);
            rig.Body.LinearVelocity = Vector3.Transform(gear * 12f * Vector3.UnitZ, rig.Body.Rotation);
            double peak = car.Rpm;
            for (int step = 0; step < hz; ++step)
            {
                rig.Tick();
                peak = Math.Max(peak, car.Rpm);
            }
            double opposing = -gear * car.Speed;
            string id = $"[opposing] {hz} Hz gear={gear} rpm={peak:F0} remaining={opposing:F2}";
            Console.WriteLine(id);
            t.Check(car.LowRange && car.Gear == gear && car.Gas > .95 && car.Contacts == 4, id + " drive");
            t.Check(peak < 4500 && opposing < 9.0 && opposing > 0, id + " clutch and torque");
        }

        private static void FirstTick(TestContext t, int hz, int gear, float speed)
        {
            var rig = LowRange(t, hz, 0, false);
            var car = rig.Car;
            car.Gear = gear;
            car.Gas = 1;
            rig.Body.LinearVelocity = Vector3.Transform(-speed * Vector3.UnitZ, rig.Body.Rotation);
            double rpm = speed * 60 / (2 * Math.PI * rig.Spec.Radius) *
                rig.Spec.FinalDrive * rig.Spec.LowTransfer * rig.Spec.Gears[gear - 1];
            car.Rpm = rpm;
            rig.Tick();
            int sign = gear == 1 ? 1 : -1;
            t.Check(car.Gear == gear + sign && car.Shift > 0 && (rpm - car.Rpm) * sign > 50,
                $"[gear] {hz} Hz from {gear} revs toward selected ratio on first tick ({rpm:F1} to {car.Rpm:F1})");
        }
    }
}
