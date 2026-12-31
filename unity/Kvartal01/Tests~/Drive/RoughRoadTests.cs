using System;
using System.Numerics;

namespace Kvartal.Vehicles.Drive.Tests
{
    internal static class RoughRoadTests
    {
        // A rounded 60 mm ridge under one track. The other track stays on level asphalt.
        // Intersect the actual suspension rays with the same profile at every time step.
        sealed class Ridge : IGroundProbe
        {
            public float Side;
            public float CentreZ = -4;
            public bool Split;
            public int Surface(Vector3 p) => Split && p.X * Side > 0
                ? (int)DriveSurface.Grass : (int)DriveSurface.Dry;

            float Height(Vector3 p, out float slope)
            {
                slope = 0;
                float t = (p.Z - CentreZ) / .75f;
                if (Math.Abs(t) > 1 || Side * p.X <= 0) return 0;
                slope = -.03f * MathF.PI / .75f * MathF.Sin(MathF.PI * t);
                return .03f * (1 + MathF.Cos(MathF.PI * t));
            }

            public bool Raycast(Vector3 from, Vector3 to, out GroundRayHit hit)
            {
                hit = default;
                if (from.Y < Height(from, out _) || to.Y > Height(to, out _) || from.Y <= to.Y) return false;
                for (int i = 0; i < 21; ++i)
                {
                    var mid = (from + to) * .5f;
                    if (mid.Y > Height(mid, out _)) from = mid;
                    else to = mid;
                }
                hit.Position = (from + to) * .5f;
                Height(hit.Position, out float dz);
                hit.Normal = Vector3.Normalize(new Vector3(0, 1, -dz));
                return true;
            }
        }

        public static void Run(TestContext t)
        {
            foreach (int hz in new[] {30, 50, 60, 120})
            foreach (bool patrol in new[] {false, true})
            foreach (bool split in new[] {false, true})
            {
                var left = Cross(t, patrol, split, -1, hz);
                var right = Cross(t, patrol, split, 1, hz);
                t.Check(Math.Abs(left.X + right.X) < .015 && Math.Abs(left.Z - right.Z) < .015,
                    $"ridge symmetry {hz} Hz patrol={patrol} split={split} left={left} right={right}");
            }
            foreach (int hz in new[] { 30, 50, 60, 120 })
            foreach (bool split in new[] { false, true })
            foreach (bool locked in new[] { false, true })
            {
                string id = $"[reverseRidge] {hz} Hz split={split} locked={locked}";
                var left = ReverseCross(t, hz, split, locked, -1, id);
                var right = ReverseCross(t, hz, split, locked, 1, id);
                t.Check(Math.Abs(left.Position.X + right.Position.X) < .015 &&
                    Math.Abs(left.Position.Z - right.Position.Z) < .015 &&
                    Math.Abs(left.Yaw + right.Yaw) < .1 && Math.Abs(left.PeakYaw - right.PeakYaw) < .1,
                    id + " mirrored path and yaw");
                for (int i = 0; i < 4; ++i)
                    t.Check(Math.Abs(left.Peaks[i] - right.Peaks[i ^ 2]) < .01 * left.Peaks[i],
                        id + " mirrored peak load wheel " + i);
            }
            foreach (int sign in new[] {1, -1})
            {
                var spec = DriveSpec.Niva();
                spec.OpenAxleDifferentials = true;
                spec.SelectableCenterLock = true;
                var a = new AxleTorqueTests.Stand(spec);
                var car = a.Car;
                car.ChangeMode(DriveMode.Driver);
                car.TryToggleRange();
                car.Gear = sign;
                car.Command(sign > 0 ? 1 : 0, sign < 0 ? 1 : 0, 0, false);
                a.Grass = 1;
                a.Run();
                double weak = car.Wheels[0].Speed;
                double mate = car.Wheels[2].Speed;
                double traction = Total(a);
                a.Air = 1;
                a.Run();
                Console.WriteLine($"[split] sign={sign} grassSpeed={weak:F3} asphaltSpeed={mate:F3} mixedN={traction:F1} oneLiftN={Total(a):F1}");
                t.Check(sign * weak > .1 && Math.Abs(mate) < .001, "limiting tyre spins on grass, dry mate rolls");
            }
        }

        internal static double Total(AxleTorqueTests.Stand stand) =>
            stand.Force[0] + stand.Force[1] + stand.Force[2] + stand.Force[3];

        static (Vector3 Position, double Yaw, double PeakYaw, double[] Peaks) ReverseCross(
            TestContext t, int hz, bool split, bool locked, int side, string id)
        {
            var spec = DriveSpec.Niva();
            spec.OpenAxleDifferentials = spec.SelectableCenterLock = true;
            var road = new Ridge { Side = side, Split = split, CentreZ = 4 };
            var rig = new Rig(spec, road, Vector3.Zero, 1.0 / hz);
            var car = rig.Car;
            id += $" side={side}";
            car.ChangeMode(DriveMode.Driver);
            car.Gear = -1;
            car.Command(0, 0, 0, true);
            t.Check(car.TryToggleRange(), id + " low range");
            rig.Run(hz);
            if (locked)
            {
                t.Check(car.TryToggleCenterLock(), id + " select centre lock");
                rig.Run(hz);
            }
            rig.Body.LinearVelocity = 5 * Vector3.UnitZ;
            car.Command(0, .2, 0, false);
            var peaks = new double[4]; // FL, RL, FR, RR
            int crest = 0;
            double yaw = 0, peakYaw = 0;
            bool direction = true, valid = true;
            for (int tick = 0; tick < 3 * hz; ++tick)
            {
                rig.Tick();
                direction &= car.Gear == -1 && car.Speed < 0 && car.LowRange && car.CenterLocked == locked;
                var back = Vector3.Transform(Vector3.UnitZ, rig.Body.Rotation);
                yaw = Math.Atan2(back.X, back.Z) * 180 / Math.PI;
                peakYaw = Math.Max(peakYaw, Math.Abs(yaw));
                for (int i = 0; i < 4; ++i)
                {
                    var w = car.Wheels[i];
                    valid &= double.IsFinite(w.LoadN) && w.LoadN >= 0 && (w.Touching || w.LoadN == 0);
                    peaks[i] = Math.Max(peaks[i], w.LoadN);
                    if (w.Touching && w.LoadN > 0 && w.Point.Y > .045f)
                    {
                        crest |= 1 << i;
                        valid &= w.Surface == (int)(split ? DriveSurface.Grass : DriveSurface.Dry);
                    }
                }
            }
            var p = rig.Body.Position;
            Console.WriteLine($"{id} yaw={yaw:F3} peakYaw={peakYaw:F3} deg peakN FL/RL/FR/RR=" +
                $"{peaks[0]:F1}/{peaks[1]:F1}/{peaks[2]:F1}/{peaks[3]:F1}");
            t.Check(direction, id + " continuous reverse and transfer state");
            t.Check(valid && crest == (side < 0 ? 3 : 12), id + " loaded ridge track and nonnegative loads");
            t.Check(p.Z > 8 && Math.Abs(p.Y) < .01 && Math.Abs(rig.Body.LinearVelocity.Y) < .03 &&
                Math.Abs(rig.Body.AngularVelocity.Z) < .1 && car.Contacts == 4 &&
                Array.TrueForAll(car.Wheels, w => w.Touching && w.LoadN > 0 && Math.Abs(w.Point.Y) < .001),
                id + " suspension recovered on level ground");
            return (p, yaw, peakYaw, peaks);
        }

        static Vector3 Cross(TestContext t, bool patrol, bool split, float side, int hz)
        {
            var spec = patrol ? DriveSpec.Uaz() : DriveSpec.Niva();
            spec.OpenAxleDifferentials = !patrol;
            spec.SelectableCenterLock = !patrol;
            var rig = new Rig(spec, new Ridge { Side = side, Split = split }, Vector3.Zero, 1.0 / hz);
            rig.Car.ChangeMode(DriveMode.Driver);
            rig.Body.LinearVelocity = -Vector3.UnitZ * 5;
            float peak = 0;
            double travel = 0;
            for (int i = 0; i < 3 * hz; ++i)
            {
                rig.Car.Command(i < hz ? .2 : 0, 0, 0, false);
                rig.Tick();
                peak = Math.Max(peak, Math.Abs(Vector3.Transform(Vector3.UnitY, rig.Body.Rotation).X));
                foreach (var wheel in rig.Car.Wheels) travel = Math.Max(travel, wheel.Travel);
            }
            var p = rig.Body.Position;
            double roll = Math.Asin(peak) * 180 / Math.PI;
            if (side < 0 && split)
                Console.WriteLine($"[ridge] {hz} Hz patrol={patrol} roll={roll:F2} travel={travel:F4} offset={p.X:F3} distance={-p.Z:F2}");
            t.Check(p.Z < -8 && Math.Abs(p.X) < 1 && travel > .01 && travel <= spec.Bump &&
                roll > .1 && roll < 10 && rig.Car.Contacts == 4 && Math.Abs(rig.Body.AngularVelocity.Z) < .1,
                $"ridge control and recovery {hz} Hz patrol={patrol} split={split} side={side}");
            return p;
        }
    }
}
