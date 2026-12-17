using System;

namespace Kvartal.Story
{
    /// <summary>Вектор без зависимости от движка. В Unity конвертируется в Vector3 в адаптере.</summary>
    public readonly struct Vec3 : IEquatable<Vec3>
    {
        public readonly float X, Y, Z;

        public Vec3(float x, float y, float z) { X = x; Y = y; Z = z; }

        public static readonly Vec3 Zero = new Vec3(0, 0, 0);

        public static Vec3 Lerp(Vec3 a, Vec3 b, float t) =>
            new Vec3(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t);

        public static Vec3 operator +(Vec3 a, Vec3 b) => new Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static Vec3 operator -(Vec3 a, Vec3 b) => new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static Vec3 operator -(Vec3 a) => new Vec3(-a.X, -a.Y, -a.Z);
        public static Vec3 operator *(Vec3 a, float k) => new Vec3(a.X * k, a.Y * k, a.Z * k);
        public static Vec3 operator *(float k, Vec3 a) => new Vec3(a.X * k, a.Y * k, a.Z * k);

        public static readonly Vec3 Up = new Vec3(0, 1, 0);
        public static readonly Vec3 Forward = new Vec3(0, 0, -1);   // как Vector3.FORWARD в Godot

        public float Length() => (float)Math.Sqrt(X * X + Y * Y + Z * Z);
        public float Dot(Vec3 o) => X * o.X + Y * o.Y + Z * o.Z;
        public Vec3 Cross(Vec3 o) => new Vec3(Y * o.Z - Z * o.Y, Z * o.X - X * o.Z, X * o.Y - Y * o.X);
        public float DistanceTo(Vec3 o) => (this - o).Length();
        public Vec3 WithY(float y) => new Vec3(X, y, Z);

        /// <summary>Как normalized() в Godot: нулевой вектор остаётся нулевым.</summary>
        public Vec3 Normalized()
        {
            float l = Length();
            return l > 0f ? new Vec3(X / l, Y / l, Z / l) : Zero;
        }

        public bool Equals(Vec3 o) => X == o.X && Y == o.Y && Z == o.Z;
        public override bool Equals(object obj) => obj is Vec3 v && Equals(v);
        public override int GetHashCode() => (X, Y, Z).GetHashCode();
        public static bool operator ==(Vec3 a, Vec3 b) => a.Equals(b);
        public static bool operator !=(Vec3 a, Vec3 b) => !a.Equals(b);
        public override string ToString() => "(" + X + ", " + Y + ", " + Z + ")";
    }

    /// <summary>Те же smoothstep и inverse_lerp, что в Godot, чтобы кривые камеры совпадали.</summary>
    public static class Mathx
    {
        public static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);

        /// <summary>smoothstep(0, 1, t): с ограничением t в 0..1.</summary>
        public static float Smoothstep01(float t)
        {
            t = Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        public static float InverseLerp(float from, float to, float value) =>
            from == to ? 0f : (value - from) / (to - from);

        /// <summary>Как roundi в Godot: половинки от нуля.</summary>
        public static int RoundI(float v) => (int)Math.Round(v, MidpointRounding.AwayFromZero);
    }
}
