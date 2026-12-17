using System;
using System.Collections.Generic;
using Kvartal.Core.Ballistics;

namespace Kvartal.Vehicles.Police
{
    /// <summary>
    /// Путь машины: сглаженная кривая Безье через точки (Curve3D из Godot) и выборка по пройденному расстоянию.
    /// Повторяет запекание Curve3D 4.x: каждый сегмент делится пополам, пока хорда длиннее bakeInterval
    /// (не более 10 уровней), длина — сумма хорд, sample_baked с кубической интерполяцией (Catmull-Rom).
    /// Касательные те же, что в vehicle.gd: (следующая − предыдущая) × 0.25, на концах вдвое короче.
    /// </summary>
    public sealed class BezierPath
    {
        const int MaxStages = 10;

        readonly Vec3[] baked;
        readonly double[] dist;

        /// <summary>get_baked_length().</summary>
        public double Length { get; }

        public int Count => baked.Length;

        public BezierPath(IReadOnlyList<Vec3> points, double bakeInterval = 0.5)
        {
            int n = points.Count;
            if (n < 2) throw new ArgumentException("нужно минимум две точки");
            var pos = new Vec3[n];
            var tin = new Vec3[n];
            var tout = new Vec3[n];
            for (int i = 0; i < n; i++)
            {
                Vec3 p = points[i];
                Vec3 prev = points[Math.Max(0, i - 1)];
                Vec3 nxt = points[Math.Min(n - 1, i + 1)];
                Vec3 tan = (nxt - prev) * 0.25f;
                if (i == 0 || i == n - 1) tan = tan * 0.5f;
                pos[i] = p; tin[i] = -tan; tout[i] = tan;
            }

            var list = new List<Vec3> { pos[0] };
            for (int i = 0; i < n - 1; i++)
            {
                var mids = new SortedDictionary<float, Vec3>();
                Bake(mids, 0f, 1f, pos[i], tout[i], pos[i + 1], tin[i + 1], 0, (float)bakeInterval);
                foreach (var kv in mids) list.Add(kv.Value);
                list.Add(pos[i + 1]);
            }
            baked = list.ToArray();
            dist = new double[baked.Length];
            float acc = 0f;
            for (int i = 1; i < baked.Length; i++)
            {
                acc += baked[i].DistanceTo(baked[i - 1]);
                dist[i] = acc;
            }
            Length = dist[dist.Length - 1];
        }

        static Vec3 Bezier(Vec3 a, Vec3 c1, Vec3 c2, Vec3 b, float t)
        {
            float omt = 1.0f - t, omt2 = omt * omt, omt3 = omt2 * omt, t2 = t * t, t3 = t2 * t;
            return a * omt3 + c1 * omt2 * t * 3.0f + c2 * omt * t2 * 3.0f + b * t3;
        }

        static void Bake(SortedDictionary<float, Vec3> r, float begin, float end, Vec3 a, Vec3 outA, Vec3 b, Vec3 inB, int depth, float length)
        {
            Vec3 beg = Bezier(a, a + outA, b + inB, b, begin);
            Vec3 en = Bezier(a, a + outA, b + inB, b, end);
            float l = beg.DistanceTo(en);
            if (l > length && depth < MaxStages)
            {
                float mp = (begin + end) * 0.5f;
                r[mp] = Bezier(a, a + outA, b + inB, b, mp);
                Bake(r, begin, mp, a, outA, b, inB, depth + 1, length);
                Bake(r, mp, end, a, outA, b, inB, depth + 1, length);
            }
        }

        /// <summary>sample_baked(offset, cubic=true): точка на расстоянии offset вдоль пути.</summary>
        public Vec3 Sample(double offset)
        {
            int bpc = baked.Length;
            if (offset <= 0.0) return baked[0];
            if (offset >= Length) return baked[bpc - 1];
            int lo = 0, hi = bpc - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) / 2;
                if (dist[mid] <= offset) lo = mid; else hi = mid;
            }
            int idx = lo;
            double d0 = dist[idx], d1 = dist[idx + 1];
            double frac = d1 > d0 ? (offset - d0) / (d1 - d0) : 0.0;
            Vec3 pre = idx > 0 ? baked[idx - 1] : baked[idx];
            Vec3 post = idx < bpc - 2 ? baked[idx + 2] : baked[idx + 1];
            return Cubic(baked[idx], baked[idx + 1], pre, post, frac);
        }

        static Vec3 Cubic(Vec3 from, Vec3 to, Vec3 pre, Vec3 post, double w) =>
            new Vec3(Cubic(from.X, to.X, pre.X, post.X, w), Cubic(from.Y, to.Y, pre.Y, post.Y, w), Cubic(from.Z, to.Z, pre.Z, post.Z, w));

        static float Cubic(double from, double to, double pre, double post, double w) =>
            (float)(0.5 * ((from * 2.0) + (-pre + to) * w + (2.0 * pre - 5.0 * from + 4.0 * to - post) * (w * w) + (-pre + 3.0 * from - 3.0 * to + post) * (w * w * w)));
    }
}
