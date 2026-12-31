using System;
using System.Numerics;

namespace Kvartal.Vehicles.Drive.Tests
{
    internal static class CurbTests
    {
        // A 2 m long kerb with sharp ends. One track crosses the step and
        // returns to the asphalt, the other stays on the flat surface.
        sealed class Kerb : IGroundProbe
        {
            public float Side;
            const float Top = .10f;
            public int Surface(Vector3 point) => (int)DriveSurface.Dry;

            public bool Raycast(Vector3 from, Vector3 to, out GroundRayHit hit)
            {
                var delta = to - from;
                float nearest = float.PositiveInfinity;
                GroundRayHit result = default;
                bool Over(Vector3 p) => Side * p.X >= 0 && p.Z <= -3 && p.Z >= -5;
                void Face(float distance, float rate, Vector3 normal)
                {
                    if (distance < 0 || rate >= 0) return;
                    float at = -distance / rate;
                    if (at > 1 || at >= nearest) return;
                    var p = from + at * delta;
                    if (normal.Y > 0)
                    {
                        if (!Over(p)) return;
                    }
                    else
                    {
                        if (p.Y < 0 || p.Y > Top) return;
                        if (normal.Z != 0 ? p.X * Side < 0 : p.Z > -3 || p.Z < -5) return;
                    }
                    result.Position = p;
                    result.Normal = normal;
                    nearest = at;
                }
                Face(from.Y - Top, delta.Y, Vector3.UnitY);
                Face(from.Z + 3, delta.Z, Vector3.UnitZ);
                Face(-5 - from.Z, -delta.Z, -Vector3.UnitZ);
                Face(-Side * from.X, -Side * delta.X, -Side * Vector3.UnitX);
                if (from.Y >= 0 && to.Y <= 0 && delta.Y < 0)
                {
                    float t = -from.Y / delta.Y;
                    var p = from + t * delta;
                    if (t < nearest && !Over(p))
                    {
                        result.Position = p;
                        result.Normal = Vector3.UnitY;
                        nearest = t;
                    }
                }
                hit = result;
                return float.IsFinite(nearest);
            }
        }

        static Vector3 Cross(TestContext t, int hz, bool patrol, int side)
        {
            var spec = patrol ? DriveSpec.Uaz() : DriveSpec.Niva();
            spec.OpenAxleDifferentials = spec.SelectableCenterLock = !patrol;
            var rig = new Rig(spec, new Kerb { Side = side }, Vector3.Zero, 1.0 / hz);
            rig.Car.ChangeMode(DriveMode.Driver);
            rig.Body.LinearVelocity = -Vector3.UnitZ * 5;
            int topMask = 0, minSupport = 4;
            double roll = 0, maxVertical = 0;
            for (int i = 0; i < 3 * hz; i++)
            {
                rig.Tick();
                int support = 0;
                for (int k = 0; k < 4; ++k)
                {
                    Wheel w = rig.Car.Wheels[k];
                    if (!w.Touching || w.LoadN <= 0) continue;
                    ++support;
                    if (w.Point.Y > .09f) topMask |= 1 << k;
                }
                minSupport = Math.Min(minSupport, support);
                roll = Math.Max(roll, Math.Abs(Vector3.Transform(Vector3.UnitY, rig.Body.Rotation).X));
                maxVertical = Math.Max(maxVertical, Math.Abs(rig.Body.LinearVelocity.Y));
            }
            var p = rig.Body.Position;
            double angle = Math.Asin(roll) * 180 / Math.PI;
            if (side < 0)
                Console.WriteLine($"[kerb] {hz} Hz patrol={patrol} roll={angle:F2} deg minSupport={minSupport} vy={maxVertical:F3} offset={p.X:F3} distance={-p.Z:F2}");
            t.Check(topMask == (side < 0 ? 3 : 12), "only the kerb-side wheels mount the step");
            t.Check(p.Z < -8 && Math.Abs(p.X) < 1 && angle > .5 && angle < 10 && maxVertical < 1.5 &&
                minSupport >= 3 && rig.Car.Contacts == 4 &&
                Array.TrueForAll(rig.Car.Wheels, w => w.LoadN > 0) &&
                Math.Abs(p.Y) < .01 && Math.Abs(rig.Body.LinearVelocity.Y) < .03,
                $"kerb control and recovery {hz} Hz patrol={patrol} side={side}");
            return p;
        }

        public static void Run(TestContext t)
        {
            foreach (int hz in new[] { 30, 50, 60, 120 })
            foreach (bool patrol in new[] { false, true })
            {
                var left = Cross(t, hz, patrol, -1);
                var right = Cross(t, hz, patrol, 1);
                t.Check(Math.Abs(left.X + right.X) < .02 && Math.Abs(left.Z - right.Z) < .02,
                    $"kerb mirror {hz} Hz patrol={patrol}");
            }
        }
    }
}
