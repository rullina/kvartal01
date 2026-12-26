using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Kvartal.World.District.Tests
{
    /// <summary>
    /// District data in the C# table, Godot JSON and original blocks_data.gd / house_colors.gd must match
    /// in house count, order, values and colors.
    /// </summary>
    public class DataTests
    {
        static readonly Regex BlockRow = new Regex(@"^\s*\[\s*(-?[\d.]+),\s*(-?[\d.]+),\s*(-?[\d.]+),\s*(-?[\d.]+),\s*(-?[\d.]+),\s*(-?[\d.]+)\s*\],?\s*$", RegexOptions.Multiline);
        static readonly Regex ColorRow = new Regex("^\\s*\\[\\s*\"([^\"]*)\",\\s*\"([^\"]*)\"\\s*\\],?\\s*$", RegexOptions.Multiline);

        static double D(string s) => double.Parse(s, CultureInfo.InvariantCulture);

        static List<double[]> GdBlocks() =>
            BlockRow.Matches(Repo.Read(Repo.BlocksGd)).Cast<Match>().Select(m => Enumerable.Range(1, 6).Select(i => D(m.Groups[i].Value)).ToArray()).ToList();

        static List<string[]> GdColors() =>
            ColorRow.Matches(Repo.Read(Repo.ColorsGd)).Cast<Match>().Select(m => new[] { m.Groups[1].Value, m.Groups[2].Value }).ToList();

        [Fact]
        public void District_has_132_houses_everywhere()
        {
            Assert.Equal(132, DistrictBlocksData.All.Length);
            Assert.Equal(132, GdBlocks().Count);
            Assert.Equal(132, GdColors().Count);
            Assert.Equal(132, Repo.Golden.GetProperty("count").GetInt32());
            Assert.Equal(132, Repo.Golden.GetProperty("blocks").GetArrayLength());
            Assert.Equal(1, Repo.Golden.GetProperty("format").GetInt32());
            Assert.True(Repo.Golden.GetProperty("colors_match").GetBoolean());
        }

        [Fact]
        public void CSharp_table_equals_godot_source_in_order()
        {
            var gd = GdBlocks();
            var col = GdColors();
            for (int i = 0; i < gd.Count; i++)
            {
                var b = DistrictBlocksData.All[i];
                var g = gd[i];
                Assert.True(b.X == g[0] && b.Z == g[1] && b.Width == g[2] && b.Depth == g[3] && b.Angle == g[4] && b.Floors == (int)g[5],
                    "house " + i + ": C# data differs from blocks_data.gd");
                Assert.True(g[5] == Math.Floor(g[5]), "house " + i + ": non-integer floor count");
                Assert.Equal(col[i][0], b.Wall);
                Assert.Equal(col[i][1], b.Roof);
            }
        }

        [Fact]
        public void Json_from_godot_equals_csharp_table_in_order()
        {
            var arr = Repo.Golden.GetProperty("blocks");
            int i = 0;
            foreach (var e in arr.EnumerateArray())
            {
                var b = DistrictBlocksData.All[i];
                Assert.Equal(i, e.GetProperty("i").GetInt32());
                Assert.True(b.X == e.GetProperty("x").GetDouble() && b.Z == e.GetProperty("z").GetDouble()
                    && b.Width == e.GetProperty("w").GetDouble() && b.Depth == e.GetProperty("d").GetDouble()
                    && b.Angle == e.GetProperty("a").GetDouble() && b.Floors == e.GetProperty("f").GetInt32(), "house " + i + ": JSON and C# differ");
                Assert.Equal(b.Wall, e.GetProperty("wall").GetString());
                Assert.Equal(b.Roof, e.GetProperty("roof").GetString());
                i++;
            }
        }

        [Fact]
        public void First_and_last_rows_are_the_known_ones()
        {
            var f = DistrictBlocksData.All[0];
            Assert.Equal(259.99, f.X);
            Assert.Equal(-257.83, f.Z);
            Assert.Equal(12.55, f.Width);
            Assert.Equal(49.18, f.Depth);
            Assert.Equal(5, f.Floors);
            Assert.Equal("#C9C8BC", f.Wall);
            var l = DistrictBlocksData.All[131];
            Assert.Equal(40.89, l.X);
            Assert.Equal(-106.99, l.Z);
            Assert.Equal(1, l.Floors);
        }

        [Fact]
        public void Colors_are_valid_hex_and_roof_is_empty_or_valid()
        {
            int emptyRoofs = 0;
            foreach (var b in DistrictBlocksData.All)
            {
                Assert.True(b.HasPaint);
                Rgb8.Parse(b.Wall);
                if (b.Roof.Length == 0) emptyRoofs++; else Rgb8.Parse(b.Roof);
            }
            Assert.True(emptyRoofs > 0, "data includes empty roof values (leave unchanged)");
        }

        [Fact]
        public void Panel_flag_follows_floors()
        {
            Assert.Contains(DistrictBlocksData.All, b => b.Panel);
            Assert.Contains(DistrictBlocksData.All, b => !b.Panel);
            foreach (var b in DistrictBlocksData.All) Assert.Equal(b.Floors >= 2, b.Panel);
        }

        [Fact]
        public void Rgb_parse_matches_godot_html()
        {
            Assert.Equal(new Rgb8(0xC9, 0xC8, 0xBC), Rgb8.Parse("#C9C8BC"));
            Assert.Equal(new Rgb8(0xc9, 0xc8, 0xbc), Rgb8.Parse("c9c8bc"));
            Assert.Equal(new Rgb8(0xff, 0x00, 0x88), Rgb8.Parse("#f08"));
            Assert.Equal(new Rgb8(0xff, 0x00, 0x88), Rgb8.Parse("F08"));
            Assert.Throws<ArgumentNullException>(() => Rgb8.Parse(null));
            Assert.Equal("c9c8bc", Rgb8.Parse("#C9C8BC").ToHtml());
            Assert.Throws<FormatException>(() => Rgb8.Parse("#12345"));
            Assert.Throws<FormatException>(() => Rgb8.Parse("#gg0000"));
        }
    }
}
