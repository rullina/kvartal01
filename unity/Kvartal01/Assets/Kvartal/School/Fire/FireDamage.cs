using System;
using System.Collections.Generic;
using System.Numerics;

namespace Kvartal.School.Fire
{
    /// <summary>School data for FireDamage, including slab elevations, room lookup and doorways.</summary>
    public sealed class FireSchoolInfo
    {
        /// <summary>Second-floor elevation (School.F2).</summary>
        public double F2;
        /// <summary>First-floor ceiling elevation (School.C1).</summary>
        public double C1;
        /// <summary>School.room(name) matches a name prefix or returns null.</summary>
        public Func<string, FireRoom> FindRoom;
        /// <summary>World-space door positions (pos).</summary>
        public List<Vector3> Doors = new List<Vector3>();
    }

    /// <summary>
    /// Node-free fire_damage.gd logic for burnout, charring, slab heating and collapse.
    /// The host draws scorch marks, updates the charring shader and drops debris.
    /// </summary>
    public sealed class FireDamage
    {
        /// <summary>Seconds of heating before the slab collapses.</summary>
        public const double SlabHeatSeconds = 29.0;
        public const float HoleSize = 0.8f;
        public const int CeilingMarks = 80;
        public const float SupportMargin = 1.15f;

        public readonly FireSchoolInfo School;
        public readonly FireFloor Floor;
        /// <summary>Maps floor covering cells to plan rectangles.</summary>
        public readonly Dictionary<FireCell, Rect2> FloorTiles = new Dictionary<FireCell, Rect2>();
        public readonly Dictionary<FireCell, double> SlabHeat = new Dictionary<FireCell, double>();
        public readonly Dictionary<FireCell, bool> ProtectedTiles = new Dictionary<FireCell, bool>();
        /// <summary>Called on collapse with the cutout rectangle and slab underside elevation.</summary>
        public Action<Rect2, double> OnHole;

        public FireDamage(FireSchoolInfo school, FireFloor floor)
        {
            School = school;
            Floor = floor;
        }

        /// <summary>Fraction of fuel lost, from 0 (intact) to 1 (burned out), for charring and soot shaders.</summary>
        public static double Loss(FireCell cell) => 1.0 - cell.Fraction;

        /// <summary>Fraction of wall health lost per burning step.</summary>
        public static double ScorchPerStep(FireCell cell) => cell.Material.Rate * FireGrid.Step / cell.Material.Capacity;

        /// <summary>Scorch mark size on a tile for the given loss.</summary>
        public static Vector2 MarkExtent(Vector2 tileSize, double loss) =>
            tileSize * (float)(0.6 + 1.05 * Math.Sqrt(loss));

        public static double FloorMarkAlpha(double loss) => Geo.Smoothstep(0.0, 0.75, loss);
        public static double CeilingMarkAlpha(double loss) => Geo.Smoothstep(0.0, 0.6, loss);

        /// <summary>
        /// Heats the slab under a burning tile. The finish and structural slab have independent health.
        /// The host calls collapse(cutout, room) to attempt <see cref="FireFloor.Collapse"/>.
        /// Returns true if the slab collapsed.
        /// </summary>
        public bool UpdateSlab(FireCell cell, Rect2 tile, Func<Rect2, string, bool> collapse)
        {
            if (cell.Pos.Y < School.F2 || Floor.RoomHoles.ContainsKey(cell.Room)) return false;
            if (!ProtectedTiles.TryGetValue(cell, out bool isProtected))
            {
                isProtected = Protected(cell, tile);
                ProtectedTiles[cell] = isProtected;
            }
            if (isProtected) return false;
            SlabHeat.TryGetValue(cell, out double heat);
            heat += FireGrid.Step;
            SlabHeat[cell] = heat;
            if (heat + 0.001 < SlabHeatSeconds) return false;
            var cut = Cut(tile);
            if (tile.Encloses(cut) && collapse(cut, cell.Room))
            {
                cell.Fuel = 0.0;
                OnHole?.Invoke(cut, School.C1 - 0.06);
                return true;
            }
            return false;
        }

        private static Rect2 Cut(Rect2 tile) =>
            new Rect2(tile.Center - new Vector2(HoleSize, HoleSize) * 0.5f, new Vector2(HoleSize, HoleSize));

        public bool Protected(FireCell cell, Rect2 tile)
        {
            var room = School.FindRoom(cell.Room);
            if (room == null || room.Y0 != School.F2 || room.Floor == 0 || room.Floor == 3) return true;
            var bounds = room.Rect;
            // Keep continuous support around the perimeter and across the room center.
            var cut = Cut(tile);
            if (!bounds.Encloses(cut.Grow(SupportMargin))) return true;
            var center = bounds.Center;
            if (Math.Abs(cut.Center.Y - center.Y) < SupportMargin + HoleSize * 0.5f) return true;
            bool hasDoor = false;
            foreach (var p in School.Doors)
            {
                var entry = new Vector2(p.X, p.Z);
                if (Math.Abs(p.Y - room.Y0) > 1.5 || !bounds.Grow(0.35f).HasPoint(entry)) continue;
                hasDoor = true;
                var nearest = Geo.ClosestPointOnSegment(cut.Center, entry, center);
                if (Vector2.Distance(nearest, cut.Center) < SupportMargin + HoleSize * 0.71f) return true;
            }
            // Protect exits with unknown geometry.
            return !hasDoor;
        }
    }
}
