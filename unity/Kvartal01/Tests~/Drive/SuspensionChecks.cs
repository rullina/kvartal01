using System;
using System.Numerics;

namespace Kvartal.Vehicles.Drive.Tests
{
    public static class SuspensionChecks
    {
        // The rig stays over four pads. All seven profile rays for FL stay in -X, -Z.
        private sealed class Pads : IGroundProbe
        {
            private readonly PlaneGround road = new PlaneGround();
            private readonly PlaneGround leftFront = new PlaneGround();
            public float Height { set => leftFront.Point = Vector3.UnitY * value; }
            public DriveSurface Kind = DriveSurface.Dry;

            public bool Raycast(Vector3 from, Vector3 to, out GroundRayHit hit) =>
                (from.X < 0 && from.Z < 0 ? leftFront : road).Raycast(from, to, out hit);

            public int Surface(Vector3 point) => (int)Kind;
        }

        // A belt drives the tread sideways at fixed speed. Measure only the FL
        // patch force, excluding chassis drag and the other three wheels.
        private sealed class LoadCell : IChassisBody
        {
            public LoadCell(double kg) => Mass = kg;
            public double Mass { get; }
            public Vector3 Position => Vector3.Zero;
            public Quaternion Rotation => Quaternion.Identity;
            public Vector3 LinearVelocity { get; set; } = new Vector3(4, 0, 0);
            public Vector3 AngularVelocity { get; set; }
            public bool Sleeping { get; set; }
            public Vector3 Force;

            public void ApplyForce(Vector3 force, Vector3 offset)
            {
                if (offset.X < 0 && offset.Z < 0) Force += force;
            }

            public void ApplyCentralForce(Vector3 force) { }
        }

        public static void Run(TestContext t)
        {
            CompareRates(t, DriveSpec.Niva(), "Niva");
            CompareRates(t, DriveSpec.Uaz(), "UAZ");
        }

        private static void CompareRates(TestContext t, DriveSpec spec, string name)
        {
            var a = Exercise(t, spec, name, 50);
            var b = Exercise(t, spec, name, 60);
            string id = $"[suspension] {name} 50 vs 60 Hz";
            // Same excitation in seconds. Allow sampling differences at the peaks.
            t.Check(Math.Abs(a.Peak - b.Peak) < .05 * b.Peak, id + " peak load within 5%");
            t.Check(Math.Abs(a.Rebound - b.Rebound) < .003, id + " rebound within 3 mm");
            t.Check(Math.Abs(a.Roll - b.Roll) < .15, id + " roll within 0.15 deg");
            t.Check(Math.Abs(a.Settled - b.Settled) < .1, id + " settling within 0.1 s");
        }

        private static (double Peak, double Rebound, double Roll, double Settled) Exercise(
            TestContext t, DriveSpec spec, string name, int hz)
        {
            string id = $"[suspension] {name} {hz} Hz";
            var pads = new Pads();
            var rig = new Rig(spec, pads, new Vector3(0, .03f, 0), 1.0 / hz);
            // Light brake prevents idle sleep without requesting reverse.
            rig.Car.Command(0, .05, 0, false);
            rig.Run(3 * hz);
            double weight = spec.Kg * 9.8;
            double front = weight * (.5 - spec.Com.Z / spec.Wheelbase);
            var wheels = rig.Car.Wheels; // FL, RL, FR, RR
            var fl = wheels[0];
            CheckLevel(t, rig, front, weight, id + " flat");
            double staticN = fl.LoadN;

            // One 60 mm raised cosine, 0.20 s up and 0.20 s down at either rate.
            int duration = 2 * hz / 5;
            double peakN = 0, minN = staticN, compression = 0, rebound = 0, roll = 0;
            int lastOutside = 0;
            for (int i = 1; i <= duration + 2 * hz; i++)
            {
                float height = i <= duration ? (float)(.03 * (1 - Math.Cos(2 * Math.PI * i / duration))) : 0;
                pads.Height = height;
                rig.Tick();
                bool valid = !rig.Body.Sleeping && rig.Car.Contacts == 4;
                foreach (var w in wheels)
                {
                    valid &= w.Touching && Math.Abs(w.Point.Y - (w == fl ? height : 0)) < .0001 &&
                        w.Travel >= -spec.Droop && w.Travel <= spec.Bump && w.LoadN > 0 && w.LoadN <= weight;
                }
                if (!valid) t.Check(false, $"{id} pad contact, travel or load at tick {i}");
                peakN = Math.Max(peakN, fl.LoadN);
                compression = Math.Max(compression, fl.Travel);
                var right = Vector3.Transform(Vector3.UnitX, rig.Body.Rotation);
                roll = Math.Max(roll, -Math.Asin(right.Y) * 180 / Math.PI);
                if (i > duration / 2)
                {
                    minN = Math.Min(minN, fl.LoadN);
                    rebound = Math.Min(rebound, fl.Travel);
                }
                if (i >= duration && (Math.Abs(fl.Travel) > .002 || Math.Abs(fl.LoadN - staticN) > .03 * staticN))
                    lastOutside = i - duration + 1;
            }
            double settled = lastOutside * rig.Dt;
            Console.WriteLine(FormattableString.Invariant(
                $"{id} FL={staticN:F1} N peak={peakN:F1} N min={minN:F1} N travel={compression * 1000:F2}/{rebound * 1000:F2} mm roll={roll:F3} deg settle={settled:F3} s"));
            t.Check(compression > .01 && compression < .061 && peakN > staticN * 1.2, id + " compresses FL");
            t.Check(rebound < -.003 && minN < staticN * .85, id + " unloads on rebound");
            t.Check(roll > .2 && roll < 5, id + " left side rises");
            t.Check(settled < 1.25, id + " FL settles after pad returns");
            CheckLevel(t, rig, front, weight, id + " recovery");

            pads.Height = -.4f;
            rig.Tick();
            t.Check(rig.Car.Contacts == 3 && !fl.Touching && fl.Travel == -spec.Droop && fl.LoadN == 0,
                id + " unsupported FL at full droop");
            t.Check(fl.Slip == 0 && fl.SlipRatio == 0 && fl.SlipAngle == 0, id + " no airborne slip");
            t.Check(wheels[2].LoadN - staticN > .5 * spec.Antiroll.X * spec.Droop, id + " anti-roll loads FR");
            pads.Height = 0;
            rig.Tick();
            t.Check(fl.Touching && fl.LoadN > 0 && rig.Car.Contacts == 4, id + " FL reloads");
            rig.Run(2 * hz);
            CheckLevel(t, rig, front, weight, id + " landing");
            Tyre(t, spec, rig.Dt, id);
            return (peakN, rebound, roll, settled);
        }

        private static void Tyre(TestContext t, DriveSpec spec, double dt, string id)
        {
            var pads = new Pads();
            var cell = new LoadCell(spec.Kg);
            var car = new Chassis(spec, cell, pads);
            car.ChangeMode(DriveMode.Script);
            var fl = car.Wheels[0];

            double Slide(DriveSurface surface)
            {
                pads.Kind = surface;
                cell.Force = Vector3.Zero;
                car.Step(dt);
                double lateral = -cell.Force.X;
                double limit = spec.Grip[(int)surface] * fl.LoadN;
                t.Check(fl.Touching && fl.Surface == (int)surface && fl.Slip > 0 &&
                    Math.Abs(cell.Force.Y - fl.LoadN) < .01 && lateral > .7 * limit && lateral <= limit + .01,
                    $"{id} {surface} FL opposes lateral slip within friction limit");
                return lateral;
            }

            double dry = Slide(DriveSurface.Dry);
            double grass = Slide(DriveSurface.Grass);
            t.Check(grass < .75 * dry, id + " reduced lateral force on grass");
            pads.Kind = DriveSurface.Dry;
            pads.Height = -.04f;
            cell.Force = Vector3.Zero;
            car.Step(dt);
            t.Check(fl.Touching && fl.LoadN == 0, id + " rebound unloads tyre within ray reach");
            double unloaded = Math.Abs(cell.Force.X);
            Console.WriteLine(FormattableString.Invariant(
                $"{id} lateral dry={dry:F1} N grass={grass:F1} N unloaded={unloaded:F3} N slip={fl.Slip:F2}"));
            t.Check(unloaded <= .001 && fl.Slip == 0 && fl.SlipRatio == 0 && fl.SlipAngle == 0,
                id + " unloaded contact clears force and slip");

            pads.Height = -.4f;
            cell.Force = Vector3.Zero;
            car.Step(dt);
            t.Check(!fl.Touching && cell.Force == Vector3.Zero && fl.Slip == 0 &&
                fl.SlipAngle == 0 && fl.SlipRatio == 0, id + " lifted tyre clears force and slip");
        }

        private static void CheckLevel(TestContext t, Rig rig, double front, double weight, string id)
        {
            t.Check(!rig.Body.Sleeping && rig.Car.Contacts == 4 && Math.Abs(rig.Body.Position.Y) < .001 &&
                rig.Body.LinearVelocity.Length() < .005 && rig.Body.AngularVelocity.Length() < .005, id + " stable");
            double sum = 0;
            for (int i = 0; i < 4; i++)
            {
                var w = rig.Car.Wheels[i];
                double expected = (i % 2 == 0 ? front : weight - front) / 2;
                sum += w.LoadN;
                t.Check(w.Touching && Math.Abs(w.Travel) < .001 && Math.Abs(w.LoadN - expected) < .01 * expected,
                    $"{id} wheel {i} expected {expected:F1} N got {w.LoadN:F1} N");
            }
            t.Check(Math.Abs(sum - weight) < .005 * weight, id + " supports vehicle weight");
        }
    }
}
