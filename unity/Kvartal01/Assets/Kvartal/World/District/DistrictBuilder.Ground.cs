using System;

namespace Kvartal.World.District
{
    public sealed partial class DistrictBuilder
    {
        // ------------------------------------------------------------ Ground and roads (_ground_and_roads())

        /// <summary>The "ground" stage adds 2400×2400 ground, roads, paths and crosswalk markings without advancing rnd().</summary>
        public void GroundAndRoads()
        {
            sink.BeginStage("ground");
            Ground(0, 0, 2400, 2400, C("#7f9b52"), 0.0, 0.0, 0);
            // The adapter adds an 850×0.5×850 collision slab centered at (0, −0.25, 0). Godot uses CollisionShape3D on "ground" outside solid().
            Rgba dirt = C("#b9a991"), asphalt = C("#5f6466"), path = C("#a9adac");
            Road(new[] { P(-370, 33), P(-102, 44.4), P(58.6, 47.7), P(310, 58.5) }, 8.8, asphalt, 0.017, 1);
            Road(new[] { P(-91, -315), P(-98.6, -74), P(-101.5, 44.4), P(-110, 238) }, 9, asphalt, 0.025, 1);
            Road(new[] { P(60, -295), P(54.6, -69), P(60.3, -56), P(58.6, 47.7), P(49, 71), P(53, 260) }, 6.4, dirt, 0.016, 2);
            Road(new[] { P(-310, -82), P(-98.6, -74), P(54.6, -69), P(330, -58) }, 7, asphalt, 0.019, 1);
            Road(new[] { P(-300, 153), P(-107, 160), P(52, 167), P(300, 175) }, 10, asphalt, 0.022, 1);
            Road(new[] { P(-300, 188), P(-108, 197), P(52, 202), P(300, 210) }, 10, asphalt, 0.023, 1);
            Road(new[] { P(-190, 26), P(-108, 28), P(-92, 28), P(-77, 31), P(54, 35) }, 2.8, path, 0.034, 4);
            Road(new[] { P(-117, 159), P(-109, 44), P(-107, -75), P(-101, -201) }, 2.4, path, 0.031, 4);
            Road(new[] { P(-92, 28), P(-89, -61) }, 2.2, path, 0.035, 4);
            Road(new[] { P(15, 14), P(15, 36) }, 3.5, C("#adb1b0"), 0.038, 4);
            Road(new[] { P(-152, 15), P(-152, 29) }, 3.6, path, 0.037, 4);
            Ground(9, 40.6, 91, 5.1, C("#7b7e7f"), 0.018, 0.028, 1);
            Rgba white = C("#fffbea");
            double x = -110.0;
            while (x < -93.0)
            {
                Line(x, 28, x, 25, 0.63, white);
                x += 1.25;
            }
            foreach (int side in new[] { -1, 1 })
                Line(15 + side * 1.86, 15, 15 + side * 1.86, 32, 0.2, white);
        }

        static double[] P(double x, double z) => new[] { x, z };
    }
}
