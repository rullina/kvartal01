using System;
using System.Collections.Generic;

namespace Kvartal.Tavda
{
    /// <summary>Pure selection over closed district-world XZ bounds in metres.</summary>
    public sealed class TavdaWindow
    {
        public readonly struct Cell
        {
            public readonly string Id;
            public readonly double MinX, MinZ, MaxX, MaxZ;

            public Cell(string id, double minX, double minZ, double maxX, double maxZ)
            {
                Id = id;
                MinX = minX;
                MinZ = minZ;
                MaxX = maxX;
                MaxZ = maxZ;
            }

            internal bool Within(Focus focus, double radius)
            {
                // Distance to the closest point of the box, including diagonal neighbors.
                double dx = Math.Max(0, Math.Max(MinX - focus.X, focus.X - MaxX));
                double dz = Math.Max(0, Math.Max(MinZ - focus.Z, focus.Z - MaxZ));
                if (dx > radius || dz > radius) return false;
                if (dx == 0 || dz == 0) return true;
                if (dx == radius || dz == radius) return false;

                // Keep squared distances representable even for extreme finite inputs.
                if (radius < 1e-150 || radius > 1e150)
                {
                    dx /= radius;
                    dz /= radius;
                    radius = 1;
                }
                return dx * dx + dz * dz <= radius * radius;
            }
        }

        public readonly struct Focus
        {
            public readonly double X, Z;
            public readonly bool Vehicle;

            public Focus(double x, double z, bool vehicle)
            {
                X = x;
                Z = z;
                Vehicle = vehicle;
            }
        }

        private readonly Cell[] cells;
        private readonly Dictionary<string, int> index;
        private readonly double walk, drive, hysteresis;

        public TavdaWindow(IEnumerable<Cell> cells, double walkMetres = 24,
            double driveMetres = 90, double hysteresisMetres = 12)
        {
            if (cells == null) throw new ArgumentNullException(nameof(cells));
            if (!Finite(walkMetres) || walkMetres < 0)
                throw new ArgumentOutOfRangeException(nameof(walkMetres));
            if (!Finite(driveMetres) || driveMetres < walkMetres)
                throw new ArgumentOutOfRangeException(nameof(driveMetres));
            if (hysteresisMetres < 0 || !Finite(driveMetres + hysteresisMetres))
                throw new ArgumentOutOfRangeException(nameof(hysteresisMetres));
            walk = walkMetres;
            drive = driveMetres;
            hysteresis = hysteresisMetres;

            this.cells = new List<Cell>(cells).ToArray();
            if (this.cells.Length == 0)
                throw new ArgumentException("Empty district.", nameof(cells));
            Array.Sort(this.cells, (a, b) => StringComparer.Ordinal.Compare(a.Id, b.Id));
            index = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < this.cells.Length; i++)
            {
                Cell c = this.cells[i];
                if (string.IsNullOrWhiteSpace(c.Id) || c.Id != c.Id.Trim() || index.ContainsKey(c.Id))
                    throw new ArgumentException("Invalid or duplicate cell ID " + c.Id, nameof(cells));
                if (!Finite(c.MinX) || !Finite(c.MinZ) || !Finite(c.MaxX) || !Finite(c.MaxZ)
                    || c.MinX >= c.MaxX || c.MinZ >= c.MaxZ)
                    throw new ArgumentException("Invalid bounds for " + c.Id, nameof(cells));
                index.Add(c.Id, i);
            }
        }

        /// <summary>
        /// Return a new ordinal ID snapshot. Pass only committed IDs as previous.
        /// Every explicit occupant is mandatory, even after a jump. Unknown IDs throw.
        /// </summary>
        public string[] Select(IEnumerable<Focus> focuses, IEnumerable<string> previous = null,
            IEnumerable<string> occupied = null)
        {
            if (focuses == null) throw new ArgumentNullException(nameof(focuses));
            var retained = new bool[cells.Length];
            var active = new bool[cells.Length];
            Mark(previous, retained, nameof(previous));
            Mark(occupied, active, nameof(occupied));

            bool any = false;
            foreach (Focus f in focuses)
            {
                if (!Finite(f.X) || !Finite(f.Z))
                    throw new ArgumentException("Non-finite focus.", nameof(focuses));
                any = true;
                double enter = f.Vehicle ? drive : walk;
                // Reconsider the whole catalog so jumps need no intermediate updates.
                for (int i = 0; i < cells.Length; i++)
                    if (!active[i] && cells[i].Within(f, enter + (retained[i] ? hysteresis : 0)))
                        active[i] = true;
            }
            if (!any) throw new ArgumentException("No focus supplied.", nameof(focuses));

            int count = 0;
            foreach (bool selected in active)
                if (selected) count++;
            var result = new string[count];
            int next = 0;
            for (int i = 0; i < cells.Length; i++)
                if (active[i]) result[next++] = cells[i].Id;
            return result;
        }

        private void Mark(IEnumerable<string> ids, bool[] flags, string parameter)
        {
            if (ids == null) return;
            foreach (string id in ids)
            {
                if (id == null || !index.TryGetValue(id, out int i))
                    throw new ArgumentException("Unknown cell ID " + (id ?? "<null>"), parameter);
                flags[i] = true;
            }
        }

        private static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
    }
}
