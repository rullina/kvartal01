using System;

namespace Kvartal.World.District
{
    public sealed partial class DistrictBuilder
    {
        // ------------------------------------------------------------ Stadium (marking/rect/circle, _stadium())

        void Marking(double x, double z, double X, double Z) => Line(x, z, X, Z, 0.117, C("#fffbea"), 0.069);

        void RectMarks(double x, double z, double w, double d)
        {
            foreach (double s in new[] { -1.0, 1.0 })
            {
                Marking(x - w / 2, z + s * d / 2, x + w / 2, z + s * d / 2);
                Marking(x + s * w / 2, z - d / 2, x + s * w / 2, z + d / 2);
            }
        }

        void CircleMarks(double x, double z, double r)
        {
            const double Tau = Math.PI * 2.0;
            for (int i = 0; i < 44; i++)
            {
                double a = Tau * i / 44.0, b = a + Tau / 44.0;
                Marking(x + Math.Cos(a) * r, z + Math.Sin(a) * r, x + Math.Cos(b) * r, z + Math.Sin(b) * r);
            }
        }

        /// <summary>The "stadium" stage adds the track, field, markings, goals with nets, corner flags and pull-up bars without advancing rnd().</summary>
        public void Stadium()
        {
            sink.BeginStage("stadium");
            Rgba white = C("#fffbea"), steel = C("#35474a");
            Ground(-33, -30, 82, 51, C("#6e7471"), 0.019, 0, 1);
            Ground(-52, 7, 43, 20, C("#a49c86"), 0.018, 0, 4);
            // "Track" uses an 80×40 PlaneMesh with the stadium shader at (−33, 0.044, −30).
            sink.GroundPlane("Track", 80, 40, Xf.At(-33, 0.044, -30), Rgba.Clear, -1);
            double fx = -33.0, fz = -30.0, hl = 28.0, hw = 14.0;
            Ground(-52, 7, 39, 15, C("#b4604d"), 0.032, 0, 3);
            RectMarks(fx, fz, hl * 2, hw * 2); Marking(fx, fz - hw, fx, fz + hw); CircleMarks(fx, fz, 4.6); CircleMarks(fx, fz, 0.15);
            foreach (double s in new[] { -1.0, 1.0 })
            {
                double gx = fx + s * hl;
                RectMarks(gx - s * 4.0, fz, 8.0, 17.0);
                RectMarks(gx - s * 1.5, fz, 3.0, 8.0);
                CircleMarks(gx - s * 6.0, fz, 0.15);
                for (int i = 0; i < 9; i++)
                {
                    double a0 = -1.05 + 2.1 * i / 9.0, a1 = -1.05 + 2.1 * (i + 1) / 9.0;
                    double cx = gx - s * 6.0;
                    if (Math.Abs(Math.Cos(a0)) * 4.0 > 1.9)
                        Marking(cx - s * Math.Cos(a0) * 4.0, fz + Math.Sin(a0) * 4.0, cx - s * Math.Cos(a1) * 4.0, fz + Math.Sin(a1) * 4.0);
                }
                // 5 × 2.2 m goals with nets behind the line
                double gw = 2.5, gh = 2.2, dp = 1.6;
                foreach (double z in new[] { fz - gw, fz + gw })
                {
                    Solid(gx, z, 0.12, 0.12, 0, gh, "post");
                    Beam(new V3(gx, 0, z), new V3(gx, gh, z), 0.115, white, true, MatKind.Metal);
                    Beam(new V3(gx, gh, z), new V3(gx + dp * s, 0.14, z), 0.078, white, true, MatKind.Metal);
                    for (int j = 1; j < 11; j++)
                        Beam(new V3(gx, gh - j * 0.19, z), new V3(gx + s * dp * j / 11, gh - j * 0.19, z), 0.022, white, false);
                }
                for (int j = 1; j < 26; j++)
                    Beam(new V3(gx, gh, fz - gw + j * gw * 2.0 / 26.0), new V3(gx + s * dp, 0.13, fz - gw + j * gw * 2.0 / 26.0), 0.022, white, false);
                Beam(new V3(gx, gh, fz - gw), new V3(gx, gh, fz + gw), 0.127, white, true, MatKind.Metal);
                Beam(new V3(gx + s * dp, 0.13, fz - gw), new V3(gx + s * dp, 0.13, fz + gw), 0.05, white, false, MatKind.Metal);
                // corner flags
                foreach (double z in new[] { fz - hw, fz + hw })
                {
                    Beam(new V3(gx, 0, z), new V3(gx, 1.5, z), 0.035, C("#e9e4d0"), false, MatKind.Metal);
                    Box(gx + s * 0.18, 1.36, z, 0.34, 0.24, 0.01, C("#e0b52a"), 0, MatKind.City, false);
                }
            }
            // pull-up bars
            foreach (double a in new[] { -67.0, -58.0, -49.0, -41.0 })
            {
                Solid(a + 2.55, 6, 5.2, 0.11, 0, 2.56, "bars"); Solid(a + 1.3, 9.34, 2.7, 0.82, 0, 1.32, "bars");
                for (int t = 0; t < 4; t++)
                {
                    Box(a + t * 1.7, 1.28, 6, 0.106, 2.56, 0.106, steel, 0, MatKind.Metal);
                    if (t < 3) Box(a + t * 1.7 + 0.85, 2.49 - t * 0.25, 6, 1.7, 0.086, 0.086, C("#e6a83a"), 0, MatKind.Metal);
                }
                foreach (double z in new[] { 9.0, 9.68 })
                {
                    foreach (double i in new[] { 0.0, 2.6 }) Box(a + i, 0.66, z, 0.1, 1.32, 0.1, steel, 0, MatKind.Metal);
                    Box(a + 1.3, 1.32, z, 2.7, 0.107, 0.1, C("#eab04d"), 0, MatKind.Metal);
                }
            }
        }
    }
}
