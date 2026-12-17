using System;

namespace Kvartal.World.District
{
    /// <summary>Цвет 8 бит на канал, как <c>Color.html</c> в Godot без прозрачности.</summary>
    public readonly struct Rgb8 : IEquatable<Rgb8>
    {
        public readonly byte R, G, B;

        public Rgb8(byte r, byte g, byte b) { R = r; G = g; B = b; }

        /// <summary>Разбор «#rrggbb», «rrggbb» и «#rgb» (регистр любой). Остальное: <see cref="FormatException"/>.</summary>
        public static Rgb8 Parse(string hex)
        {
            if (hex == null) throw new ArgumentNullException(nameof(hex));
            string s = hex.StartsWith("#", StringComparison.Ordinal) ? hex.Substring(1) : hex;
            if (s.Length == 3)
                return new Rgb8(Nibble(s[0], 17), Nibble(s[1], 17), Nibble(s[2], 17));
            if (s.Length != 6) throw new FormatException("Цвет «" + hex + "»: нужно #rrggbb");
            return new Rgb8(Pair(s, 0), Pair(s, 2), Pair(s, 4));
        }

        static byte Nibble(char c, int mul) => (byte)(Digit(c) * mul);
        static byte Pair(string s, int at) => (byte)(Digit(s[at]) * 16 + Digit(s[at + 1]));

        static int Digit(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            if (c >= 'A' && c <= 'F') return c - 'A' + 10;
            throw new FormatException("Не шестнадцатеричная цифра «" + c + "»");
        }

        /// <summary>«rrggbb» строчными без «#» и альфы: как <c>Color.to_html(false)</c>.</summary>
        public string ToHtml() => R.ToString("x2") + G.ToString("x2") + B.ToString("x2");

        public bool Equals(Rgb8 o) => R == o.R && G == o.G && B == o.B;
        public override bool Equals(object obj) => obj is Rgb8 o && Equals(o);
        public override int GetHashCode() => (R << 16) | (G << 8) | B;
        public override string ToString() => "#" + ToHtml();
    }

    /// <summary>
    /// Один дом района: строка <c>Blocks.BLOCKS</c> и пара цветов из <c>HouseColors.COLORS</c> с тем же индексом.
    /// Координаты Godot (метры, +Y вверх, вперёд −Z); отражение оси Z для Unity делает импортёр мира.
    /// </summary>
    public readonly struct HouseBlock
    {
        public readonly double X, Z, Width, Depth, Angle;
        public readonly int Floors;
        /// <summary>Цвет стены «#RRGGBB» или пусто: краски нет, цвет выбирает генератор.</summary>
        public readonly string Wall;
        /// <summary>Цвет крыши или пусто: крыша остаётся выбранной генератором.</summary>
        public readonly string Roof;

        public HouseBlock(double x, double z, double width, double depth, double angle, int floors, string wall, string roof)
        {
            X = x; Z = z; Width = width; Depth = depth; Angle = angle; Floors = floors; Wall = wall; Roof = roof;
        }

        /// <summary>Панельный дом (два этажа и больше): плоская крыша и балконы. Как <c>f &gt;= 2</c> в <c>house()</c>.</summary>
        public bool Panel => Floors >= 2;

        /// <summary>В <c>house_colors.gd</c> есть краска для этого дома.</summary>
        public bool HasPaint => Wall != null && Wall.Length > 0;
    }
}
