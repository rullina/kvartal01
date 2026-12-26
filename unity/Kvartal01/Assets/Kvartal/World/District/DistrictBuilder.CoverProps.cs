using System;

namespace Kvartal.World.District
{
    public sealed partial class DistrictBuilder
    {
        // ------------------------------------------------------------ Stadium cover (_cover_props(), _grandstand(), sign_text())

        /// <summary><c>sign_text()</c> creates a backing box and label.</summary>
        void SignText(string text, double x, double y, double z, double w, double h, Rgba bg, Rgba fg)
        {
            Box(x, y, z - 0.03, w, h, 0.04, bg, 0.0, MatKind.City, false);
            sink.Sign(text, new V3(x, y, z), fg, h / 110.0);
        }

        /// <summary><c>_grandstand()</c> builds five north-facing concrete steps, seats, a back wall with posts and handrail, and side walls.</summary>
        void Grandstand(double cx, double w)
        {
            Rgba conc = C("#9b9c96");
            double front = -51.0;
            Rgba[] seat = { C("#2e6aa8"), C("#c6402f"), C("#e3b533"), C("#2e6aa8"), C("#e8e6dc") };
            Box(cx, 0.5, front - 0.1, w, 1.0, 0.2, C("#b9b7ad"));
            for (int r = 0; r < 5; r++)
            {
                double z = front - 0.45 - r * 0.85, top = 0.55 + r * 0.42;
                Box(cx, top * 0.5, z, w, top, 0.85, conc);
                Box(cx, top + 0.06, z - 0.12, w - 0.4, 0.12, 0.36, seat[r], 0, MatKind.Metal);
            }
            double back = front - 0.45 - 4 * 0.85 - 0.5;
            Box(cx, 1.5, back, w, 3.0, 0.2, conc.Darkened(0.08f));
            int n = (int)(w / 2.5) + 1;
            for (int i = 0; i < n; i++)
            {
                double x = cx - w * 0.5 + i * w / (int)(w / 2.5);
                Beam(new V3(x, 3.0, back), new V3(x, 4.0, back), 0.05, C("#35474a"), true, MatKind.Metal);
            }
            Beam(new V3(cx - w * 0.5, 4.0, back), new V3(cx + w * 0.5, 4.0, back), 0.05, C("#35474a"), true, MatKind.Metal);
            // stair aisles at both ends
            foreach (double s in new[] { -1.0, 1.0 })
                Box(cx + s * (w * 0.5 + 0.05), 1.5, (front + back) * 0.5, 0.1, 3.0, front - back, conc.Darkened(0.05f));
            Cover(cx, (front + back) * 0.5 - 0.1, w, 1.0, 0.2, 0, "Stand");
            sink.CoverMovedZ("Stand", front - 0.1);
            // The adapter builds the StandSteps body (steps and back wall) from the same values via StandSteps().
        }

        /// <summary>Grandstand collision (StandSteps) includes five steps and a back wall centered locally at cx.</summary>
        public static (V3 center, V3 size)[] StandSteps(double cx, double w)
        {
            double front = -51.0, back = front - 0.45 - 4 * 0.85 - 0.5;
            var res = new (V3, V3)[6];
            for (int r = 0; r < 5; r++)
            {
                double top = 0.55 + r * 0.42;
                res[r] = (new V3(cx, top * 0.5, front - 0.45 - r * 0.85), new V3(w, top, 0.85));
            }
            res[5] = (new V3(cx, 2.0, back), new V3(w, 4.0, 0.2));
            return res;
        }

        /// <summary>The "cover_props" stage adds team benches, two stands, a scoreboard and two dumpsters without advancing rnd().</summary>
        public void CoverProps()
        {
            sink.BeginStage("cover_props");
            Rgba green = C("#3f5f4a"), steel = C("#35474a");
            // Uncovered team benches along the south sideline have concrete bases and 1.1 m steel backs for police cover.
            foreach (double x in new[] { -40.0, -21.0 })
            {
                Cover(x, -45.2, 5.0, 1.15, 0.7, 0, "TeamBench");
                Box(x, 0.12, -45.2, 5.0, 0.24, 0.7, C("#9a9a92"));
                Box(x, 0.68, -45.47, 5.0, 0.9, 0.08, C("#2c5d8f"), 0, MatKind.Metal);
                Box(x, 1.15, -45.47, 5.04, 0.06, 0.12, C("#e6e3d6"), 0, MatKind.Metal);
                Box(x, 0.5, -45.12, 4.8, 0.06, 0.42, C("#a8693a"));
                for (int u = 0; u < 6; u++) Box(x - 2.2 + u * 0.88, 0.37, -45.12, 0.06, 0.26, 0.36, steel, 0, MatKind.Metal);
            }
            // stands beyond the south straight
            Grandstand(-51.5, 23.0);
            Grandstand(-6.0, 10.0);
            // scoreboard above the west stand facing the field
            double tx = -51.5, tz = -56.3;
            foreach (double u in new[] { -2.6, 2.6 })
            {
                Beam(new V3(tx + u, 0, tz), new V3(tx + u, 6.0, tz), 0.22, steel, true, MatKind.Metal);
                Solid(tx + u, tz, 0.24, 0.24, 0, 6.0, "post");
            }
            Box(tx, 5.6, tz, 6.6, 2.4, 0.3, C("#1d2328"), 0, MatKind.Metal);
            SignText("SCHOOL  0 : 0  GUESTS", tx, 5.9, tz + 0.2, 6.2, 0.7, C("#14181b"), C("#ffb640"));
            SignText("STADIUM", tx, 5.0, tz + 0.2, 3.0, 0.5, C("#14181b"), C("#e8f0f2"));
            // dumpsters by the back door and stadium
            foreach (double[] p in new[] { new[] { -30.0, -12.6, 0.0 }, new[] { -33.0, -12.6, 0.0 } })
            {
                double x = p[0], z = p[1], a = p[2];
                Cover(x, z, 1.9, 1.3, 1.2, a, "Container");
                if (assetsOk)
                {
                    sink.CoverModel("Container", ModelKind.Container, V3.Zero, 0.0);
                    continue;
                }
                Box(x, 0.65, z, 1.9, 1.1, 1.2, green, a, MatKind.Metal);
                Box(x, 1.25, z, 1.95, 0.1, 1.25, green.Darkened(0.2f), a, MatKind.Metal);
            }
        }
    }
}
