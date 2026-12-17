using System;

namespace Kvartal.School.Destruction
{
    /// <summary>Векторы без движка (float, как Vector2/Vector3/Vector2i в Godot).</summary>
    public readonly struct Vec2 : IEquatable<Vec2>
    {
        public readonly float X, Y;
        public Vec2(float x, float y) { X = x; Y = y; }
        public float DistanceTo(Vec2 o) { double dx = X - o.X, dy = Y - o.Y; return (float)Math.Sqrt(dx * dx + dy * dy); }
        public bool Equals(Vec2 o) => X == o.X && Y == o.Y;
        public override bool Equals(object obj) => obj is Vec2 v && Equals(v);
        public override int GetHashCode() => (X, Y).GetHashCode();
        public override string ToString() => "(" + X + ", " + Y + ")";
    }

    public readonly struct Vec2i : IEquatable<Vec2i>
    {
        public readonly int X, Y;
        public Vec2i(int x, int y) { X = x; Y = y; }
        public static Vec2i operator +(Vec2i a, Vec2i b) => new Vec2i(a.X + b.X, a.Y + b.Y);
        public Vec2i Min(Vec2i o) => new Vec2i(Math.Min(X, o.X), Math.Min(Y, o.Y));
        public Vec2i Max(Vec2i o) => new Vec2i(Math.Max(X, o.X), Math.Max(Y, o.Y));
        public bool Equals(Vec2i o) => X == o.X && Y == o.Y;
        public override bool Equals(object obj) => obj is Vec2i v && Equals(v);
        public override int GetHashCode() => (X, Y).GetHashCode();
        public override string ToString() => "(" + X + ", " + Y + ")";
    }

    public readonly struct Vec3 : IEquatable<Vec3>
    {
        public readonly float X, Y, Z;
        public Vec3(float x, float y, float z) { X = x; Y = y; Z = z; }
        public static readonly Vec3 Zero = new Vec3(0, 0, 0);
        public static readonly Vec3 One = new Vec3(1, 1, 1);
        public static readonly Vec3 Up = new Vec3(0, 1, 0);
        public float Length => (float)Math.Sqrt((double)X * X + (double)Y * Y + (double)Z * Z);
        public float LengthSquared => X * X + Y * Y + Z * Z;
        /// <summary>Нулевой вектор остаётся нулевым (как в Godot).</summary>
        public Vec3 Normalized() { float l = Length; return l == 0f ? Zero : new Vec3(X / l, Y / l, Z / l); }
        public float DistanceTo(Vec3 o) => (this - o).Length;
        public float Dot(Vec3 o) => X * o.X + Y * o.Y + Z * o.Z;
        public Vec3 Cross(Vec3 o) => new Vec3(Y * o.Z - Z * o.Y, Z * o.X - X * o.Z, X * o.Y - Y * o.X);
        public static Vec3 operator +(Vec3 a, Vec3 b) => new Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static Vec3 operator -(Vec3 a, Vec3 b) => new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static Vec3 operator -(Vec3 a) => new Vec3(-a.X, -a.Y, -a.Z);
        public static Vec3 operator *(Vec3 a, float k) => new Vec3(a.X * k, a.Y * k, a.Z * k);
        public static Vec3 operator *(float k, Vec3 a) => a * k;
        public static Vec3 operator /(Vec3 a, float k) => new Vec3(a.X / k, a.Y / k, a.Z / k);
        public bool Equals(Vec3 o) => X == o.X && Y == o.Y && Z == o.Z;
        public override bool Equals(object obj) => obj is Vec3 v && Equals(v);
        public override int GetHashCode() => (X, Y, Z).GetHashCode();
        public static bool operator ==(Vec3 a, Vec3 b) => a.Equals(b);
        public static bool operator !=(Vec3 a, Vec3 b) => !a.Equals(b);
        public override string ToString() => "(" + X + ", " + Y + ", " + Z + ")";
    }

    /// <summary>Ортонормированный базис: столбцы X, Y, Z (как Basis в Godot).</summary>
    public readonly struct Basis3
    {
        public readonly Vec3 X, Y, Z;
        public Basis3(Vec3 x, Vec3 y, Vec3 z) { X = x; Y = y; Z = z; }
        public static readonly Basis3 Identity = new Basis3(new Vec3(1, 0, 0), new Vec3(0, 1, 0), new Vec3(0, 0, 1));

        public Vec3 Xform(Vec3 v) => X * v.X + Y * v.Y + Z * v.Z;
        /// <summary>Для ортонормированного базиса обратная матрица равна транспонированной.</summary>
        public Vec3 XformInv(Vec3 v) => new Vec3(v.Dot(X), v.Dot(Y), v.Dot(Z));

        public static Basis3 RotationY(float yaw)
        {
            float c = (float)Math.Cos(yaw), s = (float)Math.Sin(yaw);
            return new Basis3(new Vec3(c, 0, -s), new Vec3(0, 1, 0), new Vec3(s, 0, c));
        }
    }

    /// <summary>Параллелепипед с поворотом: центр, базис и половинные размеры (как Transform3D + BoxShape3D).</summary>
    public readonly struct OrientedBox
    {
        public readonly Vec3 Center;
        public readonly Basis3 Basis;
        public readonly Vec3 Half;
        public OrientedBox(Vec3 center, Basis3 basis, Vec3 half) { Center = center; Basis = basis; Half = half; }

        public Vec3 ToLocal(Vec3 world) => Basis.XformInv(world - Center);

        /// <summary>Расстояние от точки до бокса (0 внутри).</summary>
        public float DistanceTo(Vec3 world)
        {
            Vec3 l = ToLocal(world);
            double qx = Math.Max(Math.Abs(l.X) - Half.X, 0.0), qy = Math.Max(Math.Abs(l.Y) - Half.Y, 0.0), qz = Math.Max(Math.Abs(l.Z) - Half.Z, 0.0);
            return (float)Math.Sqrt(qx * qx + qy * qy + qz * qz);
        }
    }

    public readonly struct Aabb
    {
        public readonly Vec3 Position, Size;
        public Aabb(Vec3 position, Vec3 size) { Position = position; Size = size; }
        public Vec3 Center => Position + Size * 0.5f;

        public bool HasPoint(Vec3 p) =>
            p.X >= Position.X && p.Y >= Position.Y && p.Z >= Position.Z &&
            p.X < Position.X + Size.X && p.Y < Position.Y + Size.Y && p.Z < Position.Z + Size.Z;

        /// <summary>Как AABB.intersects в Godot: касание гранью не считается.</summary>
        public bool Intersects(Aabb o) =>
            Position.X < o.Position.X + o.Size.X && Position.X + Size.X > o.Position.X &&
            Position.Y < o.Position.Y + o.Size.Y && Position.Y + Size.Y > o.Position.Y &&
            Position.Z < o.Position.Z + o.Size.Z && Position.Z + Size.Z > o.Position.Z;
    }

    /// <summary>Прямоугольник проёма (u вдоль стены, y мировой). has_point не включает правую и верхнюю границы.</summary>
    public readonly struct Rect
    {
        public readonly float X, Y, W, H;
        public Rect(float x, float y, float w, float h) { X = x; Y = y; W = w; H = h; }
        public float EndX => X + W;
        public float EndY => Y + H;
        public bool HasPoint(Vec2 p) => p.X >= X && p.Y >= Y && p.X < X + W && p.Y < Y + H;
    }

    /// <summary>Генератор случайных чисел. В Godot randf(); здесь подмена, чтобы тесты были повторяемы.</summary>
    public interface IRandom
    {
        /// <summary>[0, 1)</summary>
        float Next();
    }

    public static class RandomExt
    {
        public static float Range(this IRandom r, float a, float b) => a + (b - a) * r.Next();
    }

    /// <summary>Небольшой детерминированный генератор (xorshift). Не совпадает с RNG Godot: числа сверяются по границам, не по значениям.</summary>
    public sealed class SeededRandom : IRandom
    {
        ulong _s;
        public SeededRandom(ulong seed) { _s = seed * 0x9E3779B97F4A7C15UL + 0x1234567UL; if (_s == 0) _s = 1; Next(); Next(); }
        public float Next()
        {
            _s ^= _s << 13; _s ^= _s >> 7; _s ^= _s << 17;
            return (float)((_s >> 40) & 0xFFFFFF) / 16777216f;
        }
    }

    public static class Mathf
    {
        public static float Clamp(float v, float lo, float hi) => v < lo ? lo : (v > hi ? hi : v);

        /// <summary>smoothstep(from, to, x) как в Godot.</summary>
        public static float Smoothstep(float from, float to, float x)
        {
            if (from == to) return x < from ? 0f : 1f;
            float t = Clamp((x - from) / (to - from), 0f, 1f);
            return t * t * (3f - 2f * t);
        }

        /// <summary>PackedFloat32Array.bsearch(value, before): индекс вставки; before=true — перед равными (lower_bound), false — после (upper_bound).</summary>
        public static int BSearch(float[] a, float value, bool before = true)
        {
            int lo = 0, hi = a.Length;
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                if (before ? a[mid] < value : a[mid] <= value) lo = mid + 1; else hi = mid;
            }
            return lo;
        }
    }
}
