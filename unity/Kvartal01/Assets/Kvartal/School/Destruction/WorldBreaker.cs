using System;
using Kvartal.Contracts;
using System.Collections.Generic;

namespace Kvartal.School.Destruction
{
    /// <summary>Breakable map prop such as a bench, roof crate, roofing felt, pallet, dugout or concrete block.</summary>
    public sealed class BreakTarget
    {
        public string Kind;
        public OrientedBox Box;
        public float Hp;
        public bool Broken;
    }

    /// <summary>Fence span with an oriented box, gaps along the fence and per-section hit counts.</summary>
    public sealed class FenceSpan
    {
        public OrientedBox Box;
        public readonly List<(float Lo, float Hi)> Gaps = new List<(float, float)>();
        public readonly Dictionary<int, float> Hits = new Dictionary<int, float>();
    }

    public sealed class BreakEvent
    {
        public BreakTarget Target;
        public Vec3 From;
        public float Power;
        public float Mass;
        /// <summary>A block splits into 4 pieces. Each has a box-local center, half-extents and mass.</summary>
        public List<Vec3> BlockPieceOffsets = new List<Vec3>();
        public Vec3 BlockPieceHalf;
        public float BlockPieceMass;
        /// <summary>Impulse per piece = (piece center − from).normalized·power·mass·0.3 + up·mass·2.</summary>
        public List<Vec3> BlockPieceImpulses = new List<Vec3>();
        public Vec3 Impulse;
        public Vec3 TorqueImpulse;
        public string Sound;
    }

    public sealed class FenceBreakEvent
    {
        public FenceSpan Span;
        public float Lx;
        public (float Lo, float Hi) Gap;
        /// <summary>Remaining collision segments between gaps along the fence.</summary>
        public List<(float Lo, float Hi)> Pieces = new List<(float, float)>();
        public Vec3 Push;
    }

    /// <summary>
    /// Node-free port of scripts/school/world_breaker.gd. Blasts destroy district benches, crates, fences and blocks.
    /// Bullets can also destroy light props. The Unity adapter creates visible instances and physics bodies.
    /// </summary>
    public sealed class WorldBreaker
    {
        /// <summary>Durability in rifle hits (machine gun ×0.6, helicopter ×1.2). Zero means blast damage only.</summary>
        public static readonly IReadOnlyDictionary<string, float> Kinds = new Dictionary<string, float>
        {
            { "Bench", 14f }, { "RoofCrate", 4f }, { "RoofFelt", 6f }, { "RoofPallet", 10f }, { "Dugout", 22f }, { "Blocks", 0f },
        };

        public static readonly IReadOnlyDictionary<string, float> Masses = new Dictionary<string, float>
        {
            { "Bench", 30f }, { "RoofCrate", 15f }, { "RoofFelt", 25f }, { "RoofPallet", 120f }, { "Dugout", 80f }, { "Blocks", 600f },
        };

        public static readonly IReadOnlyDictionary<string, float> Sources = new Dictionary<string, float>
        {
            { "rifle", 1.0f }, { "mg", 0.6f }, { "gunship", 1.2f }, { "heli", 0.8f }, { "police", 0.25f },
        };

        public const float DefaultSource = 0.5f;
        public const float FenceHp = 6f;       // hits per fence span
        public const float FenceGap = 1.6f;    // half-width of a fence gap, m
        public const float FenceSearch = 0.6f; // maximum bullet distance from the fence

        public readonly List<BreakTarget> Targets = new List<BreakTarget>();
        public readonly List<FenceSpan> Fences = new List<FenceSpan>();
        readonly IRandom _rnd;

        public WorldBreaker(IRandom random) { _rnd = random; }

        /// <summary>Determines type by node name, then cover size because Godot renames duplicate nodes.</summary>
        public static string KindOf(string name, Vec3 size)
        {
            string clean = name != null && name.StartsWith("@") ? name.Substring(1) : (name ?? "");
            foreach (var k in Kinds)
                if (clean.StartsWith(k.Key, StringComparison.Ordinal)) return k.Key;
            if (Near(size, new Vec3(2.24f, 1.04f, 0.62f))) return "Bench";
            if (Near(size, new Vec3(4.2f, 1.15f, 1.0f))) return "Dugout";
            if (Near(size, new Vec3(2.4f, 1.2f, 0.6f))) return "Blocks";
            float mx = Math.Max(size.X, Math.Max(size.Y, size.Z));
            if (mx <= 0.95f && size.X > 0.5f && Math.Abs(size.X - size.Z) < 0.01f && Math.Abs(size.X - size.Y) < 0.01f) return "RoofCrate";
            return "";
        }

        static bool Near(Vec3 a, Vec3 b) =>
            Math.Abs(a.X - b.X) < 1e-4f && Math.Abs(a.Y - b.Y) < 1e-4f && Math.Abs(a.Z - b.Z) < 1e-4f;

        public BreakTarget AddTarget(string kind, OrientedBox box)
        {
            var t = new BreakTarget { Kind = kind, Box = box, Hp = Kinds[kind] };
            Targets.Add(t);
            return t;
        }

        public FenceSpan AddFence(OrientedBox box)
        {
            var f = new FenceSpan { Box = box };
            Fences.Add(f);
            return f;
        }

        // ---------- Bullets ----------

        /// <summary>A bullet reduces prop health. The prop breaks at zero. Returns null if it survives.</summary>
        public BreakEvent OnBulletTarget(BreakTarget t, string source, Vec3 position, Vec3 velocity)
        {
            float dmg = source != null && Sources.TryGetValue(source, out float s) ? s : DefaultSource;
            if (t.Broken || !(t.Hp > 0f)) return null;
            t.Hp -= dmg;
            if (t.Hp <= 0f) return Break(t, position - velocity.Normalized(), 3.0f);
            return null;
        }

        public FenceSpan FenceAt(Vec3 p)
        {
            FenceSpan best = null;
            float bd = FenceSearch;
            foreach (FenceSpan f in Fences)
            {
                float d = f.Box.DistanceTo(p);
                if (d < bd) { bd = d; best = f; }
            }
            return best;
        }

        /// <summary>Fence hits accumulate per section of width 2·FENCE_GAP. Each section breaks at the threshold.</summary>
        public FenceBreakEvent OnBulletFence(string source, Vec3 position, Vec3 velocity)
        {
            FenceSpan f = FenceAt(position);
            if (f == null) return null;
            float dmg = source != null && Sources.TryGetValue(source, out float s) ? s : DefaultSource;
            float lx = f.Box.ToLocal(position).X;
            int key = (int)Math.Round(lx / (FenceGap * 2f), MidpointRounding.AwayFromZero);
            f.Hits.TryGetValue(key, out float cur);
            f.Hits[key] = cur + dmg;
            if (f.Hits[key] >= FenceHp) return BreakFence(f, key * FenceGap * 2f, velocity * 0.02f);
            return null;
        }

        // ---------- Blasts ----------

        /// <summary>A blast of strength power destroys everything within 5·power + 1.5 m, but blocks only within 0.45 times that radius.</summary>
        public (List<BreakEvent> Targets, List<FenceBreakEvent> Fences) ApplyBlast(Vec3 pos, float power)
        {
            float r = 5f * power + 1.5f;
            var ts = new List<BreakEvent>();
            var fs = new List<FenceBreakEvent>();
            foreach (BreakTarget t in Targets)
            {
                if (t.Broken) continue;
                float d = t.Box.DistanceTo(pos);
                float need = r * (t.Kind == "Blocks" ? 0.45f : 1.0f);
                if (d < need) ts.Add(Break(t, pos, 9f * power * (1f - d / Math.Max(need, 0.1f)) + 3f));
            }
            foreach (FenceSpan f in Fences)
            {
                float d = f.Box.DistanceTo(pos);
                if (d < r)
                {
                    float lx = Mathf.Clamp(f.Box.ToLocal(pos).X, -f.Box.Half.X, f.Box.Half.X);
                    FenceBreakEvent e = BreakFence(f, lx, Vec3.Up * 2f);
                    if (e != null) fs.Add(e);
                }
            }
            return (ts, fs);
        }

        // ---------- Breakage ----------

        BreakEvent Break(BreakTarget t, Vec3 from, float power)
        {
            t.Broken = true;
            float mass = Masses[t.Kind];
            var e = new BreakEvent { Target = t, From = from, Power = power, Mass = mass,
                Sound = t.Kind == "Bench" || t.Kind == "Dugout" ? SurfaceKinds.Metal : SurfaceKinds.Stone };
            if (t.Kind == "Blocks")
            {
                // A concrete block splits into 4 pieces.
                Vec3 h = new Vec3(t.Box.Half.X * 0.5f, t.Box.Half.Y * 0.5f, t.Box.Half.Z);
                e.BlockPieceHalf = h;
                e.BlockPieceMass = mass / 4f;
                for (int i = 0; i < 4; i++)
                {
                    var off = new Vec3(((i % 2) - 0.5f) * t.Box.Half.X, ((i / 2) - 0.5f) * t.Box.Half.Y, 0);
                    e.BlockPieceOffsets.Add(off);
                    Vec3 origin = t.Box.Center + t.Box.Basis.Xform(off);
                    e.BlockPieceImpulses.Add((origin - from).Normalized() * power * e.BlockPieceMass * 0.3f + Vec3.Up * e.BlockPieceMass * 2f);
                }
            }
            else
            {
                Vec3 dir = (t.Box.Center - from).Normalized() + new Vec3(0, 0.6f, 0);
                e.Impulse = dir * power * mass * 0.35f;
                float tx = _rnd.Next() - 0.5f, ty = _rnd.Next() - 0.5f, tz = _rnd.Next() - 0.5f;
                e.TorqueImpulse = new Vec3(tx, ty, tz) * mass * 3f;
            }
            return e;
        }

        /// <summary>Opens a gap around lx along the fence. Returns null if already broken.</summary>
        public FenceBreakEvent BreakFence(FenceSpan f, float lx, Vec3 push)
        {
            var g = (Lo: lx - FenceGap, Hi: lx + FenceGap);
            foreach (var e in f.Gaps)
                if (g.Lo < e.Hi && g.Hi > e.Lo) return null;   // already broken
            f.Gaps.Add(g);
            var cuts = new List<(float Lo, float Hi)>(f.Gaps);
            cuts.Sort((a, b) => a.Lo.CompareTo(b.Lo));
            float start = -f.Box.Half.X;
            var ev = new FenceBreakEvent { Span = f, Lx = lx, Gap = g, Push = push };
            foreach (var c in cuts)
            {
                if (c.Lo > start) ev.Pieces.Add((start, c.Lo));
                start = Math.Max(start, c.Hi);
            }
            if (start < f.Box.Half.X) ev.Pieces.Add((start, f.Box.Half.X));
            return ev;
        }
    }
}
