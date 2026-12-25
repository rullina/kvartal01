using System;
using System.Numerics;

namespace Kvartal.Vehicles.Drive.Tests
{
    /// <summary>Key tests/drive_physics.gd scenarios on an engine-free rig.</summary>
    public static class DriveTests
    {
        public static void Run(TestContext t)
        {
            foreach (int fps in new[] { 30, 60, 120 }) Scenario(t, fps);
            Hill(t);
            Handling(t);
            Toe(t);
            Parking(t);
        }

        private static void Hill(TestContext t)
        {
            // The parking brake holds on a 0.14 rad slope. Without it, the car rolls downhill.
            double slope = 0.14;
            var q = Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)slope);
            Vector3 up = Vector3.Transform(Vector3.UnitY, q);
            Vector3 at = new Vector3(80, 10, 0) + up * 0.5f;
            var ground = new PlaneGround { Point = at, Normal = up };
            var a = new Rig(DriveSpec.Niva(), ground, at);
            a.Body.Rotation = q;
            a.Body.SetPosition(at);
            a.Car.Command(0, 0, 0, true);
            a.Run(180);
            Console.WriteLine("[drive] hill dz=" + (a.Body.Position.Z - at.Z).ToString("0.000") + " v=" + Mathf.Length(a.Body.LinearVelocity).ToString("0.000"));
            t.Check(Math.Abs(a.Body.Position.Z - at.Z) < 0.18 && Mathf.Length(a.Body.LinearVelocity) < 0.06, "hill hold");
            a.Car.Command(0, 0, 0, false);
            a.Body.LinearVelocity = Vector3.Transform(new Vector3(0, 0, 3), q);
            a.Run(90);
            t.Check(a.Body.LinearVelocity.Z > 3, "downhill rolls on");
        }

        private static void Handling(TestContext t)
        {
            // Slalom at 8 m/s, then brake. Check roll and dive against tests/drive_physics.gd limits.
            var a = new Rig(DriveSpec.Niva(), new PlaneGround(), Vector3.Zero);
            a.Run(30);
            a.Body.LinearVelocity = new Vector3(0, 0, -8);
            double roll = 0, dive = 0;
            for (int i = 0; i < 420; i++)
            {
                double steering = 0.58 * Math.Sin(i * 2 * Math.PI / 100);
                a.Car.Command(i < 270 ? 0.4 : 0.0, i >= 270 && i < 320 ? 0.6 : 0.0, i < 310 ? steering : 0.0, false);
                a.Tick();
                var e = Euler(a.Body.Rotation);
                roll = Math.Max(roll, Math.Abs(e.Z));
                dive = Math.Min(dive, e.X);
            }
            Console.WriteLine("[drive] slalom roll=" + (roll * 180 / Math.PI).ToString("0.00") + " brake pitch=" + (dive * 180 / Math.PI).ToString("0.00"));
            t.Check(roll > 0.03 && roll < 0.24 && dive < -0.025, "load transfer");
            var end = Euler(a.Body.Rotation);
            t.Check(Math.Abs(end.Z) < 0.01 && Math.Abs(a.Body.AngularVelocity.Y) < 0.03, "recovery");
        }

        /// <summary>Euler angles in YXZ order as in Godot rotation, with x for pitch and z for roll.</summary>
        private static Vector3 Euler(Quaternion q)
        {
            Vector3 x = Vector3.Transform(Vector3.UnitX, q);
            Vector3 y = Vector3.Transform(Vector3.UnitY, q);
            Vector3 z = Vector3.Transform(Vector3.UnitZ, q);
            // Matrix columns x, y, z indexed by m[row][col]
            double m12 = z.Y, m10 = x.Y, m11 = y.Y;
            double ex = Math.Asin(Mathf.Clamp(-m12, -1, 1));
            double ez = Math.Atan2(m10, m11);
            return new Vector3((float)ex, 0f, (float)ez);
        }

        private static void Toe(TestContext t)
        {
            var a = new Rig(DriveSpec.Niva(), new PlaneGround(), Vector3.Zero);
            var front = a.Car.Wheels[0].Hub; // front left wheel
            // A central bumper hit leaves the tie rod straight.
            a.Car.OnBodyContacts(new[] { Contact(new Vector3(0, 0.5f, -1.87f), Vector3.UnitZ, 9000, a) });
            t.Check(a.Car.Wheels[0].Toe == 0 && a.Car.Wheels[2].Toe == 0, "toe: central hit leaves tie rod");
            // Impact on front left fender.
            a.Car.OnBodyContacts(new[] { Contact(new Vector3(front.X, front.Y + 0.1f, front.Z - 0.1f), new Vector3(0.7f, 0, 0.7f), 14000, a) });
            double limit = a.Spec.ToeLimitDeg * Math.PI / 180.0;
            t.Check(a.Car.Wheels[0].Toe != 0 && Math.Abs(a.Car.Wheels[0].Toe) <= limit + 1e-12, "toe: corner hit bends left tie rod within limit");
            t.Check(a.Car.Wheels[2].Toe == 0 && a.Car.Wheels[1].Toe == 0 && a.Car.Wheels[3].Toe == 0, "toe: other wheels intact");
            // A light impact stays below the threshold.
            var weak = new Rig(DriveSpec.Niva(), new PlaneGround(), Vector3.Zero);
            weak.Car.OnBodyContacts(new[] { Contact(new Vector3(front.X, front.Y + 0.1f, front.Z - 0.1f), new Vector3(0.7f, 0, 0.7f), 900, weak) });
            t.Check(weak.Car.Wheels[0].Toe == 0, "toe: light hit below threshold");
            // Impact sound events have a 0.16 s cooldown.
            var b = new Rig(DriveSpec.Niva(), new PlaneGround(), Vector3.Zero);
            int hits = 0;
            b.Car.Impact += (p, n, impulse, slide) => hits++;
            var c = Contact(new Vector3(0, 0.5f, -1.87f), Vector3.UnitZ, 5000, b);
            b.Car.OnBodyContacts(new[] { c });
            b.Car.OnBodyContacts(new[] { c });
            t.Check(hits == 1, "impact: second hit within the pause is muted");
            b.Run(12);
            b.Car.OnBodyContacts(new[] { c });
            t.Check(hits == 2, "impact: sounds again after the pause");
        }

        private static BodyContact Contact(Vector3 localPoint, Vector3 localNormal, double impulse, Rig rig) => new BodyContact
        {
            Point = rig.Body.Position + Vector3.Transform(localPoint, rig.Body.Rotation),
            Normal = Vector3.Transform(Mathf.Normalized(localNormal), rig.Body.Rotation),
            Impulse = Vector3.Transform(Mathf.Normalized(localNormal), rig.Body.Rotation) * (float)impulse,
            RelativeVelocity = Vector3.Zero,
        };

        private static void Parking(TestContext t)
        {
            // Parking freezes the chassis. Driving again wakes it with toe preserved.
            var a = new Rig(DriveSpec.Niva(), new PlaneGround(), Vector3.Zero, 1.0 / 60.0, true);
            t.Check(a.Car.Mode == DriveMode.Park && a.Body.Frozen && !a.Car.Active, "park: new parked car is frozen");
            a.Car.ChangeMode(DriveMode.Driver);
            a.Car.Command(0.5, 0, 0, false);
            a.Run(60);
            t.Check(!a.Body.Frozen && a.Car.Speed > 0.1, "park: driver wakes and moves");
            a.Car.Command(0, 1, 0, false);
            a.Run(150);
            a.Car.Command(0, 0, 0, false);
            a.Run(300);
            a.Car.ChangeMode(DriveMode.Park);
            a.Run(120);
            t.Check(a.Body.Frozen && !a.Car.Active, "park: stopped car freezes");
        }

        private static void Scenario(TestContext t, int fps)
        {
            double dt = 1.0 / fps;
            var ground = new PlaneGround();
            var a = new Rig(DriveSpec.Niva(), ground, Vector3.Zero, dt);
            a.Run(fps);
            t.Check(a.Car.Contacts == 4 && Math.Abs(a.Body.Position.Y) < 0.01, fps + " Hz ride height (y=" + a.Body.Position.Y + ")");

            a.Car.Command(1, 0, 0, false);
            int ticks = 0;
            Vector3 handover = Vector3.Zero;
            while (a.Car.Speed < 50 / 3.6 && ticks < 15 * fps)
            {
                a.Tick();
                ticks++;
                if (ticks == (int)(1.5 * fps))
                {
                    var v = a.Body.LinearVelocity;
                    a.Car.ChangeMode(DriveMode.Driver);
                    t.Check(a.Body.LinearVelocity == v, fps + " Hz handover keeps velocity");
                    a.Car.Command(1, 0, 0, false);
                }
            }
            double accel = ticks * dt;
            Console.WriteLine("[drive] " + fps + " Hz 0-50 s=" + accel.ToString("0.00") + " gear=" + a.Car.Gear);
            t.Check(a.Car.Gear >= 2, fps + " Hz gearbox shifted");
            t.Check(Math.Abs(accel - 5.03) < 0.5, fps + " Hz 0-50 near 5.03 s (" + accel.ToString("0.00") + ")");

            var start = a.Body.Position;
            a.Car.Command(0, 1, 0, false);
            for (int i = 0; i < 5 * fps; i++)
            {
                a.Tick();
                if (Math.Abs(a.Car.Speed) < 0.15) break;
            }
            double stop = Mathf.DistanceTo(a.Body.Position, start);
            Console.WriteLine("[drive] " + fps + " Hz 50-0 m=" + stop.ToString("0.00"));
            t.Check(Math.Abs(a.Car.Speed) < 0.15 && stop < 24, fps + " Hz stops");
            t.Check(Math.Abs(stop - 11.36) < 1.5, fps + " Hz braking near 11.36 m (" + stop.ToString("0.00") + ")");
            a.Run((int)(1.6 * fps));
            t.Check(a.Car.Speed < -1 && a.Car.Gear == -1, fps + " Hz reverse engages");

            var b = new Rig(DriveSpec.Niva(), ground, new Vector3(40, 0, 0), dt);
            double radii = 0.0;
            int total = (int)(7 * fps);
            int count = 0;
            for (int i = 0; i < total; i++)
            {
                b.Car.Command(Mathf.Clamp((2.5 - b.Car.Speed) * 0.6, 0, 1), 0, 1, false);
                b.Tick();
                if (i >= (int)(5 * fps))
                {
                    radii += Math.Abs(b.Car.Speed) / Math.Max(0.01, Math.Abs(b.Body.AngularVelocity.Y));
                    count++;
                }
            }
            double radius = radii / count;
            Console.WriteLine("[drive] " + fps + " Hz turn radius m=" + radius.ToString("0.00"));
            t.Check(radius > 3.0 && radius < 6.0, fps + " Hz turn radius in range");
            t.Check(Math.Abs(radius - 4.51) < 0.6, fps + " Hz turn radius near 4.51 m (" + radius.ToString("0.00") + ")");
        }
    }
}
