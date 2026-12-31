using System;
using System.Numerics;

namespace Kvartal.Vehicles.Drive.Tests
{
    public static class SteeringTests
    {
        public static void Run(TestContext t)
        {
            CheckCar(t, "Niva", DriveSpec.Niva(), 3.13, 2.36);
            CheckCar(t, "UAZ", DriveSpec.Uaz(), 2.03, 1.30);
        }

        private static void CheckCar(TestContext t, string name, DriveSpec spec, double lock80, double lock100)
        {
            Turn(t, name, spec, 10, 26.18);
            Turn(t, name, spec, 80, lock80);
            Turn(t, name, spec, 100, lock100);
            Countersteer(t, name, spec);
            foreach (int kmh in new[] { 40, 80, 100 })
            {
                Stability(t, name, spec, kmh, false);
                Stability(t, name, spec, kmh, true);
            }
        }

        private static Rig Rolling(DriveSpec spec, int kmh, int hz = 50, DriveMode mode = DriveMode.Driver)
        {
            var rig = new Rig(spec, new PlaneGround(), Vector3.Zero, 1.0 / hz);
            rig.Car.ChangeMode(mode);
            rig.Body.AngularDamp = 0.05;
            rig.Body.LinearVelocity = new Vector3(0, 0, -kmh / 3.6f);
            return rig;
        }

        private static void Turn(TestContext t, string name, DriveSpec spec, int kmh, double lockDeg)
        {
            string label = $"steering {name} {kmh} km/h";
            var rig = Rolling(spec, kmh);
            rig.Car.Command(0, 0, 1, false);
            rig.Tick();
            double first = -rig.Car.Steer;
            rig.Run(4);
            double tap = -rig.Car.Steer;
            rig.Run(20);
            double held = -rig.Car.Steer;
            t.Check(first > 0 && first < tap && tap < held, label + " progressive right turn");
            t.Check(rig.Body.Position.X > 0 && rig.Body.AngularVelocity.Y < -0.1, label + " turns the car");

            // The car coasts during the half-second hold, so the speed-dependent limit rises slightly.
            t.Check(Math.Abs(held * 180 / Math.PI - lockDeg) < 0.08 * lockDeg, label + " held angle");
            if (kmh == 10)
            {
                t.Check(Math.Abs(first - 0.02308) < 0.0001 && Math.Abs(tap - 0.116) < 0.002,
                    label + " low-speed response");
            }
            else
            {
                t.Check(tap > 0.4 * held && tap < 0.6 * held, label + " 100 ms leaves correction room");
                var script = Rolling(spec, kmh, mode: DriveMode.Script);
                script.Car.Command(0, 0, 1, false);
                script.Run(5);
                t.Check(-script.Car.Steer > (kmh == 80 ? 0.053 : 0.040), label + " scripted turn stays quick");

                var left = Rolling(spec, kmh, 100);
                left.Car.Command(0, 0, -1, false);
                left.Run(10);
                t.Check(Math.Abs(left.Car.Steer - tap) < 0.001, label + " left tap at 100 Hz");
            }

            rig.Car.Command(0, 0, 0, false);
            bool monotone = true;
            int ticks = 0;
            while (rig.Car.Steer != 0 && ticks < 16)
            {
                double previous = rig.Car.Steer;
                rig.Tick();
                monotone &= previous < rig.Car.Steer && rig.Car.Steer <= 0;
                ticks++;
            }
            t.Check(monotone && rig.Car.Steer == 0 && ticks <= (kmh == 10 ? 14 : 5),
                label + " release centres promptly without overshoot");
        }

        // A short tap alone misses the inside wheels unloading in a sustained patrol turn.
        private static void Stability(TestContext t, string name, DriveSpec spec, int kmh, bool reverse)
        {
            var rig = Rolling(spec, kmh);
            double speed = kmh / 3.6;
            double roll = 0;
            for (int i = 0; i < 300; i++)
            {
                double throttle = Mathf.Clamp((speed - rig.Car.Speed) * 0.6, 0, 1);
                rig.Car.Command(throttle, 0, reverse && i >= 50 ? -1 : 1, false);
                rig.Tick();
                Vector3 side = Vector3.Transform(Vector3.UnitX, rig.Body.Rotation);
                Vector3 up = Vector3.Transform(Vector3.UnitY, rig.Body.Rotation);
                roll = Math.Max(roll, Math.Abs(Math.Atan2(side.Y, up.Y)));
            }
            string label = $"steering {name} {kmh} km/h reversal={reverse}";
            t.Check(roll * 180 / Math.PI < 12, label + " stays upright");
            t.Check((reverse ? 1 : -1) * rig.Body.AngularVelocity.Y > 0.1, label + " keeps turning");
        }

        private static void Countersteer(TestContext t, string name, DriveSpec spec)
        {
            var rig = Rolling(spec, 80);
            rig.Car.Command(0, 0, 1, false);
            rig.Tick();
            double first = -rig.Car.Steer;
            rig.Car.Command(0, 0, -1, false);
            rig.Tick();
            t.Check(rig.Car.Steer > 0 && rig.Car.Steer < first,
                name + " reversal uses the remaining fraction of the tick");

            // A smaller input must never turn in faster than a larger one.
            double previous = 0;
            foreach (double input in new[] { 0.01, 0.35, 0.60, 0.99, 1.0 })
            {
                var partial = Rolling(spec, 80);
                partial.Car.Command(0, 0, input, false);
                partial.Tick();
                double angle = -partial.Car.Steer;
                t.Check(angle > 0 && angle >= previous && angle <= first, $"{name} first step at {input}");
                previous = angle;
            }
        }
    }
}
