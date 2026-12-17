using System;
using System.Collections.Generic;

namespace Kvartal.World.District
{
    /// <summary>Какой материал стены выбирает <c>house()</c>.</summary>
    public enum WallKind { Facade, Brick, Panel }

    /// <summary>Итог выбора <c>house()</c> для одного дома (цвета и материал). Геометрию строит адаптер Unity.</summary>
    public sealed class HouseStyle
    {
        public int Index;
        public Rgb8 Wall;
        /// <summary>Цвет крыши. У панельного дома крыши-«шалаша» нет, но цвет всё равно выбирается (и тратит число).</summary>
        public Rgb8 Roof;
        /// <summary><c>rnd() · 100</c>: в шейдер фасада и выбор кирпича (меньше 30).</summary>
        public double Seed;
        public WallKind Material;
        /// <summary>Состояние генератора сразу после выбора seed (сверяется с Godot по каждому дому).</summary>
        public uint StateAfterSeed;
        /// <summary>Цвета перил балконов в порядке построения: сторона −1, потом +1; по колонкам через одну; по этажам снизу вверх.</summary>
        public Rgb8[] BalconyRails = Array.Empty<Rgb8>();
    }

    /// <summary>
    /// Порт выбора цветов и расхода случайных чисел из <c>district.gd house()</c> и <c>_houses()</c>.
    /// Порядок вызовов <c>rnd()</c> на дом: цвет стены, цвет крыши, у панельного ещё цвет стены из панельной палитры,
    /// seed, затем у панельного по одному вызову на перила каждого балкона.
    /// </summary>
    public static class HousePlanner
    {
        // Палитры из house(); порядок важен: выбирается индекс floor(rnd · размер).
        static readonly Rgb8[] WallPalette = Parse("d8b78d", "bbae99", "a88464", "d9c8a8", "91adba", "93b6ad", "cab39e", "b7845e", "d6d4be");
        static readonly Rgb8[] RoofPalette = Parse("8b9191", "8b9293", "705d52", "903f36", "53779b", "69757c");
        static readonly Rgb8[] PanelPalette = Parse("c9c6bb", "b9bdb9", "d3cbb8", "aeb7bb");
        static readonly Rgb8[] RailPalette = Parse("a7a59d", "8e9a92", "b5a58d");

        /// <summary>Ширина колонки балконов и отступ по ширине дома в <c>house()</c>.</summary>
        const double BalconyStep = 2.7;
        const double BalconyMargin = 1.2;

        static Rgb8[] Parse(params string[] hex)
        {
            var r = new Rgb8[hex.Length];
            for (int i = 0; i < hex.Length; i++) r[i] = Rgb8.Parse(hex[i]);
            return r;
        }

        /// <summary>Сколько колонок балконов на длинной стороне панельного дома: <c>maxi(1, floori((w − 1,2) / 2,7))</c>.</summary>
        public static int BalconyColumns(double width) => Math.Max(1, (int)Math.Floor((width - BalconyMargin) / BalconyStep));

        /// <summary>Сколько вызовов <c>rnd()</c> тратит дом: 3 у обычного; у панельного 4 и по одному на каждый балкон.</summary>
        public static int ExpectedDraws(HouseBlock b)
        {
            if (!b.Panel) return 3;
            int cols = BalconyColumns(b.Width);
            int evenCols = (cols + 1) / 2;
            return 4 + 2 * evenCols * (b.Floors - 1);
        }

        /// <summary>Выбор для одного дома. <paramref name="paint"/>: применить краску дома (<c>paint.size() == 2</c> в Godot).</summary>
        public static HouseStyle Plan(DistrictRng rng, HouseBlock b, int index, bool paint)
        {
            var st = new HouseStyle { Index = index };
            Rgb8 wall = WallPalette[rng.PickIndex(WallPalette.Length)];
            Rgb8 roof = RoofPalette[rng.PickIndex(RoofPalette.Length)];
            if (b.Panel) wall = PanelPalette[rng.PickIndex(PanelPalette.Length)];
            // Цвета из house_colors.gd применяются после выбора палитр: так ряд rnd() не зависит от краски.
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
        /// Все дома района подряд, как <c>_houses()</c>. Краска применяется только если цветов ровно столько же, сколько домов
        /// (<paramref name="colorsMatch"/>), иначе ни к одному: как <c>use_colors</c> в Godot.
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
