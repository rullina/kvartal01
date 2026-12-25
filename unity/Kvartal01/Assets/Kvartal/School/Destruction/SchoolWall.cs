using System;
using Kvartal.Contracts;
using System.Collections.Generic;

namespace Kvartal.School.Destruction
{
    /// <summary>Merged collision rectangle in cell indices, columns [I0, I1), rows [J0, J1).</summary>
    public readonly struct CollisionRect
    {
        public readonly int I0, I1, J0, J1;
        public CollisionRect(int i0, int i1, int j0, int j1) { I0 = i0; I1 = i1; J0 = j0; J1 = j1; }
    }

    /// <summary>
    /// Port of scripts/school/dwall.gd. The destructible wall is a rectangular grid of ~0.5 m cells aligned to openings.
    /// blast() removes cells within its radius. Unsupported chunks fall intact.
    /// The Unity adapter handles rendering and physics using Alive and CollisionRects for visibility and collision.
    /// </summary>
    public sealed class SchoolWall : ISurface, IBulletTarget
    {
        public const float Cell = 0.5f;
        public const int ChunkCells = 24;
        public const int ChunkSpan = 5;   // Avoid treating a 24-cell strip as one beam.

        static readonly Vec2i[] Neighbours = { new Vec2i(-1, 0), new Vec2i(1, 0), new Vec2i(0, -1), new Vec2i(0, 1) };

        /// <summary>Damage per hit as a fraction of cell health. Exterior brick walls resist more than partitions.</summary>
        public static readonly IReadOnlyDictionary<string, float> BulletDamage = new Dictionary<string, float>
        {
            { "gunship", 0.34f }, { "mg", 0.2f }, { "heli", 0.16f }, { "rifle", 0.12f }, { "police", 0.04f },
        };
        public const float DefaultBullet = 0.08f;

        public float Length = 1f, Y0, Y1 = 3f, Thick = 0.2f;
        public Vec3 Outward;
        public bool Exterior;

        public string SurfaceMeta => Exterior ? SurfaceKinds.Brick : SurfaceKinds.Wall;
        public bool IsVehicle => false;
        public readonly List<Rect> Holes = new List<Rect>();

        public float[] Us, Vs;
        public int Nu, Nv;
        public byte[] Alive;      // 0 = absent (opening or destroyed), 1 = present
        public byte[] CutMark;    // 1 = next to a breach
        public float[] Hp;        // cell health against bullets (1 = intact)
        public float[] Soot;

        /// <summary>World-space wall frame with origin p0 and axes dir, up, normal.</summary>
        public Vec3 Origin { get; private set; }
        public Basis3 Basis { get; private set; } = Basis3.Identity;

        public ISchoolHost Host;
        public IRandom Random;
        public List<CollisionRect> CollisionRects { get; private set; } = new List<CollisionRect>();

        /// <summary>Fired when cells change after a blast, bullet hit or fire. Skips initial construction.</summary>
        public event Action CellsChanged;

        public SchoolWall(IRandom random = null) { Random = random ?? new SeededRandom(1); }

        public static SchoolWall Make(Vec2 p0, Vec2 p1, float ya, float yb, float thick, IEnumerable<Rect> openings,
            Vec3? extDir = null, ISchoolHost host = null, IRandom random = null)
        {
            var w = new SchoolWall(random);
            float dx = p1.X - p0.X, dz = p1.Y - p0.Y;
            w.Length = (float)Math.Sqrt((double)dx * dx + (double)dz * dz);
            w.Y0 = ya; w.Y1 = yb; w.Thick = thick;
            var dir = new Vec3(dx, 0, dz) / w.Length;
            Vec3 z = dir.Cross(Vec3.Up);
            w.Basis = new Basis3(dir, Vec3.Up, z);
            w.Origin = new Vec3(p0.X, 0, p0.Y);
            w.Exterior = extDir.HasValue && extDir.Value != Vec3.Zero;
            w.Outward = w.Exterior ? extDir.Value : z;
            if (openings != null) w.Holes.AddRange(openings);
            w.Host = host;
            w.Build();
            return w;
        }

        // ---------- Construction ----------

        /// <summary>Like _ready, builds the grid and initial collision geometry.</summary>
        public void Build()
        {
            Us = Breaks(0f, Length, true);
            Vs = Breaks(Y0, Y1, false);
            Nu = Us.Length - 1; Nv = Vs.Length - 1;
            Alive = new byte[Nu * Nv]; CutMark = new byte[Nu * Nv];
            Hp = new float[Nu * Nv]; Soot = new float[Nu * Nv];
            for (int k = 0; k < Hp.Length; k++) Hp[k] = 1f;
            for (int j = 0; j < Nv; j++)
                for (int i = 0; i < Nu; i++)
                {
                    var c = new Vec2((float)(((double)Us[i] + Us[i + 1]) * 0.5), (float)(((double)Vs[j] + Vs[j + 1]) * 0.5));
                    byte a = 1;
                    foreach (Rect h in Holes) if (h.HasPoint(c)) a = 0;
                    Alive[j * Nu + i] = a;
                }
            Refresh(true);
        }

        float[] Breaks(float a, float b, bool horiz)
        {
            var pts = new List<float> { a, b };
            foreach (Rect h in Holes)
            {
                float lo = horiz ? h.X : h.Y;
                float hi = horiz ? h.EndX : h.EndY;
                if (lo > a + 0.01f && lo < b - 0.01f) pts.Add(lo);
                if (hi > a + 0.01f && hi < b - 0.01f) pts.Add(hi);
            }
            pts.Sort();
            var outp = new List<float>();
            for (int k = 0; k < pts.Count - 1; k++)
            {
                double s = pts[k], e = pts[k + 1];
                if (e - s < 0.02) continue;
                int n = Math.Max(1, (int)Math.Ceiling((e - s) / Cell - 0.15));
                for (int m = 0; m < n; m++) outp.Add((float)(s + (e - s) * m / n));
            }
            outp.Add(b);
            return outp.ToArray();
        }

        // ---------- Coordinate systems ----------

        public Vec3 ToGlobal(Vec3 local) => Origin + Basis.Xform(local);
        public Vec3 ToLocal(Vec3 world) => Basis.XformInv(world - Origin);

        public Vec3 CellWorld(int i, int j) =>
            ToGlobal(new Vec3((float)(((double)Us[i] + Us[i + 1]) * 0.5), (float)(((double)Vs[j] + Vs[j + 1]) * 0.5), 0));

        public Vec3 CellSize(int i, int j) => new Vec3(Us[i + 1] - Us[i], Vs[j + 1] - Vs[j], Thick);

        /// <summary>World AABB enclosing even a rotated wall, as in world_aabb().</summary>
        public Aabb WorldAabb()
        {
            var lo = new Vec3(float.MaxValue, float.MaxValue, float.MaxValue);
            var hi = new Vec3(float.MinValue, float.MinValue, float.MinValue);
            for (int c = 0; c < 8; c++)
            {
                var corner = ToGlobal(new Vec3((c & 1) != 0 ? Length : 0f, (c & 2) != 0 ? Y1 : Y0, (c & 4) != 0 ? Thick * 0.5f : -Thick * 0.5f));
                lo = new Vec3(Math.Min(lo.X, corner.X), Math.Min(lo.Y, corner.Y), Math.Min(lo.Z, corner.Z));
                hi = new Vec3(Math.Max(hi.X, corner.X), Math.Max(hi.Y, corner.Y), Math.Max(hi.Z, corner.Z));
            }
            return new Aabb(lo, hi - lo);
        }

        public int AliveCount()
        {
            int n = 0;
            foreach (byte a in Alive) n += a;
            return n;
        }

        /// <summary>Cell shader data (outward x, facade flag, outward z, chip + soot * 0.4).</summary>
        public (float R, float G, float B, float A) CustomData(int k) =>
            (Outward.X, Exterior ? 1f : 0f, Outward.Z, CutMark[k] + Soot[k] * 0.4f);

        bool Inside(int x, int y) => x >= 0 && x < Nu && y >= 0 && y < Nv;

        void MarkNeighbours(int i, int j)
        {
            foreach (Vec2i o in Neighbours)
            {
                int qx = i + o.X, qy = j + o.Y;
                if (Inside(qx, qy)) CutMark[qy * Nu + qx] = 1;
            }
        }

        // ---------- Collision ----------

        /// <summary>Checks whether the cell under a wall attachment point is intact.</summary>
        public bool SupportsPoint(Vec3 world)
        {
            Vec3 p = ToLocal(world);
            int i = Mathf.BSearch(Us, p.X, false) - 1;
            int j = Mathf.BSearch(Vs, p.Y, false) - 1;
            return i >= 0 && j >= 0 && i < Nu && j < Nv && Alive[j * Nu + i] != 0;
        }

        /// <summary>Merges intact cells into horizontal runs per row, then joins runs vertically into rectangles.</summary>
        void RebuildCollision()
        {
            var open = new List<(int I0, int I1, int J0, int J1)>();
            var rects = new List<CollisionRect>();
            for (int j = 0; j < Nv; j++)
            {
                var runs = new List<(int, int)>();
                int i = 0;
                while (i < Nu)
                {
                    if (Alive[j * Nu + i] == 1)
                    {
                        int s = i;
                        while (i < Nu && Alive[j * Nu + i] == 1) i++;
                        runs.Add((s, i));
                    }
                    else i++;
                }
                for (int o = 0; o < open.Count;)
                {
                    var op = open[o];
                    if (!runs.Contains((op.I0, op.I1)))
                    {
                        rects.Add(new CollisionRect(op.I0, op.I1, op.J0, op.J1));
                        open.RemoveAt(o);
                    }
                    else o++;
                }
                foreach (var run in runs)
                {
                    int idx = open.FindIndex(x => x.I0 == run.Item1 && x.I1 == run.Item2);
                    if (idx >= 0) open[idx] = (open[idx].I0, open[idx].I1, open[idx].J0, j + 1);
                    else open.Add((run.Item1, run.Item2, j, j + 1));
                }
            }
            foreach (var op in open) rects.Add(new CollisionRect(op.I0, op.I1, op.J0, op.J1));
            CollisionRects = rects;
        }

        /// <summary>Collision box center and size in wall coordinates.</summary>
        public (Vec3 Center, Vec3 Size) RectBox(CollisionRect r)
        {
            float u0 = Us[r.I0], u1 = Us[r.I1], v0 = Vs[r.J0], v1 = Vs[r.J1];
            return (new Vec3((u0 + u1) * 0.5f, (v0 + v1) * 0.5f, 0), new Vec3(u1 - u0, v1 - v0, Thick));
        }

        void Refresh(bool all)
        {
            RebuildCollision();
            if (!all) CellsChanged?.Invoke();
        }

        // ---------- Blast ----------

        /// <summary>Blasts at world point p within radius r (m). Returns the number of cells removed.</summary>
        public int Blast(Vec3 p, float r, float power)
        {
            Vec3 l = ToLocal(p);
            float dz = Math.Abs(l.Z);
            if (dz > r + Thick) return 0;
            float rr = (float)Math.Sqrt(Math.Max(r * r - dz * dz, 0.04f));
            var removed = new List<Vec2i>();
            for (int j = 0; j < Nv; j++)
                for (int i = 0; i < Nu; i++)
                {
                    int k = j * Nu + i;
                    if (Alive[k] == 0) continue;
                    var c = new Vec2((float)(((double)Us[i] + Us[i + 1]) * 0.5), (float)(((double)Vs[j] + Vs[j + 1]) * 0.5));
                    float d = c.DistanceTo(new Vec2(l.X, l.Y));
                    if (d < rr * (0.8f + 0.35f * Random.Next()))
                    {
                        Alive[k] = 0;
                        removed.Add(new Vec2i(i, j));
                    }
                }
            if (removed.Count == 0) return 0;
            foreach (Vec2i c in removed)
            {
                MarkNeighbours(c.X, c.Y);
                if (Host != null && Random.Next() < 0.55f)
                {
                    float k = Random.Range(0.45f, 0.85f);
                    Host.SpawnDebris(DebrisFactory.Make(CellWorld(c.X, c.Y), CellSize(c.X, c.Y) * k, p, power, Exterior, Random));
                }
            }
            DropUnsupported(p, power);
            Refresh(false);
            return removed.Count;
        }

        // ---------- Bullets and fire ----------

        /// <summary>A bullet damages the cell under the impact point and ejects it as debris if destroyed.</summary>
        public bool BulletHit(BulletHitInfo info)
        {
            if (info == null) return false;
            Bullet(info);
            return false;
        }

        /// <summary>A bullet (Kvartal.Contracts.BulletHitInfo) damages the struck cell and ejects it as debris if destroyed.</summary>
        public void Bullet(BulletHitInfo info)
        {
            Vec3 l = ToLocal(info.Position);
            int i = Mathf.BSearch(Us, l.X) - 1, j = Mathf.BSearch(Vs, l.Y) - 1;
            if (i < 0 || i >= Nu || j < 0 || j >= Nv) return;
            int k = j * Nu + i;
            if (Alive[k] == 0) return;
            float baseDmg = info.Source != null && BulletDamage.TryGetValue(info.Source, out float b) ? b : DefaultBullet;
            double dmg = baseDmg * (Exterior ? 1.0 : 2.0);
            Hp[k] = (float)(Hp[k] - dmg);
            if (Hp[k] > 0f) return;
            Alive[k] = 0;
            MarkNeighbours(i, j);
            if (Host != null)
            {
                Vec3 cw = CellWorld(i, j);
                Host.SpawnDebris(DebrisFactory.Make(cw, CellSize(i, j) * 0.7f, cw - info.Velocity.Normalized(), 3.0f, Exterior, Random));
                Host.Dust(cw, 0.4f);
            }
            DropUnsupported(CellWorld(i, j), 3.0f);
            Refresh(false);
        }

        /// <summary>Applies soot and burn-through. Returns true if any cell burned through. Call DropScorched afterward.</summary>
        public bool Scorch(Vec3 point, float loss)
        {
            Vec3 p = ToLocal(point);
            bool broken = false;
            int j0 = Math.Max(0, Mathf.BSearch(Vs, p.Y - 0.74f) - 1), j1 = Math.Min(Nv, Mathf.BSearch(Vs, p.Y + 0.74f));
            int i0 = Math.Max(0, Mathf.BSearch(Us, p.X - 0.74f) - 1), i1 = Math.Min(Nu, Mathf.BSearch(Us, p.X + 0.74f));
            for (int j = j0; j < j1; j++)
                for (int i = i0; i < i1; i++)
                {
                    int k = j * Nu + i;
                    if (Alive[k] == 0) continue;
                    float d = CellWorld(i, j).DistanceTo(point - Basis.Z * p.Z);
                    float dose = loss * (1f - Mathf.Smoothstep(0.38f, 0.8f, d));
                    Soot[k] = Math.Min(1f, Soot[k] + dose);
                    Hp[k] = (float)(Hp[k] - dose * (Exterior ? 0.23 : 1.12));
                    if (Hp[k] <= 0f)
                    {
                        Alive[k] = 0;
                        broken = true;
                        Host?.SpawnDebris(DebrisFactory.Make(CellWorld(i, j), CellSize(i, j) * 0.64f, point + Vec3.Up, 0.5f, Exterior, Random));
                        MarkNeighbours(i, j);
                    }
                }
            return broken;
        }

        public void DropScorched(Vec3 point)
        {
            DropUnsupported(point, 0.6f);
            Refresh(false);
        }

        // ---------- Support and chunks ----------

        /// <summary>The wall rests on its base, top slab and ends. Anything disconnected from all supports falls as a chunk.</summary>
        public void DropUnsupported(Vec3 p, float power)
        {
            var seen = new byte[Nu * Nv];
            var stack = new Stack<int>();
            for (int j = 0; j < Nv; j++)
                for (int i = 0; i < Nu; i++)
                {
                    int k = j * Nu + i;
                    if (Alive[k] == 1 && (j == 0 || j == Nv - 1 || i == 0 || i == Nu - 1)) { seen[k] = 1; stack.Push(k); }
                }
            while (stack.Count > 0)
            {
                int k = stack.Pop();
                int i = k % Nu, j = k / Nu;
                for (int q = 0; q < 4; q++)
                {
                    int qx = i + (q == 0 ? 1 : q == 1 ? -1 : 0), qy = j + (q == 2 ? 1 : q == 3 ? -1 : 0);
                    if (!Inside(qx, qy)) continue;
                    int kk = qy * Nu + qx;
                    if (Alive[kk] == 1 && seen[kk] == 0) { seen[kk] = 1; stack.Push(kk); }
                }
            }
            // Only shared faces connect islands, keeping chunks on opposite sides of a door separate.
            for (int k = 0; k < Nu * Nv; k++)
            {
                if (Alive[k] == 0 || seen[k] != 0) continue;
                var island = new List<Vec2i> { new Vec2i(k % Nu, k / Nu) };
                Alive[k] = 0;
                int cursor = 0;
                Vec2i lo = island[0], hi = island[0];
                while (cursor < island.Count && island.Count < ChunkCells)
                {
                    Vec2i c = island[cursor++];
                    foreach (Vec2i offset in Neighbours)
                    {
                        Vec2i other = c + offset;
                        if (!Inside(other.X, other.Y)) continue;
                        int index = other.Y * Nu + other.X;
                        if (Alive[index] == 0 || seen[index] != 0) continue;
                        Vec2i nextLo = lo.Min(other), nextHi = hi.Max(other);
                        if (nextHi.X - nextLo.X >= ChunkSpan || nextHi.Y - nextLo.Y >= ChunkSpan) continue;
                        lo = nextLo; hi = nextHi;
                        Alive[index] = 0;
                        island.Add(other);
                        if (island.Count == ChunkCells) break;
                    }
                }
                if (Host != null) ReleaseIsland(island, p, power);
            }
        }

        /// <summary>Merges adjacent island rectangles into one body per chunk, preserving concave edges and openings.</summary>
        void ReleaseIsland(List<Vec2i> island, Vec3 p, float power)
        {
            var pending = new HashSet<Vec2i>(island);
            var spec = new ChunkSpec { Basis = Basis, Exterior = Exterior, Cells = island.Count };
            float area = 0f;
            foreach (Vec2i c in island)
            {
                if (!pending.Contains(c)) continue;
                int i = c.X + 1;
                while (pending.Contains(new Vec2i(i, c.Y))) i++;
                int j = c.Y;
                while (j < Nv)
                {
                    bool full = true;
                    for (int x = c.X; x < i; x++)
                        if (!pending.Contains(new Vec2i(x, j))) { full = false; break; }
                    if (!full) break;
                    for (int x = c.X; x < i; x++) pending.Remove(new Vec2i(x, j));
                    j++;
                }
                var center = new Vec3((Us[c.X] + Us[i]) * 0.5f, (Vs[c.Y] + Vs[j]) * 0.5f, 0f);
                var size = new Vec3(Us[i] - Us[c.X], Vs[j] - Vs[c.Y], Thick);
                area += size.X * size.Y;
                spec.Boxes.Add((ToGlobal(center), size));
            }
            spec.Area = area;
            Vec3 sum = Vec3.Zero;
            float vol = 0f;
            foreach (var b in spec.Boxes) { sum = sum + b.Center; vol += b.Size.X * b.Size.Y * b.Size.Z; }
            spec.Center = sum / spec.Boxes.Count;
            spec.Mass = Math.Max(vol * DebrisFactory.DensityConcrete, 5f);
            float chunkPower = power * 0.3f;
            spec.LinearVelocity = (spec.Center - p).Normalized() * chunkPower * 0.2f;
            Vec3 normal = Basis.Z.Normalized();
            if (normal.Dot(spec.Center - p) < 0f) normal = -normal;
            float kick = Mathf.Clamp(power * 0.095f, 0f, 1.2f);
            spec.LinearVelocity = spec.LinearVelocity + normal * kick;
            spec.AngularVelocity = Vec3.Up.Cross(normal) * kick;
            Host.SpawnChunk(spec);
        }
    }
}
