using System;
using System.Numerics;
using Kvartal.Contracts;

namespace Kvartal.Vehicles.Drive
{
    /// <summary>Godot math for GDScript parity. Vectors use float32 and scalars use double.</summary>
    public static class Mathf
    {
        /// <summary>Converts between System.Numerics.Vector3 and Kvartal.Contracts.Vec3 in Godot axes.</summary>
        public static Vec3 ToContract(Vector3 v) => new Vec3(v.X, v.Y, v.Z);
        public static Vector3 FromContract(Vec3 v) => new Vector3(v.X, v.Y, v.Z);

        public static double Lerp(double a, double b, double t) => a + (b - a) * t;
        public static double Clamp(double v, double lo, double hi) => v < lo ? lo : (v > hi ? hi : v);
        public static double InverseLerp(double from, double to, double v) => (v - from) / (to - from);

        public static double Smoothstep(double from, double to, double x)
        {
            if (Math.Abs(from - to) < 1e-9) return x < from ? 0.0 : 1.0;
            double s = Clamp((x - from) / (to - from), 0.0, 1.0);
            return s * s * (3.0 - 2.0 * s);
        }

        public static double MoveToward(double from, double to, double delta) =>
            Math.Abs(to - from) <= delta ? to : from + Math.Sign(to - from) * delta;

        /// <summary>Godot's signf returns 0 for 0.</summary>
        public static double Sign(double v) => v > 0 ? 1.0 : (v < 0 ? -1.0 : 0.0);

        public static double Wrap(double v, double min, double max)
        {
            double range = max - min;
            if (range == 0) return min;
            double r = v - min * 1.0;
            r -= range * Math.Floor(r / range);
            return r + min;
        }

        public static float Dot(Vector3 a, Vector3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        public static float LengthSquared(Vector3 v) => Dot(v, v);
        public static float Length(Vector3 v) => (float)Math.Sqrt(LengthSquared(v));
        public static float DistanceTo(Vector3 a, Vector3 b) => Length(a - b);

        public static Vector3 Normalized(Vector3 v)
        {
            float l = LengthSquared(v);
            if (l == 0f) return Vector3.Zero;
            float s = (float)Math.Sqrt(l);
            return new Vector3(v.X / s, v.Y / s, v.Z / s);
        }

        /// <summary>Vector3.slide removes the component along the normal.</summary>
        public static Vector3 Slide(Vector3 v, Vector3 n) => v - n * Dot(v, n);

        /// <summary>Rotates a vector around a unit axis by an angle in radians.</summary>
        public static Vector3 Rotated(Vector3 v, Vector3 axis, double angle) =>
            Vector3.Transform(v, Quaternion.CreateFromAxisAngle(axis, (float)angle));

        public static Vector2 LimitLength(Vector2 v, double limit)
        {
            double l = Math.Sqrt((double)v.X * v.X + (double)v.Y * v.Y);
            if (l > 0 && limit < l) return new Vector2((float)(v.X / l * limit), (float)(v.Y / l * limit));
            return v;
        }
    }
}
