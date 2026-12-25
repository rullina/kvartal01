using System;

namespace Kvartal.World.District
{
    public sealed partial class DistrictBuilder
    {
        // ------------------------------------------------------------ Yard (bench(), _yard())

        /// <summary><c>bench()</c> adds 2.24×1.04×0.62 cover and a bench using two Poly Haven models if available, otherwise steel supports and boards.</summary>
        void Bench(double x, double z, double s = 1.0)
        {
            Rgba steel = C("#35474a");
            Cover(x, z, 2.24, 1.04, 0.62, 0, "Bench");
            if (assetsOk)
            {
                foreach (double u in new[] { -0.6, 0.6 })
                    sink.CoverModel("Bench", ModelKind.Bench, new V3(u, 0, 0.0), s > 0 ? 0.0 : Math.PI);
                return;
            }
            foreach (double u in new[] { -0.93, 0.93 })
            {
                Box(x + u, 0.25, z, 0.11, 0.47, 0.47, steel, 0, MatKind.Metal);
                Box(x + u, 0.63, z + 0.25 * s, 0.084, 0.8, 0.08, steel, 0, MatKind.Metal);
            }
            for (int j = 0; j < 3; j++)
            {
                Box(x, 0.48, z + j * 0.17 - 0.17, 2.34, 0.08, 0.146, C("#bc743f"));
                Box(x, 0.65 + j * 0.17, z + 0.277 * s, 2.34, 0.14, 0.07, C("#b96b38"));
            }
        }

        static readonly string[] FlowerColors = { "#f55940", "#ffb536", "#ffe1a4", "#de4031" };
        static readonly string[] GrassColors = { "#699534", "#85a936", "#bed263", "#739432" };
        static readonly string[] WhiteBloom = { "#fff5cf", "#ffd043" };

        /// <summary>The "yard" stage adds benches, entrance beds (105 shrubs and flowers per bed) and a school lawn with grass blades and flowers.</summary>
        public void Yard()
        {
            sink.BeginStage("yard");
            foreach (double x in new[] { -23.0, 4.0, 29.0 }) Bench(x, 19, -1);
            foreach (double x in new[] { -40.0, -31.0, -21.0, -11.0 }) Bench(x, -5.5);
            leafCard = assetsOk; curLeaf = MatKind.LeafBroad;
            // entrance beds
            foreach (double x in new[] { 11.5, 18.5 })
            {
                Solid(x, 22, 1.35, 5.8, 0, 0.32, "planter");
                Box(x, 0.16, 22, 1.35, 0.26, 5.8, C("#eeeae0"));
                Box(x, 0.292, 22, 1.21, 0.06, 5.62, C("#4a3527"));
                for (int i = 0; i < 105; i++)
                {
                    double u = x + RangeF(-0.54, 0.54);
                    double z = RangeF(19.34, 24.66);
                    Crown(u, 0.414, z, 0.36, 0.35, Forest);
                    double ry = Rnd() * 6;
                    double py = RangeF(0.55, 0.69);
                    Rgba col = C(Pick(FlowerColors));
                    sink.Instance(MeshKind.Orb, MatKind.Leaf,
                        new Xf(Basis3.FromEuler(0, ry, 0).ScaleColumns(0.2, 0.18, 0.19), new V3(u, py, z)), col, false, Rgba.Clear);
                }
            }
            leafCard = false;
            // school lawn with grass and flowers
            for (int i = 0; i < 2900; i++)
            {
                double x = RangeF(-80, 52);
                double z = RangeF(17, 32);
                if (Math.Abs(x - 15) < 2.2 || z > 31 + x * 0.03) continue;
                double size = RangeF(0.07, 0.35);
                for (int j = 0; j < 3; j++)
                {
                    double ry = Rnd() * 3;
                    Rgba col = C(Pick(GrassColors));
                    sink.Instance(MeshKind.Orb, MatKind.Leaf,
                        new Xf(Basis3.FromEuler(0.1, ry, j * 0.51 - 0.46).ScaleColumns(0.058, size, 0.069), new V3(x + 0.095 * j, 0.04 + size * 0.28, z)),
                        col, false, Rgba.Clear);
                }
                if (i % 8 == 1)
                {
                    Rgba col = C(Pick(WhiteBloom));
                    sink.Instance(MeshKind.Orb, MatKind.Leaf,
                        new Xf(Basis3.Identity.ScaleColumns(0.114, 0.083, 0.114), new V3(x + 0.1, size * 0.8, z)), col, false, Rgba.Clear);
                }
            }
        }
    }
}
