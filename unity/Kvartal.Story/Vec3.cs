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
