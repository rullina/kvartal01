using System;
using System.Numerics;
using Kvartal.Contracts;

namespace Kvartal.School.Fire
{
    /// <summary>
    /// Мелкая математика в духе Godot: нужна, чтобы числа совпадали с GDScript.
    /// Мир в координатах Godot (Y вверх), единицы — метры и секунды.
    /// </summary>
    public static class Geo
    {
        /// <summary>Граница System.Numerics.Vector3 ↔ Kvartal.Contracts.Vec3 (оси Godot).</summary>
        public static Vec3 ToContract(Vector3 v) => new Vec3(v.X, v.Y, v.Z);
        public static Vector3 FromContract(Vec3 v) => new Vector3(v.X, v.Y, v.Z);

        public static float LengthSquared(Vector3 v) => v.X * v.X + v.Y * v.Y + v.Z * v.Z;

        public static float DistanceSquared(Vector3 a, Vector3 b)
        {
            float x = a.X - b.X, y = a.Y - b.Y, z = a.Z - b.Z;
            return x * x + y * y + z * z;
        }

        public static float Dot(Vector3 a, Vector3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

        /// <summary>Как Vector3.normalized() в Godot: нулевой вектор остаётся нулевым.</summary>
        public static Vector3 Normalized(Vector3 v)
        {
            float l = LengthSquared(v);
            if (l == 0f) return Vector3.Zero;
            float s = (float)Math.Sqrt(l);
            return new Vector3(v.X / s, v.Y / s, v.Z / s);
        }

        /// <summary>Как Vector3.limit_length(1.0) в Godot.</summary>
        public static Vector3 LimitLength(Vector3 v, float limit = 1f)
        {
            float l = (float)Math.Sqrt(LengthSquared(v));
            if (l > 0f && limit < l)
            {
                v = new Vector3(v.X / l, v.Y / l, v.Z / l);
                v = new Vector3(v.X * limit, v.Y * limit, v.Z * limit);
            }
            return v;
        }

        public static double Lerp(double a, double b, double t) => a + (b - a) * t;

        public static double Clamp(double v, double lo, double hi) => v < lo ? lo : (v > hi ? hi : v);

        public static double Smoothstep(double from, double to, double x)
        {
            if (Math.Abs(from - to) < 1e-9) return x < from ? 0.0 : 1.0;
            double s = Clamp((x - from) / (to - from), 0.0, 1.0);
            return s * s * (3.0 - 2.0 * s);
        }

        /// <summary>Как Geometry2D.get_closest_point_to_segment.</summary>
        public static Vector2 ClosestPointOnSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 d = p - a;
            Vector2 n = b - a;
            float l2 = n.X * n.X + n.Y * n.Y;
            if (l2 < 1e-20f) return a;
            float t = (n.X * d.X + n.Y * d.Y) / l2;
            if (t <= 0f) return a;
            if (t >= 1f) return b;
            return a + n * t;
        }
    }

    /// <summary>Прямоугольник на плане (X, Z мира), как Rect2 в Godot.</summary>
    public readonly struct Rect2
    {
        public readonly Vector2 Position;
        public readonly Vector2 Size;

        public Rect2(float x, float y, float w, float h) { Position = new Vector2(x, y); Size = new Vector2(w, h); }
        public Rect2(Vector2 position, Vector2 size) { Position = position; Size = size; }

        public Vector2 End => Position + Size;
        public float Area => Size.X * Size.Y;
        public Vector2 Center => Position + Size * 0.5f;

        public bool HasPoint(Vector2 p) =>
            p.X >= Position.X && p.Y >= Position.Y && p.X < Position.X + Size.X && p.Y < Position.Y + Size.Y;

        public bool Encloses(Rect2 b) =>
            b.Position.X >= Position.X && b.Position.Y >= Position.Y &&
            b.Position.X + b.Size.X <= Position.X + Size.X && b.Position.Y + b.Size.Y <= Position.Y + Size.Y;

        public bool Intersects(Rect2 b)
        {
            if (Position.X >= b.Position.X + b.Size.X) return false;
            if (Position.X + Size.X <= b.Position.X) return false;
            if (Position.Y >= b.Position.Y + b.Size.Y) return false;
            if (Position.Y + Size.Y <= b.Position.Y) return false;
            return true;
        }

        public Rect2 Intersection(Rect2 b)
        {
            if (!Intersects(b)) return new Rect2();
            Vector2 lo = new Vector2(Math.Max(b.Position.X, Position.X), Math.Max(b.Position.Y, Position.Y));
            Vector2 hi = new Vector2(Math.Min(b.Position.X + b.Size.X, Position.X + Size.X),
                                     Math.Min(b.Position.Y + b.Size.Y, Position.Y + Size.Y));
            return new Rect2(lo, hi - lo);
        }

        public Rect2 Grow(float by) =>
            new Rect2(Position.X - by, Position.Y - by, Size.X + by * 2f, Size.Y + by * 2f);

        /// <summary>Как School._rect_minus: что остаётся от r после вычитания дыр.</summary>
        public static System.Collections.Generic.List<Rect2> Minus(Rect2 r, System.Collections.Generic.IEnumerable<Rect2> holes)
        {
            var current = new System.Collections.Generic.List<Rect2> { r };
            foreach (var h in holes)
            {
                var next = new System.Collections.Generic.List<Rect2>();
                foreach (var q in current)
                {
                    if (!q.Intersects(h)) { next.Add(q); continue; }
                    var i = q.Intersection(h);
                    if (i.Position.X > q.Position.X) next.Add(new Rect2(q.Position.X, q.Position.Y, i.Position.X - q.Position.X, q.Size.Y));
                    if (i.End.X < q.End.X) next.Add(new Rect2(i.End.X, q.Position.Y, q.End.X - i.End.X, q.Size.Y));
                    if (i.Position.Y > q.Position.Y) next.Add(new Rect2(i.Position.X, q.Position.Y, i.Size.X, i.Position.Y - q.Position.Y));
                    if (i.End.Y < q.End.Y) next.Add(new Rect2(i.Position.X, i.End.Y, i.Size.X, q.End.Y - i.End.Y));
                }
                current = next;
            }
            return current;
        }
    }
}
