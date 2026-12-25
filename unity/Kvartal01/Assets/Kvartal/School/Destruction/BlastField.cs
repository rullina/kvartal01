using System;
using Kvartal.Contracts;
using System.Collections.Generic;

namespace Kvartal.School.Destruction
{
    public sealed class WindowRef
    {
        public Vec3 Position;
        public GlassPane Glass;
    }

    public sealed class PropRef
    {
        public Vec3 Position;
        public float Mass;
        public bool Frozen;
    }

    public readonly struct PropKick
    {
        public readonly PropRef Prop;
        public readonly Vec3 Impulse, TorqueImpulse;
        public PropKick(PropRef prop, Vec3 impulse, Vec3 torque) { Prop = prop; Impulse = impulse; TorqueImpulse = torque; }
    }

    public sealed class BlastResult
    {
        public int Removed;
        public List<PropKick> Kicks = new List<PropKick>();
        public List<(WindowRef Window, GlassShatter Shatter)> Windows = new List<(WindowRef, GlassShatter)>();
        public bool Dust;
        public float DustRadius;
    }

    /// <summary>Port of School.blast and School.apply_blast for wall cells, glass and furniture.</summary>
    public static class BlastField
    {
        public const float WindowFactor = 3f;
        public const float PropFactor = 3f;

        /// <summary>Blast ranges are radius for wall cells, radius*3+1 for glass and radius*3 for props.</summary>
        public static BlastResult Blast(Vec3 pos, float radius, float power, IEnumerable<SchoolWall> walls,
            IEnumerable<WindowRef> windows, IEnumerable<PropRef> props, IRandom rnd)
        {
            var res = new BlastResult { DustRadius = radius };
            var zone = new Aabb(pos - Vec3.One * (radius + 0.5f), Vec3.One * (radius * 2f + 1f));
            foreach (SchoolWall w in walls)
                if (w.WorldAabb().Intersects(zone)) res.Removed += w.Blast(pos, radius, power);
            foreach (WindowRef win in windows)
                if (win.Position.DistanceTo(pos) < radius * WindowFactor + 1f)
                    res.Windows.Add((win, win.Glass.Shatter((win.Position - pos).Normalized() * power)));
            foreach (PropRef p in props)
            {
                float d = p.Position.DistanceTo(pos);
                if (d < radius * PropFactor)
                {
                    p.Frozen = false;
                    Vec3 dir = (p.Position - pos + new Vec3(0, 0.3f, 0)).Normalized();
                    Vec3 impulse = dir * power * p.Mass * 0.6f / Math.Max(d, 0.5f);
                    float tx = rnd.Next() - 0.5f, ty = rnd.Next() - 0.5f, tz = rnd.Next() - 0.5f;
                    res.Kicks.Add(new PropKick(p, impulse, new Vec3(tx, ty, tz) * p.Mass * 2f));
                }
            }
            if (res.Removed > 0) { res.Dust = true; }
            return res;
        }

        /// <summary>apply_blast triggers a blast of strength power, then a shock wave that reaches windows up to 7·power + 2 m away.</summary>
        public static BlastResult ApplyBlast(Vec3 pos, float power, IEnumerable<SchoolWall> walls,
            IEnumerable<WindowRef> windows, IEnumerable<PropRef> props, IRandom rnd)
        {
            var windowList = new List<WindowRef>(windows);
            BlastResult res = Blast(pos, Mathf.Clamp(power * 1.4f, 0.8f, 2.2f), power * 10f, walls, windowList, props, rnd);
            foreach (WindowRef win in windowList)
            {
                if (win.Position.DistanceTo(pos) < 7f * power + 2f)
                {
                    GlassShatter s = win.Glass.Shatter((win.Position - pos).Normalized() * 4f);
                    if (s != null) res.Windows.Add((win, s));
                }
            }
            return res;
        }
    }
}
