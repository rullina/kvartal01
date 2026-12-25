using System;

namespace Kvartal.SoundDsp
{
    /// <summary>
    /// Godot 4.6 math as evaluated in GDScript, including smoothstep, lerp, move_toward and db_to_linear.
    /// Godot vectors check that the port reproduces the same numbers, beyond approximate agreement.
    /// </summary>
    public static class GdMath
    {
        public static double Clamp(double x, double lo, double hi) { return x < lo ? lo : (x > hi ? hi : x); }

        public static double Lerp(double a, double b, double t) { return a + (b - a) * t; }

        /// <summary>smoothstep(from, to, x) returns from when the bounds coincide, as in Math::smoothstep.</summary>
        public static double Smoothstep(double from, double to, double x)
        {
            if (IsEqualApprox(from, to))
                return from;
            double s = Clamp((x - from) / (to - from), 0.0, 1.0);
            return s * s * (3.0 - 2.0 * s);
        }

        public static double MoveToward(double from, double to, double delta)
        {
            if (Math.Abs(to - from) <= delta)
                return to;
            return from + Math.Sign(to - from) * delta;
        }

        public static double DbToLinear(double db) { return Math.Exp(db * 0.11512925464970228420089957273422); }

        public static double LinearToDb(double x) { return Math.Log(x) * 8.6858896380650365530225783783321; }

        /// <summary>Godot's is_equal_approx uses a tolerance of 1e-5 times the magnitude, with a minimum of 1e-5.</summary>
        public static bool IsEqualApprox(double a, double b)
        {
            if (a == b)
                return true;
            double tolerance = 1e-5 * Math.Abs(a);
            if (tolerance < 1e-5)
                tolerance = 1e-5;
            return Math.Abs(a - b) < tolerance;
        }

        /// <summary>Godot stores node properties such as volume_db and pitch_scale as float32.</summary>
        public static float F32(double x) { return (float)x; }
    }
}
