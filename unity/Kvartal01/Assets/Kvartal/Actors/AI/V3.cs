using System;

namespace Kvartal.Actors.AI
{
    /// <summary>Вектор без зависимости от движка (float, как Vector3 в Godot). В Unity конвертируется в адаптере.</summary>
    public readonly struct V3 : IEquatable<V3>
    {
        public readonly float X, Y, Z;

        public V3(float x, float y, float z) { X = x; Y = y; Z = z; }

        public static readonly V3 Zero = new V3(0f, 0f, 0f);
        /// <summary>Godot Vector3.BACK (0, 0, 1).</summary>
        public static readonly V3 Back = new V3(0f, 0f, 1f);
        /// <summary>Godot Vector3.FORWARD (0, 0, -1).</summary>
        public static readonly V3 Forward = new V3(0f, 0f, -1f);

        public static V3 operator +(V3 a, V3 b) => new V3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static V3 operator -(V3 a, V3 b) => new V3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static V3 operator *(V3 a, float k) => new V3(a.X * k, a.Y * k, a.Z * k);

        public float Length => (float)Math.Sqrt(X * X + Y * Y + Z * Z);

        public float DistanceTo(V3 o) => (this - o).Length;

        /// <summary>Как Vector3.normalized(): нулевой вектор остаётся нулевым.</summary>
        public V3 Normalized()
        {
            float l2 = X * X + Y * Y + Z * Z;
            if (l2 == 0f) return this;
            float l = (float)Math.Sqrt(l2);
            return new V3(X / l, Y / l, Z / l);
        }

        /// <summary>Векторное произведение с Vector3.UP: (-z, 0, x).</summary>
        public V3 CrossUp() => new V3(-Z, 0f, X);

        public V3 WithY(float y) => new V3(X, y, Z);

        /// <summary>Длина проекции на плоскость XZ (Vector2(x, z).length() в Godot).</summary>
        public static float Flat(float dx, float dz) => (float)Math.Sqrt(dx * dx + dz * dz);

        public bool Equals(V3 o) => X == o.X && Y == o.Y && Z == o.Z;
        public override bool Equals(object obj) => obj is V3 v && Equals(v);
        public override int GetHashCode() => (X, Y, Z).GetHashCode();
        public override string ToString() => "(" + X + ", " + Y + ", " + Z + ")";
    }
}
