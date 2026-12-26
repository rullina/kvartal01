using System;

namespace Kvartal.World.District
{
    /// <summary>Color with 8 bits per channel, like Godot's <c>Color.html</c> without alpha.</summary>
    public readonly struct Rgb8 : IEquatable<Rgb8>
    {
        public readonly byte R, G, B;

        public Rgb8(byte r, byte g, byte b) { R = r; G = g; B = b; }

        /// <summary>Parses three or six hexadecimal digits in either case, with an optional leading #.</summary>
        /// <exception cref="ArgumentNullException">The input is null.</exception>
        /// <exception cref="FormatException">The length or a hexadecimal digit is invalid.</exception>
        public static Rgb8 Parse(string hex)
        {
            if (hex == null) throw new ArgumentNullException(nameof(hex));
            string s = hex.StartsWith("#", StringComparison.Ordinal) ? hex.Substring(1) : hex;
            if (s.Length == 3)
                return new Rgb8(Nibble(s[0], 17), Nibble(s[1], 17), Nibble(s[2], 17));
            if (s.Length != 6) throw new FormatException("Invalid color «" + hex + "». Expected 3 or 6 hex digits with an optional leading #.");
            return new Rgb8(Pair(s, 0), Pair(s, 2), Pair(s, 4));
        }

        static byte Nibble(char c, int mul) => (byte)(Digit(c) * mul);
        static byte Pair(string s, int at) => (byte)(Digit(s[at]) * 16 + Digit(s[at + 1]));

        static int Digit(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            if (c >= 'A' && c <= 'F') return c - 'A' + 10;
            throw new FormatException("Invalid hexadecimal digit «" + c + "»");
        }

        /// <summary>Lowercase "rrggbb" without "#" or alpha, like <c>Color.to_html(false)</c>.</summary>
        public string ToHtml() => R.ToString("x2") + G.ToString("x2") + B.ToString("x2");

        public bool Equals(Rgb8 o) => R == o.R && G == o.G && B == o.B;
        public override bool Equals(object obj) => obj is Rgb8 o && Equals(o);
        public override int GetHashCode() => (R << 16) | (G << 8) | B;
        public override string ToString() => "#" + ToHtml();
    }

    /// <summary>
    /// One district house combines a <c>Blocks.BLOCKS</c> row and the color pair at the same index in <c>HouseColors.COLORS</c>.
    /// Godot coordinates (meters, +Y up, −Z forward). The world importer mirrors Z for Unity.
    /// </summary>
    public readonly struct HouseBlock
    {
        public readonly double X, Z, Width, Depth, Angle;
        public readonly int Floors;
        /// <summary>Wall color "#RRGGBB". Empty means the generator picks the color.</summary>
        public readonly string Wall;
        /// <summary>Roof color. Empty keeps the generated color.</summary>
        public readonly string Roof;

        public HouseBlock(double x, double z, double width, double depth, double angle, int floors, string wall, string roof)
        {
            X = x; Z = z; Width = width; Depth = depth; Angle = angle; Floors = floors; Wall = wall; Roof = roof;
        }

        /// <summary>Panel apartment block with flat roof and balconies at two or more floors, as in <c>f &gt;= 2</c> in <c>house()</c>.</summary>
        public bool Panel => Floors >= 2;

        /// <summary><c>house_colors.gd</c> supplies paint for this house.</summary>
        public bool HasPaint => Wall != null && Wall.Length > 0;
    }
}
