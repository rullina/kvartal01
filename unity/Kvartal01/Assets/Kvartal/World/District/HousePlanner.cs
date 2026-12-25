using System;
using System.Collections.Generic;

namespace Kvartal.World.District
{
    /// <summary>Wall material selected by <c>house()</c>.</summary>
    public enum WallKind { Facade, Brick, Panel }

    /// <summary>Colors and material chosen by <c>house()</c> for one house. The Unity adapter builds geometry.</summary>
    public sealed class HouseStyle
    {
        public int Index;
        public Rgb8 Wall;
        /// <summary>Roof color. Even a panel block without a pitched roof consumes a draw for this color.</summary>
        public Rgb8 Roof;
        /// <summary><c>rnd() · 100</c> feeds the facade shader and selects brick below 30.</summary>
        public double Seed;
        public WallKind Material;
        /// <summary>Generator state immediately after seed selection, checked against Godot per house.</summary>
        public uint StateAfterSeed;
        /// <summary>Balcony railing colors in build order, side −1 then +1, alternate columns, floors from bottom to top.</summary>
        public Rgb8[] BalconyRails = Array.Empty<Rgb8>();
    }

    /// <summary>
    /// Ports color selection and random draws from <c>district.gd house()</c> and <c>_houses()</c>.
    /// Per house, <c>rnd()</c> picks wall color, roof color, an extra panel palette wall color for panel blocks,
    /// then the seed and, for panel blocks, one draw per balcony railing.
    /// </summary>
    public static class HousePlanner
    {
        // Keep house() palette order because selection uses floor(rnd · size).
        static readonly Rgb8[] WallPalette = Parse("d8b78d", "bbae99", "a88464", "d9c8a8", "91adba", "93b6ad", "cab39e", "b7845e", "d6d4be");
        static readonly Rgb8[] RoofPalette = Parse("8b9191", "8b9293", "705d52", "903f36", "53779b", "69757c");
        static readonly Rgb8[] PanelPalette = Parse("c9c6bb", "b9bdb9", "d3cbb8", "aeb7bb");
        static readonly Rgb8[] RailPalette = Parse("a7a59d", "8e9a92", "b5a58d");

        /// <summary>Balcony column width and inset across the house width in <c>house()</c>.</summary>
        const double BalconyStep = 2.7;
        const double BalconyMargin = 1.2;

        static Rgb8[] Parse(params string[] hex)
        {
            var r = new Rgb8[hex.Length];
            for (int i = 0; i < hex.Length; i++) r[i] = Rgb8.Parse(hex[i]);
            return r;
        }

        /// <summary>Balcony columns on a panel block's long side = <c>maxi(1, floori((w − 1.2) / 2.7))</c>.</summary>
        public static int BalconyColumns(double width) => Math.Max(1, (int)Math.Floor((width - BalconyMargin) / BalconyStep));

        /// <summary>Regular houses use 3 <c>rnd()</c> draws. Panel blocks use 4 plus one per balcony.</summary>
        public static int ExpectedDraws(HouseBlock b)
        {
            if (!b.Panel) return 3;
            int cols = BalconyColumns(b.Width);
            int evenCols = (cols + 1) / 2;
            return 4 + 2 * evenCols * (b.Floors - 1);
        }

        /// <summary>Plans one house. <paramref name="paint"/> applies house paint (Godot <c>paint.size() == 2</c>).</summary>
        public static HouseStyle Plan(DistrictRng rng, HouseBlock b, int index, bool paint)
        {
            var st = new HouseStyle { Index = index };
            Rgb8 wall = WallPalette[rng.PickIndex(WallPalette.Length)];
            Rgb8 roof = RoofPalette[rng.PickIndex(RoofPalette.Length)];
            if (b.Panel) wall = PanelPalette[rng.PickIndex(PanelPalette.Length)];
            // Apply house_colors.gd overrides after palette selection so paint never changes the rnd() sequence.
            if (paint)
            {
                wall = Rgb8.Parse(b.Wall);
                if (!b.Panel && !string.IsNullOrEmpty(b.Roof)) roof = Rgb8.Parse(b.Roof);
            }
            st.Wall = wall;
            st.Roof = roof;
            st.Seed = rng.Next() * 100.0;
            st.StateAfterSeed = rng.State;
            st.Material = b.Panel ? WallKind.Panel : (st.Seed < 30.0 ? WallKind.Brick : WallKind.Facade);
            if (b.Panel)
            {
                var rails = new List<Rgb8>();
                int cols = BalconyColumns(b.Width);
                for (int side = 0; side < 2; side++)
                    for (int c = 0; c < cols; c++)
                    {
                        if (c % 2 != 0) continue;
                        for (int fl = 1; fl < b.Floors; fl++) rails.Add(RailPalette[rng.PickIndex(RailPalette.Length)]);
                    }
                st.BalconyRails = rails.ToArray();
            }
            return st;
        }

        /// <summary>
        /// Plan all houses in order as in <c>_houses()</c>. Apply paint only when the color and house counts match exactly
        /// (<paramref name="colorsMatch"/>). Otherwise skip all overrides as in Godot's <c>use_colors</c>.
        /// </summary>
        public static HouseStyle[] PlanAll(DistrictRng rng, IReadOnlyList<HouseBlock> blocks, bool colorsMatch = true)
        {
            var res = new HouseStyle[blocks.Count];
            for (int i = 0; i < blocks.Count; i++)
                res[i] = Plan(rng, blocks[i], i, colorsMatch && blocks[i].HasPaint);
            return res;
        }
    }
}
