using System;
using System.Collections.Generic;
using System.Numerics;

namespace Kvartal.School.Fire
{
    public enum FireKind { Wood, Lino, Finish, Cloth, Fuel, Stone, Parquet, Ceiling }

    public sealed class FireMaterial
    {
        public readonly double Flammability;
        public readonly double Ignition;
        public readonly double Capacity;
        public readonly double Rate;

        public FireMaterial(double flammability, double ignition, double capacity, double rate)
        {
            Flammability = flammability;
            Ignition = ignition;
            Capacity = capacity;
            Rate = rate;
        }
    }

    public sealed class FireCell
    {
        public Vector3 Pos;
        public FireKind Kind;
        public FireMaterial Material;
        public double Temperature = FireGrid.Ambient;
        public double Fuel;
        public string Room = "";
        public Vector3 Draft = Vector3.Zero;
        public double Heat;

        public bool IsCovering => Kind == FireKind.Lino || Kind == FireKind.Parquet;
        public bool IsCeiling => Kind == FireKind.Ceiling;

        public double Fraction => Material.Capacity > 0.0 ? Fuel / Material.Capacity : 0.0;

        public double Intensity =>
            Material.Rate * Math.Min(1.0, Fuel / Math.Max(Material.Rate * 1.6, 0.01));
    }

    /// <summary>
    /// Sparse grid of combustible surface centers (port of fire_grid.gd).
    /// Time in seconds, length in meters. Temperature and rates use relative units tuned for game time.
    /// Independent of UnityEngine for both .NET tests and gameplay.
    /// </summary>
    public sealed class FireGrid
    {
        public const double Step = 0.2;
        public const double Ambient = 20.0;
        public const double Reach = 1.8;
        public const int MaxBurning = 40;
        /// <summary>Ceiling finish burns overhead without displacing floors or furniture from the shared budget.</summary>
        public const int MaxCeiling = 14;
        public const int MaxWarm = 448;

        public static readonly Dictionary<FireKind, FireMaterial> Materials = new Dictionary<FireKind, FireMaterial>
        {
            { FireKind.Wood, new FireMaterial(0.95, 285, 16, 1.0) },
            { FireKind.Lino, new FireMaterial(0.82, 320, 13.5, 0.42) },
            { FireKind.Finish, new FireMaterial(0.8, 345, 8, 0.8) },
            { FireKind.Cloth, new FireMaterial(1.2, 215, 8, 1.3) },
            { FireKind.Fuel, new FireMaterial(1.4, 155, 14, 1.7) },
            { FireKind.Stone, new FireMaterial(0.0, double.PositiveInfinity, 0, 0.0) },
            { FireKind.Parquet, new FireMaterial(0.88, 300, 16, 0.48) },
            { FireKind.Ceiling, new FireMaterial(0.9, 305, 10, 1.0) },
        };

        public readonly OrderedSet<FireCell> Burning = new OrderedSet<FireCell>();
        public readonly OrderedSet<FireCell> Warm = new OrderedSet<FireCell>();

        private readonly Dictionary<(int, int, int), List<FireCell>> _buckets = new Dictionary<(int, int, int), List<FireCell>>();
        private double _elapsed;

        private static (int, int, int) Key(Vector3 p)
        {
            float r = (float)Reach;
            return ((int)Math.Floor(p.X / r), (int)Math.Floor(p.Y / r), (int)Math.Floor(p.Z / r));
        }

        private void Link(FireCell cell)
        {
            var key = Key(cell.Pos);
            if (!_buckets.TryGetValue(key, out var bucket))
            {
                bucket = new List<FireCell>();
                _buckets[key] = bucket;
            }
            bucket.Add(cell);
        }

        public FireCell Add(Vector3 p, FireKind kind)
        {
            var cell = new FireCell { Kind = kind, Material = Materials[kind], Pos = p };
            cell.Fuel = cell.Material.Capacity;
            Link(cell);
            return cell;
        }

        private void Unlink(FireCell cell)
        {
            var key = Key(cell.Pos);
            var bucket = _buckets[key];
            bucket.Remove(cell);
            if (bucket.Count == 0) _buckets.Remove(key);
        }

        public void Move(FireCell cell, Vector3 p)
        {
            if (Key(cell.Pos) != Key(p))
            {
                Unlink(cell);
                cell.Pos = p;
                Link(cell);
            }
            cell.Pos = p;
        }

        public void Remove(FireCell cell)
        {
            Unlink(cell);
            Warm.Remove(cell);
            Burning.Remove(cell);
            cell.Fuel = 0.0;
        }

        public List<FireCell> Nearby(Vector3 p, double radius = Reach)
        {
            var result = new List<FireCell>();
            float r = (float)radius;
            var lo = Key(new Vector3(p.X - r, p.Y - r, p.Z - r));
            var hi = Key(new Vector3(p.X + r, p.Y + r, p.Z + r));
            double r2 = radius * radius;
            for (int x = lo.Item1; x <= hi.Item1; x++)
                for (int y = lo.Item2; y <= hi.Item2; y++)
                    for (int z = lo.Item3; z <= hi.Item3; z++)
                    {
                        if (!_buckets.TryGetValue((x, y, z), out var bucket)) continue;
                        foreach (var cell in bucket)
                            if (Geo.DistanceSquared(p, cell.Pos) <= r2) result.Add(cell);
                    }
            return result;
        }

        public void Heat(FireCell cell, double degrees)
        {
            if (degrees <= 0.0 || cell.Fuel <= 0.0 || Burning.Contains(cell)) return;
            if (Warm.Count + Burning.Count >= MaxWarm && !Warm.Contains(cell)) return;
            Warm.Add(cell);
            cell.Heat += degrees * cell.Material.Flammability;
        }

        private void Radiate(FireCell source, Func<FireCell, FireCell, bool> clearPath)
        {
            foreach (var cell in Nearby(source.Pos))
            {
                if (cell.Fuel <= 0.0 || Burning.Contains(cell)) continue;
                Vector3 offset = cell.Pos - source.Pos;
                Vector3 direction = Geo.Normalized(offset);
                double flux = 170.0 * source.Intensity / (1.0 + Geo.LengthSquared(offset));
                flux *= 1.0 + 0.65 * direction.Y;
                flux *= 1.0 + 0.48 * Geo.Dot(direction, Geo.LimitLength(source.Draft));
                if (clearPath != null && !clearPath(source, cell)) continue;
                Heat(cell, flux * Step);
            }
        }

        /// <summary>
        /// Collect heat from every source before updating all states together.
        /// Newly ignited cells transfer heat only on the next step.
        /// </summary>
        public void Tick(Func<FireCell, FireCell, bool> clearPath = null)
        {
            foreach (var source in Burning.ToArray())
            {
                Radiate(source, clearPath);
                source.Fuel = Math.Max(0.0, source.Fuel - source.Material.Rate * Step);
                source.Temperature = Geo.Lerp(source.Temperature, 780.0, 0.32);
                if (source.Fuel <= 0.0)
                {
                    Burning.Remove(source);
                    Warm.Add(source);
                }
            }
            int overhead = 0;
            foreach (var cell in Burning) overhead += cell.IsCeiling ? 1 : 0;
            foreach (var cell in Warm.ToArray())
            {
                cell.Temperature = Math.Min(950.0, Geo.Lerp(cell.Temperature, Ambient, 0.12 * Step) + cell.Heat);
                cell.Heat = 0.0;
                bool roomLeft = cell.IsCeiling ? overhead < MaxCeiling : Burning.Count - overhead < MaxBurning;
                if (cell.Fuel > 0.0 && cell.Temperature >= cell.Material.Ignition && roomLeft)
                {
                    Burning.Add(cell);
                    overhead += cell.IsCeiling ? 1 : 0;
                    Warm.Remove(cell);
                }
                else if (cell.Temperature < Ambient + 0.5)
                {
                    cell.Temperature = Ambient;
                    Warm.Remove(cell);
                }
            }
        }

        // Keep links and remaining fuel. Reset partial step time as well as accumulated heat.
        internal void Extinguish()
        {
            _elapsed = 0;
            Cool(Burning);
            Cool(Warm);
        }

        static void Cool(OrderedSet<FireCell> active)
        {
            while (!active.IsEmpty)
            {
                var cell = active.First;
                active.Remove(cell);
                cell.Temperature = Ambient;
                cell.Heat = 0;
                cell.Draft = Vector3.Zero;
            }
        }

        /// <summary>A long frame must not trigger dozens of consecutive steps.</summary>
        public void Advance(double delta, Action step)
        {
            _elapsed = Math.Min(_elapsed + delta, Step * 2.0);
            while (_elapsed + 0.000001 >= Step)
            {
                _elapsed -= Step;
                step();
            }
        }
    }
}
