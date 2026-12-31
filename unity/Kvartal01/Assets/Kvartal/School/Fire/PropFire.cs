using System;
using System.Numerics;
using Kvartal.Contracts;

namespace Kvartal.School.Fire
{
    /// <summary>One wood cell per marked crate. Positions and damage origins use Contracts axes.</summary>
    public sealed class PropFire
    {
        public const int MaxProps = 3;
        const double PropDps = 6;
        readonly FireGrid grid = new FireGrid();
        readonly FireCell[] cells;
        readonly FireExposure<object> exposure;
        readonly Func<FireCell, FireCell, bool> clear;
        readonly Action<int, double> scorch;
        readonly Action contact;
        readonly Func<int, Vector3> draft;
        readonly Action step;

        public PropFire(int count, Func<Vector3, Vector3, bool> visible,
            Action<int, double> scorch, Action contact, Func<int, Vector3> draft = null)
        {
            if (count < 1 || count > MaxProps) throw new ArgumentOutOfRangeException(nameof(count));
            if (visible == null) throw new ArgumentNullException(nameof(visible));
            this.scorch = scorch ?? throw new ArgumentNullException(nameof(scorch));
            this.contact = contact ?? throw new ArgumentNullException(nameof(contact));
            this.draft = draft;
            cells = new FireCell[count];
            for (int i = 0; i < count; i++) cells[i] = grid.Add(Vector3.Zero, FireKind.Wood);
            exposure = new FireExposure<object>(grid, visible);
            clear = (a, b) => visible(a.Pos, b.Pos);
            step = Step;
        }

        public int BurningCount => grid.Burning.Count;
        public bool Sleeping => grid.Burning.IsEmpty && grid.Warm.IsEmpty;
        public double Intensity(int i) => grid.Burning.Contains(cells[i]) ? cells[i].Intensity : 0;

        public Vector3 Draft(int i) => cells[i].Draft;

        // Only the inward side of a nearby broken pane receives its flow.
        public static Vector3 WindowDraft(Vector3 pane, Vector3 outward, Vector3 source)
        {
            var offset = source - pane;
            if (Vector3.Dot(offset, outward) >= 0) return Vector3.Zero;
            float weight = Math.Max(0, 1 - offset.Length() / 4f);
            return -outward * ((float)FireSim.DraftPerWindow * weight);
        }

        public void Hit(int i, DamageInfo hit)
        {
            // Knives and arrows can also arrive through IBulletTarget. Only firearms and blasts spark.
            if (!(hit.Amount > 0) || double.IsInfinity(hit.Amount)) return;
            if (hit.Kind == DamageKind.Blast ||
                (hit.Kind == DamageKind.Bullet && (hit.Source == "rifle" || hit.Source == "mg")))
                grid.Heat(cells[i], 300);
        }

        public void Sync(int i, Vector3 position, bool intact)
        {
            FireCell cell = cells[i];
            if (cell.Fuel <= 0) return;
            // Fired-on debris finishes burning at the impact site. Cold smashed crates leave no fuel.
            if (!intact && cell.Heat == 0 && !grid.Burning.Contains(cell)) grid.Remove(cell);
            else grid.Move(cell, position);
        }

        public void Extinguish()
        {
            grid.Extinguish();
            exposure.Elapsed = 0;
        }

        public void Advance(double seconds)
        {
            if (!Sleeping && seconds > 0) grid.Advance(seconds, step);
        }

        void Step()
        {
            if (draft != null)
                for (int i = 0; i < cells.Length; i++)
                    cells[i].Draft = Intensity(i) > 0 ? Geo.LimitLength(draft(i)) : Vector3.Zero;
            grid.Tick(clear);
            for (int i = 0; i < cells.Length; i++)
            {
                double heat = Intensity(i);
                if (heat > 0) scorch(i, heat * PropDps * FireGrid.Step);
            }
            if (++exposure.Elapsed < FireExposure<object>.Interval) return;
            exposure.Elapsed = 0;
            if (BurningCount > 0) contact();
        }

        public DamageInfo Exposure(Vector3 position, bool player)
        {
            double strength = exposure.Strength(position, out var source);
            if (strength <= 0) return default;
            Vec3 origin = Geo.ToContract(source);
            return player ? FireExposure<object>.PlayerDamageInfo(strength, origin) :
                new DamageInfo(FireExposure<object>.ActorDamage(strength), DamageKind.Fire, origin, "fire");
        }
    }
}
