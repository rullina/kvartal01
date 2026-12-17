using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Xunit;

namespace Kvartal.World.District.Tests
{
    /// <summary>
    /// Геометрия района: порт на C# против эталона Godot (<c>Data/district_geometry.json</c>, его пишет
    /// tools/unity-export/district/export_geometry.gd с трассировкой настоящего district.gd).
    /// Сверяются число экземпляров, хэш последовательности «меш|материал|тень», суммы 20 чисел, выборка экземпляров, плоскости земли,
    /// коллизии, укрытия, фонари. Числа Godot float32, C# считает double: допуск 1e-4 + 1e-5·|v|.
    /// </summary>
    public class GeometryTests
    {
        static JsonElement Gold => Repo.Geometry;
        static uint Mark(string stage) => Repo.Golden.GetProperty("rng_marks").GetProperty(stage).GetUInt32();

        static string MeshName(MeshKind k) => k.ToString().ToLowerInvariant();
        static string MatName(MatKind k)
        {
            switch (k)
            {
                case MatKind.LeafBroad: return "leaf_broad";
                case MatKind.LeafBirch: return "leaf_birch";
                default: return k.ToString().ToLowerInvariant();
            }
        }

        static void Near(double expected, double actual, string what)
        {
            double tol = 1e-4 + 1e-5 * Math.Abs(expected);
            Assert.True(Math.Abs(expected - actual) <= tol, what + ": эталон " + expected + ", C# " + actual);
        }

        static JsonElement Stage(string name) => Gold.GetProperty("stages").EnumerateArray().First(s => s.GetProperty("name").GetString() == name);

        /// <summary>Строит один этап с нужным входным состоянием rnd().</summary>
        static (RecordingSink sink, DistrictRng rng) Build(string stage)
        {
            var sink = new RecordingSink();
            var plans = Gold.GetProperty("plans").EnumerateArray()
                .Select(p => new PlanRect(p[0].GetDouble(), p[1].GetDouble(), p[2].GetDouble(), p[3].GetDouble(), p[4].GetDouble())).ToList();
            bool assets = Gold.GetProperty("assets_ok").GetBoolean();
            switch (stage)
            {
                case "ground": { var r = new DistrictRng(Mark("start")); new DistrictBuilder(r, sink, assets).GroundAndRoads(); return (sink, r); }
                case "stadium": { var r = new DistrictRng(Mark("fences")); new DistrictBuilder(r, sink, assets).Stadium(); return (sink, r); }
                case "yard": { var r = new DistrictRng(Mark("stadium")); new DistrictBuilder(r, sink, assets).Yard(); return (sink, r); }
                case "trees": { var r = new DistrictRng(Mark("cars")); new DistrictBuilder(r, sink, assets).Trees(plans); return (sink, r); }
                case "cover_props": { var r = new DistrictRng(Mark("fire_escape")); new DistrictBuilder(r, sink, assets).CoverProps(); return (sink, r); }
                case "lamps": { var r = new DistrictRng(Mark("roof_props")); new DistrictBuilder(r, sink, assets).Lamps(); return (sink, r); }
            }
            throw new ArgumentException(stage);
        }

        public static IEnumerable<object[]> Stages() =>
            new[] { "ground", "stadium", "yard", "trees", "cover_props", "lamps" }.Select(s => new object[] { s });

        [Theory, MemberData(nameof(Stages))]
        public void Instances_match_godot(string stage)
        {
            var (sink, _) = Build(stage);
            var gs = Stage(stage);
            var items = sink.Items.Where(i => i.Stage == stage).ToList();
            Assert.Equal(gs.GetProperty("instances").GetInt32(), items.Count);

            // Точная последовательность «меш|материал|тень».
            string seq = string.Join("\n", items.Select(i => MeshName(i.Mesh) + "|" + MatName(i.Mat) + "|" + (i.Shadow ? 1 : 0)));
            string hex = string.Concat(SHA256.Create().ComputeHash(Encoding.UTF8.GetBytes(seq)).Select(b => b.ToString("x2")));
            Assert.Equal(gs.GetProperty("digest").GetString(), hex);

            // Суммы 20 чисел экземпляров.
            var sums = new double[20];
            foreach (var it in items)
            {
                double[] f = it.Xf.ToArray().Concat(it.Color.ToArray().Select(v => (double)v)).Concat(it.Custom.ToArray().Select(v => (double)v)).ToArray();
                for (int j = 0; j < 20; j++) sums[j] += f[j];
            }
            var gsums = gs.GetProperty("sums").EnumerateArray().Select(v => v.GetDouble()).ToArray();
            for (int j = 0; j < 20; j++)
                Assert.True(Math.Abs(gsums[j] - sums[j]) <= 0.05 + 1e-5 * Math.Abs(gsums[j]), "сумма #" + j + ": эталон " + gsums[j] + ", C# " + sums[j]);

            // Выборка экземпляров целиком.
            int checkedSamples = 0;
            foreach (var s in gs.GetProperty("samples").EnumerateArray())
            {
                var it = items[s.GetProperty("i").GetInt32()];
                Assert.Equal(s.GetProperty("mesh").GetString(), MeshName(it.Mesh));
                Assert.Equal(s.GetProperty("mat").GetString(), MatName(it.Mat));
                Assert.Equal(s.GetProperty("shadow").GetBoolean(), it.Shadow);
                var xf = it.Xf.ToArray();
                int k = 0;
                foreach (var v in s.GetProperty("xf").EnumerateArray()) Near(v.GetDouble(), xf[k++], stage + " #" + s.GetProperty("i") + " xf[" + (k - 1) + "]");
                k = 0; var col = it.Color.ToArray();
                foreach (var v in s.GetProperty("col").EnumerateArray()) Near(v.GetDouble(), col[k++], stage + " цвет");
                k = 0; var cu = it.Custom.ToArray();
                foreach (var v in s.GetProperty("cust").EnumerateArray()) Near(v.GetDouble(), cu[k++], stage + " custom");
                checkedSamples++;
            }
            Assert.Equal(gs.GetProperty("samples").GetArrayLength(), checkedSamples);
        }

        [Theory, MemberData(nameof(Stages))]
        public void Random_state_after_stage_equals_godot(string stage)
        {
            var (_, rng) = Build(stage);
            Assert.Equal(Mark(stage), rng.State);
        }

        [Theory, MemberData(nameof(Stages))]
        public void Ground_planes_solids_and_covers_match_godot(string stage)
        {
            var (sink, _) = Build(stage);
            var planes = sink.Planes.Where(p => p.Stage == stage).ToList();
            var gp = Gold.GetProperty("ground").EnumerateArray().Where(p => p.GetProperty("stage").GetString() == stage).ToList();
            Assert.Equal(gp.Count, planes.Count);
            for (int i = 0; i < gp.Count; i++)
            {
                Assert.Equal(gp[i].GetProperty("name").GetString(), planes[i].Name);
                Near(gp[i].GetProperty("size")[0].GetDouble(), planes[i].SizeX, stage + " плоскость " + i + " ширина");
                Near(gp[i].GetProperty("size")[1].GetDouble(), planes[i].SizeZ, stage + " плоскость " + i + " глубина");
                Assert.Equal((int)gp[i].GetProperty("kind").GetDouble(), planes[i].Kind);
                var xf = planes[i].Xf.ToArray();
                for (int k = 0; k < 12; k++) Near(gp[i].GetProperty("xf")[k].GetDouble(), xf[k], stage + " плоскость " + i + " xf");
                var t = planes[i].Tint.ToArray();
                for (int k = 0; k < 4; k++) Near(gp[i].GetProperty("tint")[k].GetDouble(), t[k], stage + " плоскость " + i + " цвет");
            }
            var solids = sink.Solids.Where(p => p.Stage == stage).ToList();
            var gso = Gold.GetProperty("solids").EnumerateArray().Where(p => p.GetProperty("stage").GetString() == stage).ToList();
            Assert.Equal(gso.Count, solids.Count);
            for (int i = 0; i < gso.Count; i++)
            {
                var g = gso[i];
                Assert.Equal(g.GetProperty("kind").GetString(), solids[i].Kind);
                Near(g.GetProperty("x").GetDouble(), solids[i].X, stage + " solid x");
                Near(g.GetProperty("z").GetDouble(), solids[i].Z, stage + " solid z");
                Near(g.GetProperty("w").GetDouble(), solids[i].W, stage + " solid w");
                Near(g.GetProperty("d").GetDouble(), solids[i].D, stage + " solid d");
                Near(g.GetProperty("a").GetDouble(), solids[i].A, stage + " solid a");
                Near(g.GetProperty("h").GetDouble(), solids[i].H, stage + " solid h");
                Near(g.GetProperty("y0").GetDouble(), solids[i].Y0, stage + " solid y0");
            }
            var covers = sink.Covers.Where(p => p.Stage == stage).ToList();
            var gc = Gold.GetProperty("covers").EnumerateArray().Where(p => p.GetProperty("stage").GetString() == stage).ToList();
            Assert.Equal(gc.Count, covers.Count);
            for (int i = 0; i < gc.Count; i++)
            {
                var g = gc[i];
                Assert.Equal(g.GetProperty("name").GetString(), covers[i].Name);
                Near(g.GetProperty("x").GetDouble(), covers[i].X, stage + " cover x");
                Near(g.GetProperty("z").GetDouble(), covers[i].Z, stage + " cover z");
                Near(g.GetProperty("w").GetDouble(), covers[i].W, stage + " cover w");
                Near(g.GetProperty("h").GetDouble(), covers[i].H, stage + " cover h");
                Near(g.GetProperty("d").GetDouble(), covers[i].D, stage + " cover d");
                Near(g.GetProperty("a").GetDouble(), covers[i].A, stage + " cover a");
            }
        }

        [Fact]
        public void Stages_without_random_numbers_do_not_touch_the_generator()
        {
            foreach (var s in new[] { "ground", "stadium", "cover_props", "lamps" })
            {
                var (_, rng) = Build(s);
                Assert.Equal(0, rng.Draws);
            }
        }

        [Fact]
        public void Yard_and_trees_use_the_expected_number_of_draws()
        {
            // Входное и выходное состояния известны из Godot: число шагов арифметики должно сойтись.
            var (_, ry) = Build("yard");
            var (_, rt) = Build("trees");
            Assert.Equal(Mark("yard"), DistrictRng.Advance(Mark("stadium"), ry.Draws));
            Assert.Equal(Mark("trees"), DistrictRng.Advance(Mark("cars"), rt.Draws));
            Assert.True(ry.Draws > 20000 && rt.Draws > 40000, "yard " + ry.Draws + ", trees " + rt.Draws);
        }

        [Fact]
        public void Plans_end_with_all_houses_in_blocks_order()
        {
            var plans = Gold.GetProperty("plans").EnumerateArray().ToList();
            Assert.Equal(plans.Count - 132, plans.Count - DistrictBlocksData.All.Length);
            int off = plans.Count - 132;
            for (int i = 0; i < 132; i++)
            {
                var b = DistrictBlocksData.All[i];
                Assert.Equal(b.X, plans[off + i][0].GetDouble());
                Assert.Equal(b.Z, plans[off + i][1].GetDouble());
                Assert.Equal(b.Width, plans[off + i][2].GetDouble());
                Assert.Equal(b.Depth, plans[off + i][3].GetDouble());
                Assert.Equal(b.Angle, plans[off + i][4].GetDouble());
            }
        }

        [Fact]
        public void Lamps_match_godot_in_order_with_all_children()
        {
            var (sink, _) = Build("lamps");
            var gl = Gold.GetProperty("lamps").EnumerateArray().ToList();
            Assert.Equal(gl.Count, sink.Lamps.Count);
            for (int i = 0; i < gl.Count; i++)
            {
                var g = gl[i]; var l = sink.Lamps[i];
                Assert.Equal(g.GetProperty("name").GetString(), l.Name);
                var xf = l.Local.ToArray();
                for (int k = 0; k < 12; k++) Near(g.GetProperty("xf")[k].GetDouble(), xf[k], l.Name + " xf");
                var kids = g.GetProperty("children").EnumerateArray().ToList();
                int ki = 0;
                foreach (var lt in l.Lights)
                {
                    var c = kids[ki++];
                    Assert.Equal(lt.Spot ? "SpotLight3D" : "OmniLight3D", c.GetProperty("type").GetString());
                    var lxf = lt.Local.ToArray();
                    for (int k = 0; k < 12; k++) Near(c.GetProperty("xf")[k].GetDouble(), lxf[k], l.Name + " свет xf[" + k + "]");
                    Near(c.GetProperty("energy").GetDouble(), lt.Energy, l.Name + " энергия");
                    Near(c.GetProperty("range").GetDouble(), lt.Range, l.Name + " дальность");
                    Near(c.GetProperty("atten").GetDouble(), lt.Attenuation, l.Name + " затухание");
                    Near(c.GetProperty("fog").GetDouble(), lt.FogEnergy, l.Name + " туман");
                    if (lt.Spot)
                    {
                        Near(c.GetProperty("angle").GetDouble(), lt.Angle, l.Name + " угол");
                        Assert.Equal(c.GetProperty("shadow").GetBoolean(), lt.Shadow);
                    }
                    var col = lt.Color.ToArray();
                    for (int k = 0; k < 4; k++) Near(c.GetProperty("color")[k].GetDouble(), col[k], l.Name + " цвет света");
                }
                foreach (var b in l.Bulbs)
                {
                    var c = kids[ki++];
                    Assert.Equal("MeshInstance3D", c.GetProperty("type").GetString());
                    var bxf = b.Local.ToArray();
                    for (int k = 0; k < 12; k++) Near(c.GetProperty("xf")[k].GetDouble(), bxf[k], l.Name + " лампочка xf[" + k + "]");
                    Near(c.GetProperty("size")[0].GetDouble(), b.Size.X, l.Name + " лампочка x");
                    Near(c.GetProperty("size")[1].GetDouble(), b.Size.Y, l.Name + " лампочка y");
                    Near(c.GetProperty("size")[2].GetDouble(), b.Size.Z, l.Name + " лампочка z");
                    Near(c.GetProperty("energy").GetDouble(), b.Energy, l.Name + " свечение");
                    var col = b.Color.ToArray();
                    for (int k = 0; k < 4; k++) Near(c.GetProperty("color")[k].GetDouble(), col[k], l.Name + " цвет лампочки");
                }
                var coll = kids[ki++];
                Assert.Equal("CollisionShape3D", coll.GetProperty("type").GetString());
                Near(coll.GetProperty("size")[0].GetDouble(), l.ColliderSize.X, l.Name + " коллизия x");
                Near(coll.GetProperty("size")[1].GetDouble(), l.ColliderSize.Y, l.Name + " коллизия y");
                Near(coll.GetProperty("size")[2].GetDouble(), l.ColliderSize.Z, l.Name + " коллизия z");
                Assert.Equal(kids.Count, ki);
            }
        }

        [Fact]
        public void Models_and_signs_match_godot()
        {
            var sink = new RecordingSink();
            var r = new DistrictRng(Mark("stadium"));
            new DistrictBuilder(r, sink, true).Yard();
            new DistrictBuilder(new DistrictRng(Mark("fire_escape")), sink, true).CoverProps();
            // Скамейки и контейнеры: сколько моделей на каждое укрытие и с каким поворотом.
            var gold = Gold.GetProperty("cover_models").EnumerateArray().ToList();
            var byCover = sink.Models.GroupBy(m => m.Cover).ToDictionary(g => g.Key, g => g.ToList());
            Assert.Equal(gold.Count(g => g.GetProperty("name").GetString() == "Bench"), sink.Covers.Count(c => c.Name == "Bench"));
            Assert.Equal(gold.Where(g => g.GetProperty("name").GetString() == "Bench").Sum(g => g.GetProperty("children").GetArrayLength()),
                sink.Models.Count(m => m.Model == ModelKind.Bench));
            Assert.Equal(gold.Count(g => g.GetProperty("name").GetString() == "Container"), sink.Models.Count(m => m.Model == ModelKind.Container));
            var gb = gold.Where(g => g.GetProperty("name").GetString() == "Bench").SelectMany(g => g.GetProperty("children").EnumerateArray()).ToList();
            var cb = sink.Models.Where(m => m.Model == ModelKind.Bench).ToList();
            for (int i = 0; i < gb.Count; i++)
            {
                Near(gb[i].GetProperty("pos")[0].GetDouble(), cb[i].Pos.X, "скамейка x");
                Near(gb[i].GetProperty("yaw").GetDouble(), cb[i].Yaw, "скамейка поворот");
            }
            var gsg = Gold.GetProperty("signs").EnumerateArray().ToList();
            var mine = sink.Signs;
            Assert.Equal(2, mine.Count);
            foreach (var s in mine)
            {
                var g = gsg.First(x => x.GetProperty("text").GetString() == s.Text);
                Near(g.GetProperty("pos")[0].GetDouble(), s.Pos.X, s.Text + " x");
                Near(g.GetProperty("pos")[1].GetDouble(), s.Pos.Y, s.Text + " y");
                Near(g.GetProperty("pos")[2].GetDouble(), s.Pos.Z, s.Text + " z");
                Near(g.GetProperty("pixel_size").GetDouble(), s.PixelSize, s.Text + " размер пикселя");
            }
        }

        [Fact]
        public void Leaf_card_mesh_matches_godot()
        {
            var card = Gold.GetProperty("card_mesh");
            var v = card.GetProperty("vertices").EnumerateArray().ToList();
            var n = card.GetProperty("normals").EnumerateArray().ToList();
            var uv = card.GetProperty("uvs").EnumerateArray().ToList();
            Assert.Equal(v.Count, CardMesh.Vertices.Length);
            for (int i = 0; i < v.Count; i++)
            {
                Near(v[i][0].GetDouble(), CardMesh.Vertices[i].X, "карта вершина " + i);
                Near(v[i][1].GetDouble(), CardMesh.Vertices[i].Y, "карта вершина " + i);
                Near(v[i][2].GetDouble(), CardMesh.Vertices[i].Z, "карта вершина " + i);
                Near(n[i][0].GetDouble(), CardMesh.Normals[i].X, "карта нормаль " + i);
                Near(n[i][1].GetDouble(), CardMesh.Normals[i].Y, "карта нормаль " + i);
                Near(n[i][2].GetDouble(), CardMesh.Normals[i].Z, "карта нормаль " + i);
                Near(uv[i][0].GetDouble(), CardMesh.Uvs[i][0], "карта uv " + i);
                Near(uv[i][1].GetDouble(), CardMesh.Uvs[i][1], "карта uv " + i);
            }
        }
    }
}
