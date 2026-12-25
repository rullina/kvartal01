using System;
using System.Collections.Generic;

namespace Kvartal.World.District
{
    /// <summary>House or wing footprint (x, z, width, depth, angle). Excludes trees.</summary>
    public readonly struct PlanRect
    {
        public readonly double X, Z, W, D, A;
        public PlanRect(double x, double z, double w, double d, double a) { X = x; Z = z; W = w; D = d; A = a; }
    }

    public sealed partial class DistrictBuilder
    {
        // ------------------------------------------------------------ Trees and shrubs (crown(), tree(), shrub(), _trees())

        /// <summary>
        /// <c>crown()</c> builds one foliage clump using 5 rnd() draws for color, three angles and depth scaling.
        /// With leaf cards, use a 1.35× card and add a dark 0.62× sphere underneath for large clumps.
        /// </summary>
        void Crown(double x, double y, double z, double w, double h, string[] pal, bool large = false)
        {
            Rgba col = C(Pick(pal));
            double ex = Rnd() * 0.56, ey = Rnd() * 6, ez = Rnd() * 0.5;
            double d = w * RangeF(0.71, 1.15);
            Basis3 bas = Basis3.FromEuler(ex, ey, ez).ScaleColumns(w, h, d);
            var at = new V3(x, y, z);
            if (leafCard)
            {
                if (large) // dense dark core to hide the sky
                    sink.Instance(MeshKind.Ball, MatKind.Leaf, new Xf(bas.ScaleColumns(0.62, 0.62, 0.62), at), col.Darkened(0.25f), true, Rgba.Clear);
                sink.Instance(MeshKind.Card, curLeaf, new Xf(bas.ScaleColumns(1.35, 1.35, 1.35), at), col, true, Rgba.Clear);
                return;
            }
            sink.Instance(large ? MeshKind.Ball : MeshKind.Orb, MatKind.Leaf, new Xf(bas, at), col, true, Rgba.Clear);
        }

        /// <summary><c>tree()</c> builds a two-cylinder trunk, birch bark marks where applicable, branches and 1 + 21 canopy clumps (+4 near a house). At detail 0 use one large crown.</summary>
        void Tree(double x, double z, double h, bool birch = true, int detail = 1)
        {
            double w = h * RangeF(0.195, 0.31);
            double dx = RangeF(-0.09, 0.09) * h;
            string[] pal = Rnd() < 0.34 ? Lime : Forest;
            Solid(x, z, Math.Max(0.25, h * 0.028), Math.Max(0.25, h * 0.028), 0, h * 0.74, "tree");
            Rgba bark = birch ? C("#e9e5d3") : C("#6a5643");
            leafCard = assetsOk;
            curLeaf = assetsOk ? (birch ? MatKind.LeafBirch : MatKind.LeafBroad) : MatKind.Leaf;
            Beam(new V3(x, 0, z), new V3(x + dx * 0.35, h * 0.39, z), h * 0.034, bark, true, MatKind.Bark);
            Beam(new V3(x + dx * 0.35, h * 0.39, z), new V3(x + dx, h * 0.87, z), h * 0.017, bark, true, MatKind.Bark);
            if (detail != 0 && birch)
            {
                for (int j = 0; j < 16; j++)
                {
                    double y = RangeF(0.13, 0.38 * h);
                    double bh = RangeF(0.034, 0.157);
                    double ra = Rnd() * 4;
                    double rx = RangeF(-0.22, 0.22);
                    Box(x + dx * y / h, y, z, h * 0.035, bh, h * 0.033, C("#4e4a40"), ra, MatKind.City, false, rx);
                }
            }
            if (detail != 0)
            {
                for (int j = 0; j < 7; j++)
                {
                    double a = j * 2.4;
                    double r = w * RangeF(0.48, 0.82);
                    double y = RangeF(0.48, 0.72) * h;
                    Beam(new V3(x + dx * 0.31, 0.36 * h, z), new V3(x + dx * 0.5 + r * Math.Cos(a), y, z + r * Math.Sin(a)), h * 0.011,
                        birch ? C("#c6bb9e") : bark);
                }
            }
            if (detail == 0)
            {
                Crown(x + dx, h * 0.68, z, w * 2.26, h * 0.7, pal, true);
                return;
            }
            Crown(x + dx, h * 0.715, z, w * 1.6, h * 0.62, pal, true);
            for (int i = 0; i < 21; i++)
            {
                double a = i * 2.4;
                double y = RangeF(0.45, 0.91);
                double r = w * RangeF(0.46, 0.94) * Math.Sqrt(Math.Max(0.0, 1 - Math.Pow((y - 0.59) * 2.1, 2)));
                double xx = x + dx * y + Math.Cos(a) * r, zz = z + Math.Sin(a) * r;
                double cw = w * RangeF(0.72, 1.29);
                double ch = h * RangeF(0.18, 0.36);
                Crown(xx, y * h, zz, cw, ch, y < 0.58 ? Forest : pal, i % 3 == 1);
                if (Len2(x, z) < 95 || Math.Abs(x + 152) < 29)
                {
                    for (int k = 0; k < 4; k++)
                    {
                        double b = a + RangeF(-1.6, 1.6);
                        double ky = y * h + RangeF(-0.125, 0.124) * h;
                        double kw = w * RangeF(0.22, 0.54);
                        double kh = h * RangeF(0.08, 0.19);
                        Crown(xx + Math.Cos(b) * w * 0.42, ky, zz + Math.Sin(b) * w * 0.42, kw, kh, pal);
                    }
                }
            }
        }

        /// <summary><c>shrub()</c> builds a shrub from 7 foliage clumps.</summary>
        void Shrub(double x, double z, double s)
        {
            leafCard = assetsOk; curLeaf = assetsOk ? MatKind.LeafBroad : MatKind.Leaf;
            for (int j = 0; j < 7; j++)
            {
                double cx = x + RangeF(-0.65, 0.65) * s;
                double cy = RangeF(0.26, 0.52) * s;
                double cz = z + RangeF(-0.32, 0.32) * s;
                double cw = s * RangeF(0.55, 1.03);
                double ch = RangeF(0.65, 1.05) * s;
                Crown(cx, cy, cz, cw, ch, Forest);
            }
        }

        static readonly double[][] NearTrees =
        {
            new[] { -12.0, 26, 15 }, new[] { -15.0, 25, 14 }, new[] { -33.0, 25, 12 }, new[] { -41.0, 26, 14 }, new[] { -52.0, 26, 15 },
            new[] { -59.0, 24, 11 }, new[] { -69.0, 24, 13 }, new[] { 38.0, 24, 13 }, new[] { 40.0, 22, 12 }, new[] { 41.0, 3, 12 },
            new[] { 51.0, -1, 14 }, new[] { -86.0, 15, 10 }, new[] { -176.0, 20, 14 }, new[] { -139.0, 21, 13 }, new[] { -128.0, 17, 12 },
            new[] { -163.0, 21, 11 }, new[] { -133.0, -18, 15 }, new[] { -120.0, -35, 15 }, new[] { -149.0, -17, 14 }, new[] { -180.0, -25, 13 },
            new[] { 66.0, 9, 14 }, new[] { 69.0, 28, 11 }, new[] { -8.0, 54, 13 }, new[] { 12.0, 55, 15 }, new[] { 45.0, 56, 11 },
            new[] { -63.0, 53, 12 }, new[] { -80.0, 51, 11 },
        };

        static readonly double[] ShrubRow = { -69, -63, -57, -52, -45, -40, -36, -31, -27, -21, -17, -14, -10, -5, -2, 4, 9, 21, 24, 31, 35, 39, 45, 48 };

        /// <summary>
        /// The "trees" stage adds 27 trees by the school, 39 in the grove, a row along the south road, 395 district attempts (skip roadsides
        /// and <paramref name="plans"/> interiors), shrubs and two entrance trees. <paramref name="plans"/> contains school, Block B and house rectangles
        /// in district <c>plans</c> order (houses use BLOCKS x, z, w, d, angle). Start rnd() at the "cars" marker.
        /// </summary>
        public void Trees(IReadOnlyList<PlanRect> plans, bool buildFar = true)
        {
            sink.BeginStage("trees");
            foreach (double[] q in NearTrees) Tree(q[0], q[1], q[2]);
            for (int j = 0; j < 39; j++)
            {
                double tx = RangeF(-183, -119);
                double tz = RangeF(-50, -4);
                double th = RangeF(7, 17);
                bool birch = Rnd() < 0.7;
                Tree(tx, tz, th, birch, j % 3 == 0 ? 1 : 0);
            }
            if (buildFar)
            {
                double x = -210.0;
                while (x < 216.0)
                {
                    Tree(x, 180 + x * 0.035, RangeF(7, 11), false, 0);
                    x += 8.0;
                }
                for (int i = 0; i < 395; i++)
                {
                    double tx = RangeF(-276, 268);
                    double tz = RangeF(-244, 250);
                    if ((tx > -195 && tx < 66 && Math.Abs(tz) < 80) || Math.Abs(tx - 57) < 6 || Math.Abs(tx + 102) < 8
                        || Math.Abs(tz - 46) < 8 || Math.Abs(tz + 71) < 8 || Math.Abs(tz - 182) < 31) continue;
                    bool inside = false;
                    foreach (PlanRect p in plans)
                        if (Math.Abs(tx - p.X) < p.W * 0.5 && Math.Abs(tz - p.Z) < p.D * 0.5) { inside = true; break; }
                    if (inside) continue;
                    double th = RangeF(7, 18);
                    bool birch = Rnd() > 0.46;
                    Tree(tx, tz, th, birch, Len2(tx, tz) < 125 ? 1 : 0);
                }
            }
            foreach (double x in ShrubRow)
            {
                double sz = RangeF(27, 29.5);
                double ss = RangeF(0.52, 1.36);
                Shrub(x, sz, ss);
            }
            for (int i = 0; i < 5; i++)
                for (int j = 0; j < 4; j++)
                    Shrub(24 + i * 2.33, 20 + j * 1.97, 0.58);
            for (int j = 0; j < 40; j++)
            {
                double sz = RangeF(-54, 12);
                double ss = RangeF(0.86, 1.88);
                Shrub(-81.5, sz, ss);
            }
            Tree(5.7, 24.3, 10.7, true);
            Tree(22.6, 22.5, 11.6, true);
        }
    }
}
