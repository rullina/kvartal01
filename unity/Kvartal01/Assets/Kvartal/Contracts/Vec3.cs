using System;

namespace Kvartal.Contracts
{
    /// <summary>
    /// Общий вектор из трёх float, как Vector3 в Godot (float32), в осях Godot (правая система, вперёд −Z).
    /// Нужен, чтобы логика портов не зависела от UnityEngine и проверялась обычным dotnet.
    /// В Unity-адаптере переводится в UnityEngine.Vector3 сменой знака Z (см. UnityAxes в Kvartal.Contracts).
    /// </summary>
    public readonly struct Vec3 : IEquatable<Vec3>
    {
        public readonly float X, Y, Z;

        public Vec3(float x, float y, float z) { X = x; Y = y; Z = z; }

        public static readonly Vec3 Zero = new Vec3(0f, 0f, 0f);
        public static readonly Vec3 One = new Vec3(1f, 1f, 1f);
        public static readonly Vec3 Up = new Vec3(0f, 1f, 0f);
        public static readonly Vec3 Right = new Vec3(1f, 0f, 0f);
        public static readonly Vec3 Forward = new Vec3(0f, 0f, -1f); // в Godot вперёд -Z; перевод осей делает адаптер
        /// <summary>Godot Vector3.BACK (0, 0, 1).</summary>
        public static readonly Vec3 Back = new Vec3(0f, 0f, 1f);
        public static readonly Vec3 PositiveInfinity = new Vec3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);

        /// <summary>Линейная интерполяция (Vector3.lerp в Godot).</summary>
        public static Vec3 Lerp(Vec3 a, Vec3 b, float t) =>
            new Vec3(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t);

        public static Vec3 operator +(Vec3 a, Vec3 b) => new Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static Vec3 operator -(Vec3 a, Vec3 b) => new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static Vec3 operator -(Vec3 a) => new Vec3(-a.X, -a.Y, -a.Z);
        public static Vec3 operator *(Vec3 a, float k) => new Vec3(a.X * k, a.Y * k, a.Z * k);
        public static Vec3 operator *(float k, Vec3 a) => a * k;
        public static Vec3 operator /(Vec3 a, float k) => new Vec3(a.X / k, a.Y / k, a.Z / k);
        public static bool operator ==(Vec3 a, Vec3 b) => a.Equals(b);
        public static bool operator !=(Vec3 a, Vec3 b) => !a.Equals(b);

        public float Dot(Vec3 o) => X * o.X + Y * o.Y + Z * o.Z;

        public Vec3 Cross(Vec3 o) => new Vec3(Y * o.Z - Z * o.Y, Z * o.X - X * o.Z, X * o.Y - Y * o.X);

        public float LengthSquared => X * X + Y * Y + Z * Z;

        public float Length => (float)Math.Sqrt(LengthSquared);

        public float DistanceTo(Vec3 o) => (o - this).Length;

        /// <summary>Как normalized() в Godot: нулевой вектор остаётся нулевым.</summary>
        public Vec3 Normalized()
        {
            float l2 = LengthSquared;
            if (l2 == 0f) return Zero;
            float l = (float)Math.Sqrt(l2);
            return new Vec3(X / l, Y / l, Z / l);
        }

        public bool IsFinite => float.IsFinite(X) && float.IsFinite(Y) && float.IsFinite(Z);

        /// <summary>Поворот вокруг оси Y на angle радиан (как rotated(Vector3.UP, angle) в Godot).</summary>
        public Vec3 RotatedAroundY(double angle)
        {
            float s = (float)Math.Sin(angle), c = (float)Math.Cos(angle);
            return new Vec3(c * X + s * Z, Y, -s * X + c * Z);
        }

        public Vec3 WithY(float y) => new Vec3(X, y, Z);

        /// <summary>Векторное произведение с Vector3.UP: (-z, 0, x).</summary>
        public Vec3 CrossUp() => new Vec3(-Z, 0f, X);

        /// <summary>Длина проекции на плоскость XZ (Vector2(x, z).length() в Godot).</summary>
        public static float Flat(float dx, float dz) => (float)Math.Sqrt(dx * dx + dz * dz);

        public bool Equals(Vec3 o) => X == o.X && Y == o.Y && Z == o.Z;
        public override bool Equals(object obj) => obj is Vec3 v && Equals(v);
        public override int GetHashCode() => HashCode.Combine(X, Y, Z);
        public override string ToString() => $"({X}, {Y}, {Z})";
    }
}
