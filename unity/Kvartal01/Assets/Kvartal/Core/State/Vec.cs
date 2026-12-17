using System;

namespace Kvartal.Core.State
{
    /// <summary>Векторы и преобразование без движка (как Vector2/Vector3/Vector2i/Transform3D в Godot).</summary>
    public readonly struct Vec2 : IEquatable<Vec2>
    {
        public readonly float X, Y;
        public Vec2(float x, float y) { X = x; Y = y; }
        public static readonly Vec2 Zero = new Vec2(0, 0);
        public static readonly Vec2 Up = new Vec2(0, -1);
        public bool IsFinite => float.IsFinite(X) && float.IsFinite(Y);
        public float Length => (float)Math.Sqrt(X * X + Y * Y);
        public float Angle => (float)Math.Atan2(Y, X);

        /// <summary>Как normalized() в Godot: нулевой вектор остаётся нулевым.</summary>
        public Vec2 Normalized()
        {
            float l = Length;
            return l == 0f ? Zero : new Vec2(X / l, Y / l);
        }

        public Vec2 Rotated(float radians)
        {
            double c = Math.Cos(radians), s = Math.Sin(radians);
            return new Vec2((float)(X * c - Y * s), (float)(X * s + Y * c));
        }

        public static Vec2 operator +(Vec2 a, Vec2 b) => new Vec2(a.X + b.X, a.Y + b.Y);
        public static Vec2 operator -(Vec2 a, Vec2 b) => new Vec2(a.X - b.X, a.Y - b.Y);
        public static Vec2 operator *(Vec2 a, float k) => new Vec2(a.X * k, a.Y * k);
        public bool Equals(Vec2 o) => X == o.X && Y == o.Y;
        public override bool Equals(object obj) => obj is Vec2 v && Equals(v);
        public override int GetHashCode() => (X, Y).GetHashCode();
        public static bool operator ==(Vec2 a, Vec2 b) => a.Equals(b);
        public static bool operator !=(Vec2 a, Vec2 b) => !a.Equals(b);
        public override string ToString() => "(" + X + ", " + Y + ")";
    }

    public readonly struct Vec3 : IEquatable<Vec3>
    {
        public readonly float X, Y, Z;
        public Vec3(float x, float y, float z) { X = x; Y = y; Z = z; }
        public static readonly Vec3 Zero = new Vec3(0, 0, 0);
        public bool IsFinite => float.IsFinite(X) && float.IsFinite(Y) && float.IsFinite(Z);
        public static Vec3 operator -(Vec3 a, Vec3 b) => new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public float Length => (float)Math.Sqrt((double)X * X + (double)Y * Y + (double)Z * Z);
        public float DistanceTo(Vec3 o) => (this - o).Length;
        public bool Equals(Vec3 o) => X == o.X && Y == o.Y && Z == o.Z;
        public override bool Equals(object obj) => obj is Vec3 v && Equals(v);
        public override int GetHashCode() => (X, Y, Z).GetHashCode();
        public static bool operator ==(Vec3 a, Vec3 b) => a.Equals(b);
        public static bool operator !=(Vec3 a, Vec3 b) => !a.Equals(b);
        public override string ToString() => "(" + X + ", " + Y + ", " + Z + ")";
    }

    public readonly struct Vec2i : IEquatable<Vec2i>
    {
        public readonly int X, Y;
        public Vec2i(int x, int y) { X = x; Y = y; }
        public bool Equals(Vec2i o) => X == o.X && Y == o.Y;
        public override bool Equals(object obj) => obj is Vec2i v && Equals(v);
        public override int GetHashCode() => (X, Y).GetHashCode();
        public override string ToString() => "(" + X + ", " + Y + ")";
    }

    /// <summary>Transform3D: девять чисел базиса (по строкам) и начало координат.</summary>
    public readonly struct Xform : IEquatable<Xform>
    {
        public readonly float M00, M01, M02, M10, M11, M12, M20, M21, M22;
        public readonly Vec3 Origin;

        public Xform(float m00, float m01, float m02, float m10, float m11, float m12, float m20, float m21, float m22, Vec3 origin)
        {
            M00 = m00; M01 = m01; M02 = m02; M10 = m10; M11 = m11; M12 = m12; M20 = m20; M21 = m21; M22 = m22;
            Origin = origin;
        }

        public static readonly Xform Identity = new Xform(1, 0, 0, 0, 1, 0, 0, 0, 1, Vec3.Zero);
        public static Xform At(Vec3 origin) => new Xform(1, 0, 0, 0, 1, 0, 0, 0, 1, origin);

        public bool IsFinite =>
            float.IsFinite(M00) && float.IsFinite(M01) && float.IsFinite(M02) &&
            float.IsFinite(M10) && float.IsFinite(M11) && float.IsFinite(M12) &&
            float.IsFinite(M20) && float.IsFinite(M21) && float.IsFinite(M22) && Origin.IsFinite;

        public float[] Basis() => new[] { M00, M01, M02, M10, M11, M12, M20, M21, M22 };

        public bool Equals(Xform o) =>
            M00 == o.M00 && M01 == o.M01 && M02 == o.M02 && M10 == o.M10 && M11 == o.M11 && M12 == o.M12 &&
            M20 == o.M20 && M21 == o.M21 && M22 == o.M22 && Origin == o.Origin;
        public override bool Equals(object obj) => obj is Xform x && Equals(x);
        public override int GetHashCode() => (M00, M11, M22, Origin).GetHashCode();
    }
}
