using System;

namespace Kvartal.DemoRange
{
    public enum FractureKind { Glass, Wood, Brick, Crate }

    // Local metres relative to the source box centre. Sizes are full extents.
    public readonly struct FractureCell
    {
        public readonly float X, Y, Z, SizeX, SizeY, SizeZ;

        internal FractureCell(bool thinX, float left, float right, float bottom, float top,
            float near, float far)
        {
            float across = (left + right) * .5f;
            float depth = (near + far) * .5f;
            X = thinX ? depth : across;
            Y = (bottom + top) * .5f;
            Z = thinX ? across : depth;
            SizeX = thinX ? far - near : right - left;
            SizeY = top - bottom;
            SizeZ = thinX ? right - left : far - near;
        }

        internal float DistanceSquared(float x, float y, float z)
        {
            float dx = Math.Max(0f, Math.Abs(x - X) - SizeX * .5f);
            float dy = Math.Max(0f, Math.Abs(y - Y) - SizeY * .5f);
            float dz = Math.Max(0f, Math.Abs(z - Z) - SizeZ * .5f);
            return dx * dx + dy * dy + dz * dz;
        }
    }

    // One mask for both visible pieces and collision. No Unity or physics dependency.
    public sealed class CourtyardFracture
    {
        const float ContactTolerance = .001f;
        readonly FractureCell[] cells;

        public int Count => cells.Length;
        public int Remaining { get; private set; }
        public ulong IntactMask { get; private set; }
        public bool UseOriginal => Remaining == Count;
        public FractureCell this[int index] => cells[index];

        public CourtyardFracture(FractureKind kind, float sizeX, float sizeY, float sizeZ)
        {
            CheckSize(sizeX, nameof(sizeX));
            CheckSize(sizeY, nameof(sizeY));
            CheckSize(sizeZ, nameof(sizeZ));
            bool thinX = sizeX < sizeZ;
            float width = thinX ? sizeZ : sizeX;
            float depth = thinX ? sizeX : sizeZ;
            int rows, columns, layers = 1;
            switch (kind)
            {
                case FractureKind.Glass:
                    rows = Divisions(sizeY, .26f, 8);
                    columns = Divisions(width, .26f, 8);
                    break;
                case FractureKind.Wood:
                    rows = 2;
                    columns = Divisions(width, .18f, 8);
                    break;
                case FractureKind.Brick:
                    rows = Divisions(sizeY, .30f, 8);
                    columns = Divisions(width, .46f, 7);
                    break;
                case FractureKind.Crate:
                    rows = columns = 3;
                    layers = 2;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind));
            }

            // Running bond adds two half bricks in place of one on alternating rows.
            int extra = kind == FractureKind.Brick ? rows / 2 : 0;
            cells = new FractureCell[rows * columns * layers + extra];
            int index = 0;
            for (int layer = 0; layer < layers; ++layer)
            for (int row = 0; row < rows; ++row)
            {
                bool stagger = kind == FractureKind.Brick && row % 2 == 1;
                int span = columns + (stagger ? 1 : 0);
                float left = -.5f * width;
                for (int col = 0; col < span; ++col)
                {
                    float cut = col + 1;
                    if (stagger) cut -= .5f;
                    // Vary glass seams per row. Adjacent boxes always share the same cut.
                    if (kind == FractureKind.Glass) cut += ((row * 3 + col * 2) % 5 - 2) * .09f;
                    float right = col + 1 == span ? width * .5f : width * (cut / columns - .5f);
                    cells[index++] = new FractureCell(thinX, left, right,
                        sizeY * ((float)row / rows - .5f), sizeY * ((row + 1f) / rows - .5f),
                        depth * ((float)layer / layers - .5f), depth * ((layer + 1f) / layers - .5f));
                    left = right;
                }
            }
            Reset();
        }

        static int Divisions(float size, float pitch, int limit)
            => (int)Math.Min(limit, Math.Max(2f, size / pitch + .5f));

        static void CheckSize(float size, string name)
        {
            if (!(size > 0f) || float.IsInfinity(size))
                throw new ArgumentOutOfRangeException(name);
        }

        public bool IsIntact(int index)
        {
            if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
            return (IntactMask & (1UL << index)) != 0;
        }

        public bool CellEnabled(int index) => IsIntact(index) && !UseOriginal;

        // Stable even inside a breach. Never redirect a stale contact into the nearest survivor.
        public int Find(float x, float y, float z)
        {
            int best = -1;
            float distance = ContactTolerance * ContactTolerance;
            for (int i = 0; i < Count; ++i)
            {
                float d = cells[i].DistanceSquared(x, y, z);
                if (!(d < distance)) continue;
                best = i;
                distance = d;
                if (d == 0f) break;
            }
            return best;
        }

        public int Break(float x, float y, float z, float radius, int maxCells)
            => BreakCell(Find(x, y, z), x, y, z, radius, maxCells);

        // Prefer the actual collider's index on a shared boundary, e.g. a crate's exposed back layer.
        public int BreakCell(int index, float x, float y, float z, float radius, int maxCells)
        {
            if (index < 0 || index >= Count || !IsIntact(index) || maxCells <= 0 ||
                !(radius >= 0f) || float.IsInfinity(radius) ||
                !(cells[index].DistanceSquared(x, y, z) < ContactTolerance * ContactTolerance))
                return 0;

            int before = Remaining;
            Remove(index);
            float limit = radius * radius;
            while (radius > 0f && Remaining > 0 && before - Remaining < maxCells)
            {
                int nearest = -1;
                float best = limit;
                for (int i = 0; i < Count; ++i)
                {
                    if (!IsIntact(i)) continue;
                    float d = cells[i].DistanceSquared(x, y, z);
                    if (d <= best && (nearest < 0 || d < best))
                    {
                        nearest = i;
                        best = d;
                    }
                }
                if (nearest < 0) break;
                Remove(nearest);
            }
            return before - Remaining;
        }

        void Remove(int index)
        {
            IntactMask &= ~(1UL << index);
            --Remaining;
        }

        public int BreakAll()
        {
            int removed = Remaining;
            IntactMask = 0;
            Remaining = 0;
            return removed;
        }

        public void Reset()
        {
            IntactMask = ulong.MaxValue >> (64 - Count);
            Remaining = Count;
        }
    }
}
