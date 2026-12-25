using System;
using System.Globalization;

namespace Kvartal.World.Light
{
    /// <summary>Float RGBA like Godot's Color (0..1 without linear conversion).</summary>
    public readonly struct Rgba
    {
        public readonly float R, G, B, A;
        public Rgba(float r, float g, float b, float a = 1f) { R = r; G = g; B = b; A = a; }

        /// <summary>Color.html("rrggbb") takes six hexadecimal digits.</summary>
        public static Rgba Html(string hex)
        {
            if (hex.Length != 6) throw new ArgumentException("expected rrggbb: " + hex);
            float P(int i) => int.Parse(hex.Substring(i, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255f;
            return new Rgba(P(0), P(2), P(4), 1f);
        }

        /// <summary>Color.lerp interpolates each component in float.</summary>
        public static Rgba Lerp(Rgba a, Rgba b, double t)
        {
            float f = (float)t;
            return new Rgba(a.R + (b.R - a.R) * f, a.G + (b.G - a.G) * f, a.B + (b.B - a.B) * f, a.A + (b.A - a.A) * f);
        }

        /// <summary>Color.lightened(amount) computes rgb + (1 - rgb) * amount and preserves alpha.</summary>
        public Rgba Lightened(double amount)
        {
            float f = (float)amount;
            return new Rgba(R + (1f - R) * f, G + (1f - G) * f, B + (1f - B) * f, A);
        }

        public override string ToString() => "(" + R + ", " + G + ", " + B + ", " + A + ")";
    }

    public static class Mathd
    {
        public static double Clamp(double v, double lo, double hi) => v < lo ? lo : (v > hi ? hi : v);

        /// <summary>lerpf in double as in GDScript.</summary>
        public static double Lerp(double a, double b, double t) => a + (b - a) * t;

        /// <summary>Smoothstep from 0 to 1 between a and b, matching Godot's _smooth/smooth.</summary>
        public static double Smooth(double a, double b, double x)
        {
            double t = Clamp((x - a) / Math.Max(b - a, 0.0001), 0.0, 1.0);
            return t * t * (3.0 - 2.0 * t);
        }
    }
}
