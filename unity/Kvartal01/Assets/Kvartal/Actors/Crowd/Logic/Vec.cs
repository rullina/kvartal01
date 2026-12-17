using System;

namespace Kvartal.Crowd
{
    /// <summary>Vector3 Godot: компоненты float32, чтобы числа совпадали с эталоном.</summary>
    public readonly struct V3
    {
        public readonly float X, Y, Z;
        public V3(float x, float y, float z) { X = x; Y = y; Z = z; }
        /// <summary>Как Vector3(a, b, c) в GDScript: double сужается до float32.</summary>
        public V3(double x, double y, double z) { X = (float)x; Y = (float)y; Z = (float)z; }
        public static readonly V3 Zero = new V3(0f, 0f, 0f);
        public float LengthSquared() { return X * X + Y * Y + Z * Z; }
        public float Length() { return MathF.Sqrt(LengthSquared()); }
        public float Dot(V3 b) { return X * b.X + Y * b.Y + Z * b.Z; }
        public V3 Cross(V3 b) { return new V3(Y * b.Z - Z * b.Y, Z * b.X - X * b.Z, X * b.Y - Y * b.X); }
        public static V3 operator +(V3 a, V3 b) { return new V3(a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
        public static V3 operator -(V3 a, V3 b) { return new V3(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }
        public static V3 operator *(V3 a, float k) { return new V3(a.X * k, a.Y * k, a.Z * k); }

        public V3 Normalized()
        {
            float l = LengthSquared();
            if (l == 0f)
                return this;
            float s = MathF.Sqrt(l);
            return new V3(X / s, Y / s, Z / s);
        }
    }

    /// <summary>Vector2 Godot (float32).</summary>
    public readonly struct V2
    {
        public readonly float X, Y;
        public V2(float x, float y) { X = x; Y = y; }
        public float Length() { return MathF.Sqrt(X * X + Y * Y); }

        public V2 Lerp(V2 to, float weight)
        {
            return new V2(X + (to.X - X) * weight, Y + (to.Y - Y) * weight);
        }
    }

    /// <summary>Прямоугольник Rect2 в плоскости XZ школы: X, Z — угол, W, D — размеры (float32).</summary>
    public readonly struct RectXZ
    {
        public readonly float X, Z, W, D;
        public RectXZ(float x, float z, float w, float d) { X = x; Z = z; W = w; D = d; }
        public float CenterX { get { return X + W * 0.5f; } }
        public float CenterZ { get { return Z + D * 0.5f; } }
        public float EndX { get { return X + W; } }
        public float EndZ { get { return Z + D; } }
    }

    /// <summary>Quaternion Godot (float32).</summary>
    public readonly struct Quat
    {
        public readonly float X, Y, Z, W;
        public Quat(float x, float y, float z, float w) { X = x; Y = y; Z = z; W = w; }

        public static Quat AxisAngle(V3 axis, double angle)
        {
            float d = MathF.Sqrt(axis.LengthSquared());
            if (d == 0f)
                return new Quat(0f, 0f, 0f, 0f);
            float a = (float)angle;
            float sin = MathF.Sin(a * 0.5f), cos = MathF.Cos(a * 0.5f);
            float s = sin / d;
            return new Quat(axis.X * s, axis.Y * s, axis.Z * s, cos);
        }

        public static readonly Quat Identity = new Quat(0f, 0f, 0f, 1f);

        /// <summary>Обратный поворот единичного кватерниона.</summary>
        public Quat Inverse() { return new Quat(-X, -Y, -Z, W); }

        /// <summary>Поворот вектора: q * v (как Basis * Vector3 в Godot).</summary>
        public V3 Rotate(V3 v)
        {
            var qv = new V3(X, Y, Z);
            V3 t = qv.Cross(v) * 2f;
            return v + t * W + qv.Cross(t);
        }

        /// <summary>Кратчайший поворот от направления a к направлению b (оба единичные): Quaternion(v0, v1) в Godot.</summary>
        public static Quat FromTo(V3 a, V3 b)
        {
            V3 c = a.Cross(b);
            float d = a.Dot(b);
            if (d < -1f + 1e-5f)
                return new Quat(0f, 1f, 0f, 0f);
            float s = MathF.Sqrt((1f + d) * 2f);
            float rs = 1f / s;
            return new Quat(c.X * rs, c.Y * rs, c.Z * rs, s * 0.5f);
        }

        public static Quat operator *(Quat a, Quat b)
        {
            float xx = a.W * b.X + a.X * b.W + a.Y * b.Z - a.Z * b.Y;
            float yy = a.W * b.Y + a.Y * b.W + a.Z * b.X - a.X * b.Z;
            float zz = a.W * b.Z + a.Z * b.W + a.X * b.Y - a.Y * b.X;
            float ww = a.W * b.W - a.X * b.X - a.Y * b.Y - a.Z * b.Z;
            return new Quat(xx, yy, zz, ww);
        }
    }

    /// <summary>Функции Godot, которые встречаются в скриптах массовки (GDScript считает в double).</summary>
    public static class GdMath
    {
        public static double Smoothstep(double from, double to, double x)
        {
            if (IsEqualApprox(from, to))
                return from;
            double s = (x - from) / (to - from);
            s = s < 0.0 ? 0.0 : (s > 1.0 ? 1.0 : s);
            return s * s * (3.0 - 2.0 * s);
        }

        public static bool IsEqualApprox(double a, double b)
        {
            if (a == b)
                return true;
            double tolerance = 1e-5 * Math.Abs(a);
            if (tolerance < 1e-5)
                tolerance = 1e-5;
            return Math.Abs(a - b) < tolerance;
        }

        public static double Lerpf(double from, double to, double weight) { return from + (to - from) * weight; }
        public static double Clampf(double v, double lo, double hi) { return v < lo ? lo : (v > hi ? hi : v); }
        public static double Signf(double v) { return v > 0.0 ? 1.0 : (v < 0.0 ? -1.0 : 0.0); }

        public static double Wrapf(double value, double min, double max)
        {
            double range = max - min;
            if (Math.Abs(range) < 1e-5)
                return min;
            double result = value - range * Math.Floor((value - min) / range);
            if (IsEqualApprox(result, max))
                return min;
            return result;
        }

        /// <summary>hash(String) в GDScript: djb2 по символам, 32 бита.</summary>
        public static long Hash(string s)
        {
            uint h = 5381;
            foreach (char c in s)
                h = unchecked(h * 33u + c);
            return h;
        }
    }
}
