using System;
using System.Numerics;
using Kvartal.Contracts;

namespace Kvartal.Vehicles.Niva
{
    /// <summary>Математика Godot 4 для чисел вершин и преобразований: float32 в векторах, double в скалярах, порядок действий как в движке.</summary>
    public static class G
    {
        public static double Clamp(double v, double lo, double hi) => v < lo ? lo : (v > hi ? hi : v);
        public static double Lerp(double a, double b, double t) => a + (b - a) * t;

        public static double Smoothstep(double from, double to, double x)
        {
            if (Math.Abs(from - to) <= 1e-5 * Math.Max(Math.Abs(from), 1.0)) return x < from ? 0.0 : 1.0;
            double s = Clamp((x - from) / (to - from), 0.0, 1.0);
            return s * s * (3.0 - 2.0 * s);
        }

        public static float Dot(Vector3 a, Vector3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        public static float LengthSquared(Vector3 v) => v.X * v.X + v.Y * v.Y + v.Z * v.Z;
        public static float Length(Vector3 v) => (float)Math.Sqrt(LengthSquared(v));
        public static float DistanceSquared(Vector3 a, Vector3 b) => LengthSquared(a - b);
        public static float Distance(Vector3 a, Vector3 b) => Length(a - b);

        /// <summary>Vector3.normalized: нулевой вектор остаётся нулевым.</summary>
        public static Vector3 Normalized(Vector3 v)
        {
            float l = LengthSquared(v);
            if (l == 0f) return v;
            l = (float)Math.Sqrt(l);
            return new Vector3(v.X / l, v.Y / l, v.Z / l);
        }

        public static Vector3 LimitLength(Vector3 v, double max)
        {
            float l = Length(v);
            if (l > 0f && (float)max < l)
            {
                v = new Vector3(v.X / l, v.Y / l, v.Z / l);
                float m = (float)max;
                v = new Vector3(v.X * m, v.Y * m, v.Z * m);
            }
            return v;
        }

        /// <summary>Vector3 * float: скаляр сначала приводится к float32, как при вызове оператора из GDScript.</summary>
        public static Vector3 Mul(Vector3 v, double s) { float f = (float)s; return new Vector3(v.X * f, v.Y * f, v.Z * f); }

        /// <summary>roundi: от нуля при половинке.</summary>
        public static int RoundI(double v) => (int)Math.Round(v, MidpointRounding.AwayFromZero);

        /// <summary>Мост на границе модуля: System.Numerics.Vector3 <-> Kvartal.Contracts.Vec3.</summary>
        public static Vec3 ToContract(Vector3 v) => new Vec3(v.X, v.Y, v.Z);
        public static Vector3 FromContract(Vec3 v) => new Vector3(v.X, v.Y, v.Z);
    }

    /// <summary>Basis из Godot: хранит строки, умножение и обращение как в движке.</summary>
    public readonly struct Basis
    {
        public readonly Vector3 R0, R1, R2;
        public Basis(Vector3 r0, Vector3 r1, Vector3 r2) { R0 = r0; R1 = r1; R2 = r2; }

        public static readonly Basis Identity = new Basis(new Vector3(1, 0, 0), new Vector3(0, 1, 0), new Vector3(0, 0, 1));

        /// <summary>Из столбцов x, y, z (как Basis.x, .y, .z в Godot).</summary>
        public static Basis FromColumns(Vector3 x, Vector3 y, Vector3 z) =>
            new Basis(new Vector3(x.X, y.X, z.X), new Vector3(x.Y, y.Y, z.Y), new Vector3(x.Z, y.Z, z.Z));

        public Vector3 ColX => new Vector3(R0.X, R1.X, R2.X);
        public Vector3 ColY => new Vector3(R0.Y, R1.Y, R2.Y);
        public Vector3 ColZ => new Vector3(R0.Z, R1.Z, R2.Z);

        /// <summary>Basis(axis, angle): поворот вокруг нормированной оси.</summary>
        public static Basis Axis(Vector3 axis, double angle)
        {
            float x = axis.X, y = axis.Y, z = axis.Z;
            float cosine = (float)Math.Cos((float)angle);
            float sine = (float)Math.Sin((float)angle);
            float t = 1f - cosine;
            float xx = x * x, yy = y * y, zz = z * z;
            float xyzt = x * y * t, zyxs = z * sine;
            float xzyt = x * z * t, yzxs = y * sine;
            float yzxt = y * z * t, xzys = x * sine;
            return new Basis(
                new Vector3(xx + cosine * (1f - xx), xyzt - zyxs, xzyt + yzxs),
                new Vector3(xyzt + zyxs, yy + cosine * (1f - yy), yzxt - xzys),
                new Vector3(xzyt - yzxs, yzxt + xzys, zz + cosine * (1f - zz)));
        }

        public Vector3 Xform(Vector3 v) => new Vector3(G.Dot(R0, v), G.Dot(R1, v), G.Dot(R2, v));

        public static Basis operator *(Basis a, Basis b)
        {
            Vector3 cx = b.ColX, cy = b.ColY, cz = b.ColZ;
            return new Basis(
                new Vector3(G.Dot(cx, a.R0), G.Dot(cy, a.R0), G.Dot(cz, a.R0)),
                new Vector3(G.Dot(cx, a.R1), G.Dot(cy, a.R1), G.Dot(cz, a.R1)),
                new Vector3(G.Dot(cx, a.R2), G.Dot(cy, a.R2), G.Dot(cz, a.R2)));
        }

        static float Cofac(Vector3[] r, int r1, int c1, int r2, int c2) =>
            Comp(r[r1], c1) * Comp(r[r2], c2) - Comp(r[r1], c2) * Comp(r[r2], c1);

        static float Comp(Vector3 v, int i) => i == 0 ? v.X : (i == 1 ? v.Y : v.Z);

        public Basis Inverse()
        {
            var r = new[] { R0, R1, R2 };
            float c0 = Cofac(r, 1, 1, 2, 2), c1 = Cofac(r, 1, 2, 2, 0), c2 = Cofac(r, 1, 0, 2, 1);
            float det = R0.X * c0 + R0.Y * c1 + R0.Z * c2;
            float s = 1f / det;
            return new Basis(
                new Vector3(c0 * s, Cofac(r, 0, 2, 2, 1) * s, Cofac(r, 0, 1, 1, 2) * s),
                new Vector3(c1 * s, Cofac(r, 0, 0, 2, 2) * s, Cofac(r, 0, 2, 1, 0) * s),
                new Vector3(c2 * s, Cofac(r, 0, 1, 2, 0) * s, Cofac(r, 0, 0, 1, 1) * s));
        }
    }

    /// <summary>Transform3D: базис и начало.</summary>
    public readonly struct Xf
    {
        public readonly Basis Basis;
        public readonly Vector3 Origin;
        public Xf(Basis basis, Vector3 origin) { Basis = basis; Origin = origin; }

        public static readonly Xf Identity = new Xf(Basis.Identity, Vector3.Zero);

        public Vector3 Xform(Vector3 v) => Basis.Xform(v) + Origin;

        public Xf AffineInverse()
        {
            Basis inv = Basis.Inverse();
            return new Xf(inv, inv.Xform(-Origin));
        }

        public static Xf operator *(Xf a, Xf b) => new Xf(a.Basis * b.Basis, a.Xform(b.Origin));
    }

    /// <summary>AABB из Godot (начало и размер).</summary>
    public readonly struct Aabb
    {
        public readonly Vector3 Position, Size;
        public Aabb(Vector3 position, Vector3 size) { Position = position; Size = size; }

        public Vector3 Center => Position + Size * 0.5f;

        public Aabb Grow(double by)
        {
            float f = (float)by;
            return new Aabb(new Vector3(Position.X - f, Position.Y - f, Position.Z - f), new Vector3(Size.X + 2f * f, Size.Y + 2f * f, Size.Z + 2f * f));
        }

        public bool HasPoint(Vector3 p) =>
            !(p.X < Position.X || p.Y < Position.Y || p.Z < Position.Z
              || p.X > Position.X + Size.X || p.Y > Position.Y + Size.Y || p.Z > Position.Z + Size.Z);
    }
}
