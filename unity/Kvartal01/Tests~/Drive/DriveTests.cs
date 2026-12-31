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
            SharpTurns(t);
            Braking(t);
            Surfaces(t);
            MechanicalDamage(t);
            Reset(t);
        }

        private static double Degrees(double radians) => radians * 180.0 / Math.PI;

        // A car at speed on flat ground, stepped at Unity's 50 Hz with its default angular damping.
        private static Rig Rolling(double kmh, int surface = 0)
        {
            var a = new Rig(DriveSpec.Niva(), new PlaneGround { SurfaceKind = surface }, Vector3.Zero, 0.02);
            a.Body.AngularDamp = 0.05;
            a.Run(50);
            double v = kmh / 3.6;
            for (int i = 0; i < 30; i++)
            {
                a.Body.LinearVelocity = new Vector3(0, a.Body.LinearVelocity.Y, (float)-v);
                a.Car.Command(Mathf.Clamp((v - a.Car.Speed) * 0.6, 0, 1), 0, 0, false);
                a.Tick();
            }
            a.Body.LinearVelocity = new Vector3(0, a.Body.LinearVelocity.Y, (float)-v);
            return a;
        }

        // Full steering key: held, thrown the other way, and as a slalom. No rollover, no spin.
        private static void SharpTurns(TestContext t)
        {
            string[] names = { "held", "fishhook", "slalom" };
            for (int mode = 0; mode < 3; mode++)
                foreach (double kmh in new[] { 30.0, 40, 60, 80, 100 })
                {
                    var a = Rolling(kmh);
                    double roll = 0, slide = 0;
                    for (int i = 0; i < 300; i++)
                    {
                        double key = mode == 0 ? 1 : mode == 1 ? (i < 50 ? 1 : -1) : (i / 50 % 2 == 0 ? 1 : -1);
                        a.Car.Command(Mathf.Clamp((kmh / 3.6 - a.Car.Speed) * 0.6, 0, 1), 0, key, false);
                        a.Tick();
                        Vector3 side = Vector3.Transform(Vector3.UnitX, a.Body.Rotation);
                        Vector3 up = Vector3.Transform(Vector3.UnitY, a.Body.Rotation);
                        roll = Math.Max(roll, Degrees(Math.Abs(Math.Atan2(side.Y, up.Y))));
                        Vector3 v = Vector3.Transform(a.Body.LinearVelocity, Quaternion.Inverse(a.Body.Rotation));
                        if (v.X * v.X + v.Z * v.Z > 9) slide = Math.Max(slide, Degrees(Math.Abs(Math.Atan2(v.X, -v.Z))));
                    }
                    string label = names[mode] + " " + kmh + " km/h";
                    Console.WriteLine("[drive] " + label + " roll=" + roll.ToString("0.0") + " sideslip=" + slide.ToString("0.0"));
                    t.Check(roll < 12, label + " stays on its wheels (" + roll.ToString("0.0") + ")");
                    t.Check(slide < 12, label + " does not spin (" + slide.ToString("0.0") + ")");
                }
        }

        private static double StopFrom(Rig a, out double seconds)
        {
            var start = a.Body.Position;
            seconds = 0;
            while (a.Car.Speed > 0.15 && seconds < 20)
            {
                a.Car.Command(0, 1, 0, false);
                a.Tick();
                seconds += a.Dt;
            }
            return Mathf.DistanceTo(a.Body.Position, start);
        }

        private static void Braking(TestContext t)
        {
            var a = Rolling(80);
            a.Car.Command(0, 1, 0, false);
            a.Tick();
            t.Check(a.Car.Brake > 0.05 && a.Car.Brake < 0.2, "brake: pressure starts low (" + a.Car.Brake.ToString("0.00") + ")");
            a.Run(5);
            t.Check(a.Car.Brake < 0.8, "brake: not full after 0.12 s");
            a.Run(6);
            t.Check(a.Car.Brake == 1, "brake: full after 0.24 s");
            a.Car.Command(0, 0, 0, false);
            a.Run(6);
            t.Check(a.Car.Brake == 0, "brake: released after 0.12 s");

            double stop = StopFrom(Rolling(80), out double seconds);
            Console.WriteLine("[drive] 80-0 m=" + stop.ToString("0.0") + " s=" + seconds.ToString("0.00"));
            t.Check(stop > 28 && stop < 36, "brake: 80-0 in 28-36 m (" + stop.ToString("0.0") + ")");
        }

        private static void Surfaces(TestContext t)
        {
            var stop = new double[4];
            for (int i = 0; i < 4; i++) stop[i] = StopFrom(Rolling(50, i), out _);
            Console.WriteLine("[drive] 50-0 dry/wet/grass/dirt m=" + string.Join("/", Array.ConvertAll(stop, m => m.ToString("0.0"))));
            t.Check(stop[0] < stop[1] && stop[1] < stop[3] && stop[3] < stop[2], "surfaces: dry < wet < dirt < grass");
            t.Check(DriveSurfaces.From(null) == DriveSurface.Dry && DriveSurfaces.From("asphalt") == DriveSurface.Dry, "surfaces: road is dry");
            t.Check(DriveSurfaces.From("water") == DriveSurface.Wet && DriveSurfaces.From("grass") == DriveSurface.Grass &&
                DriveSurfaces.From("gravel") == DriveSurface.Dirt, "surfaces: tags map to grip");
        }

        private static void MechanicalDamage(TestContext t)
        {
            Rig Launch(double loss, bool reverse = false, bool repair = false)
            {
                var a = new Rig(DriveSpec.Niva(), new PlaneGround(), Vector3.Zero, 0.02);
                a.Car.SetDamage(loss, repair ? -1 : 0, repair ? 15 : 0);
                a.Car.ChangeMode(DriveMode.Driver);
                if (repair) a.Car.Reset();
                a.Car.Command(reverse ? 0 : 1, reverse ? 1 : 0, 0, false);
                a.Run(125);
                return a;
            }

            foreach (bool reverse in new[] { false, true })
            {
                double sign = reverse ? -1 : 1;
                double healthy = sign * Launch(0, reverse).Car.Speed;
                double worn = sign * Launch(0.5, reverse).Car.Speed;
                var stalled = Launch(1, reverse);
                t.Check(worn > 1 && worn < 0.65 * healthy, "reduced power in gear " + sign);
                t.Check(stalled.Car.Gear * sign > 0 && stalled.Car.Rpm == 0 && Math.Abs(stalled.Car.Speed) < 0.01,
                    "no drive after engine failure in gear " + sign);
            }

            var repaired = Launch(1, repair: true);
            t.Check(repaired.Body.Position == Launch(0).Body.Position, "reset restores the undamaged drive");
            var failed = Rolling(50);
            failed.Car.SetDamage(1, 0, 0);
            failed.Tick();
            t.Check(-failed.Body.LinearVelocity.Z > 13 && failed.Car.Rpm == 0, "engine failure retains momentum");
            t.Check(StopFrom(failed, out _) < 16, "service brake works without power");

            var idle = new Rig(DriveSpec.Niva(), new PlaneGround(), Vector3.Zero, 0.02);
            idle.Car.SetDamage(0, 1, 1);
            idle.Run(75);
            t.Check(idle.Body.Sleeping && idle.Car.Steer == 0, "damage does not steer or wake a stationary car");

            foreach (int side in new[] { -1, 1 })
            {
                var a = Rolling(40);
                a.Car.SetDamage(0, side, 0);
                a.Run(50);
                t.Check(a.Body.Position.X * side > 0.5, "car pulls toward damaged side " + side);
                a.Car.Command(0, 0, -side, false);
                a.Run(20);
                t.Check(a.Car.Steer * side > 0, "driver can countersteer " + side);
            }

            var parked = new Rig(DriveSpec.Niva(), new PlaneGround(), Vector3.Zero, .02, parked: true);
            parked.Run(100);
            parked.Car.SetDamage(0, 0, 1);
            t.Check(!parked.Body.Sleeping, "puncture wakes a parked chassis");
            for (int i = 0; i < 180; i++)
            {
                parked.Car.SetDamage(0, 0, 1);
                parked.Tick();
            }
            var wheel = parked.Car.Wheels[0];
            double hubHeight = parked.Body.Position.Y + Vector3.Transform(
                wheel.Hub + Vector3.UnitY * (float)wheel.Travel, parked.Body.Rotation).Y;
            t.Check(Math.Abs(hubHeight - parked.Spec.Radius * Chassis.FlatRadiusRatio) < .005,
                "punctured wheel rests at the reduced radius");
            t.Check(parked.Body.Sleeping, "repeated puncture allows sleep");
            foreach (int side in new[] { -1, 1 })
            {
                var a = Rolling(30);
                a.Car.SetDamage(0, side * .35, side < 0 ? 1 : 4);
                a.Run(150);
                Console.WriteLine($"[drive] front flat side={side} drift after 3 s={a.Body.Position.X:F2} m");
                t.Check(a.Body.Position.X * side > .35 && Math.Abs(a.Body.Position.X) < 6, "flat drift " + side);
            }

            var intact = Rolling(50);
            intact.Run(50);
            for (int i = 0; i < 4; i++)
            {
                var flat = Rolling(50);
                flat.Car.SetDamage(0, 0, 1 << i);
                flat.Run(50);
                t.Check(flat.Car.Speed < intact.Car.Speed - 0.12, "rolling drag on flat " + i);
                flat.Car.Command(0, 1, 0, false);
                flat.Run(4);
                t.Check(flat.Car.Wheels[i].Slip > flat.Car.Wheels[i ^ 2].Slip + 0.3, "reduced grip on flat " + i);
            }

            var restored = Rolling(50);
            restored.Car.SetDamage(1, 1, 15);
            restored.Car.SetDamage(0, 0, 0);
            restored.Run(50);
            t.Check(restored.Body.Position == intact.Body.Position, "damage assignment replaces prior values");
        }

        private static void Reset(TestContext t)
        {
            var a = Rolling(60);
            a.Car.Command(1, 0, 1, false);
            a.Run(100);
            a.Car.Wheels[0].Toe = 0.1;
            a.Body.LinearVelocity = a.Body.AngularVelocity = Vector3.Zero;
            a.Car.Reset();
            t.Check(a.Car.Steer == 0 && a.Car.Gas == 0 && a.Car.Brake == 0 && a.Car.Gear == 1 && a.Car.Wheels[0].Toe == 0,
                "reset: controls, gear and wheels");
            t.Check(!a.Body.Sleeping && a.Car.Mode == DriveMode.Script, "reset: awake in the same mode");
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
            // A parked car sleeps. Driving wakes it, and so does being pushed.
            var a = new Rig(DriveSpec.Niva(), new PlaneGround(), Vector3.Zero, 1.0 / 60.0, true);
            t.Check(a.Car.Mode == DriveMode.Park && a.Body.Sleeping, "park: new parked car sleeps");
            a.Car.ChangeMode(DriveMode.Driver);
            a.Car.Command(0.5, 0, 0, false);
            a.Run(60);
            t.Check(!a.Body.Sleeping && a.Car.Speed > 0.1, "park: driver wakes and moves");
            a.Car.Command(0, 1, 0, false);
            a.Run(150);
            a.Car.Command(0, 0, 0, false);
            a.Run(300);
            a.Car.ChangeMode(DriveMode.Park);
            a.Run(120);
            t.Check(a.Body.Sleeping, "park: stopped car sleeps");
            // A side hit: the parked car moves, stays braked and goes back to sleep.
            var hit = a.Body.Position;
            a.Body.LinearVelocity = new Vector3(3, 0, 0);
            a.Run(300);
            double pushed = a.Body.Position.X - hit.X;
            Console.WriteLine("[drive] parked push at 3 m/s m=" + pushed.ToString("0.00"));
            t.Check(pushed > 0.2 && pushed < 3, "park: a hit pushes the car (" + pushed.ToString("0.00") + ")");
            t.Check(a.Body.Sleeping && a.Car.Contacts == 4, "park: sleeps again after the hit");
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
            t.Check(Math.Abs(stop - 12.9) < 1.5, fps + " Hz braking near 12.9 m (" + stop.ToString("0.00") + ")");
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
