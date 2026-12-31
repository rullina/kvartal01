using System;
using Kvartal.Contracts;
using Kvartal.School.Destruction;

namespace Kvartal.DemoRange
{
    // One station fixture. All contact positions are in metres relative to its box centre.
    internal sealed class StationBreakage
    {
        readonly StationMaterialState[] cells;
        readonly MarkedSection crate;
        readonly float courseBoundary;
        double upperLoss, lowerLoss, nextRam;
        bool cracked;

        public readonly FractureKind Kind;
        public readonly CourtyardFracture Grid;
        public bool IsAlive => Grid.Remaining != 0;
        public double Health => !IsAlive ? 0 : crate != null ? crate.Health :
            Kind == FractureKind.Brick ? 125 - upperLoss - lowerLoss : Grid.Remaining;
        public SectionStage Stage => !IsAlive ? SectionStage.Destroyed :
            upperLoss >= 75 ? SectionStage.UpperGone :
            cracked || !Grid.UseOriginal ? SectionStage.Cracked : SectionStage.Intact;
        public StationMaterialStage CellStage(int index) => Grid.IsIntact(index)
            ? cells[index].Stage : StationMaterialStage.Broken;

        public StationBreakage(FractureKind kind, float x, float y, float z)
        {
            Kind = kind;
            Grid = new CourtyardFracture(kind, x, y, z);
            var material = kind switch
            {
                FractureKind.Glass => StationMaterial.Glass,
                FractureKind.Wood => StationMaterial.Wood,
                FractureKind.Crate => StationMaterial.Crate,
                FractureKind.Brick => StationMaterial.Brick,
                _ => throw new ArgumentOutOfRangeException(nameof(kind))
            };
            var profile = StationMaterialProfiles.Get(material);
            cells = new StationMaterialState[Grid.Count];
            for (int i = 0; i < cells.Length; ++i) cells[i] = new StationMaterialState(profile);
            if (kind == FractureKind.Crate) crate = new MarkedSection(true);
            courseBoundary = 1.02f - y * .5f;
        }

        public void Reset()
        {
            Grid.Reset();
            foreach (var cell in cells) cell.Reset();
            crate?.Reset();
            upperLoss = lowerLoss = nextRam = 0;
            cracked = false;
        }

        // Firearms supply gameplay damage, not projectile mass. Calibrate the existing
        // 25-point round to one 70 J brick crack. Arrow/bolt masses are tuning values.
        const double JoulesPerPoint = 2.8;
        internal static double Delivered(double damage, string source, double speed)
        {
            if (!Positive(damage) || !(speed >= 0) || double.IsInfinity(speed)) return 0;
            if (source == "arrow" || source == "bolt")
                return StationMaterialProfiles.KineticEnergyJoules(source == "arrow" ? .025 : .030, speed);
            return damage * JoulesPerPoint;
        }

        static bool Positive(double v) => v > 0 && !double.IsInfinity(v);

        public bool Hit(int index, float x, float y, float z, in DamageInfo hit, double speed)
        {
            if (hit.Kind == DamageKind.Fire)
            {
                if (crate == null || !IsAlive || !crate.Apply(hit)) return false;
                if (!crate.IsAlive) Grid.BreakAll();
                cracked |= crate.Stage != SectionStage.Intact;
                return true;
            }
            double energy = Delivered(hit.Amount, hit.Source, speed);
            return Impact(index, x, y, z, energy, hit, false);
        }

        // The gate covers every collider on this fixture. Invalid contacts never spend it.
        public bool Ram(int index, float x, float y, float z, double mass, double normalSpeed,
            double time, Kvartal.Contracts.Vec3 origin, out DamageInfo hit)
        {
            hit = default;
            if (!(time >= nextRam) || double.IsInfinity(time) || !(mass > 300) ||
                !(normalSpeed > 4) || !origin.IsFinite) return false;

            double energy = StationMaterialProfiles.KineticEnergyJoules(mass, normalSpeed) * .015;
            if (!Positive(energy)) return false;
            double damage = normalSpeed >= 12 ? 125 : normalSpeed >= 8 ? 75 : 25;
            var collision = new DamageInfo(damage, DamageKind.Collision, origin, "vehicle");
            if (!Impact(index, x, y, z, energy, collision, true)) return false;
            nextRam = time + .25;
            hit = collision;
            return true;
        }

        bool Impact(int index, float x, float y, float z, double energy, in DamageInfo hit, bool ram)
        {
            if (!Positive(energy) || (uint)index >= (uint)cells.Length || !Grid.IsIntact(index) ||
                !(Grid[index].DistanceSquared(x, y, z) < 1e-6f)) return false;

            var cell = cells[index];
            cell.ApplyImpact(energy);
            cracked |= cell.Stage != StationMaterialStage.Intact;
            if (cell.Stage == StationMaterialStage.Broken)
            {
                // Let an impact on a seam open both sides of the ray. A vehicle spreads
                // its remaining energy over a wider area than a single projectile.
                float radius = ram ? (float)Math.Min(1.05, .18 + .00065 * energy) :
                    Kind == FractureKind.Glass ? .11f : .025f;
                int limit = ram ? (int)Math.Min(32, 1 + 3 * energy / cell.Profile.BreakEnergyJoules) :
                    Kind == FractureKind.Glass ? 4 : 2;
                Grid.BreakCell(index, x, y, z, radius, limit);
            }

            if (Kind == FractureKind.Brick)
            {
                // Preserve the two structural courses. Scattered hits on unrelated bricks
                // cannot add up to a collapse. Only the deepest wound per course counts.
                double loss = 75 * cell.AccumulatedEnergyJoules / cell.Profile.BreakEnergyJoules;
                if (Grid[index].Y >= courseBoundary) upperLoss = Math.Max(upperLoss, loss);
                else lowerLoss = Math.Max(lowerLoss, Math.Min(50, loss));
                if (upperLoss >= 75 && lowerLoss >= 50) Grid.BreakAll();
            }
            else if (crate != null)
            {
                crate.Apply(hit);
                if (!crate.IsAlive) Grid.BreakAll();
            }
            return true;
        }
    }
}
