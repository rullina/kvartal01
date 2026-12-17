using System;
using System.Collections.Generic;
using System.IO;
using Kvartal.World;
using Xunit;

namespace Kvartal.World.Tests
{
    public class JsonTests
    {
        [Fact]
        public void ParsesBasicsAndGodotSpecials()
        {
            var o = J.Obj(MiniJson.Parse("{\"a\":[1,2.5e1,-3],\"s\":\"x\\n\\u0416\",\"t\":true,\"n\":null,\"i\":inf,\"m\":-inf,\"q\":nan}"));
            Assert.Equal(new double[] { 1, 25, -3 }, J.Doubles(o["a"]));
            Assert.Equal("x\nЖ", J.Str(o, "s"));
            Assert.True(J.Bool(o, "t"));
            Assert.Null(o["n"]);
            Assert.True(double.IsPositiveInfinity(J.Num(o, "i")));
            Assert.True(double.IsNegativeInfinity(J.Num(o, "m")));
            Assert.True(double.IsNaN(J.Num(o, "q")));
            Assert.Equal(7, J.Int(o, "missing", 7));
        }

        [Fact]
        public void WriteRoundTrips()
        {
            string src = "{\"k\":[1.5,\"a\\\"b\",true,null],\"z\":{\"y\":0.1}}";
            Assert.Equal(src, MiniJson.Write(MiniJson.Parse(src)));
        }

        [Theory]
        [InlineData("{")]
        [InlineData("[1,]x")]
        [InlineData("{\"a\" 1}")]
        [InlineData("\"abc")]
        [InlineData("1 2")]
        public void RejectsBrokenJson(string text)
        {
            Assert.Throws<FormatException>(() => MiniJson.Parse(text));
        }
    }

    public class ConvTests
    {
        static Pose Rot(double ax, double ay, double az, double ang, double sx, double sy, double sz, double ox, double oy, double oz)
        {
            double l = Math.Sqrt(ax * ax + ay * ay + az * az); ax /= l; ay /= l; az /= l;
            double c = Math.Cos(ang), s = Math.Sin(ang), t = 1 - c;
            // Rodrigues, столбцы базиса с масштабом
            double[,] r = {
                { t * ax * ax + c, t * ax * ay - s * az, t * ax * az + s * ay },
                { t * ax * ay + s * az, t * ay * ay + c, t * ay * az - s * ax },
                { t * ax * az - s * ay, t * ay * az + s * ax, t * az * az + c } };
            return new Pose { Ox = ox, Oy = oy, Oz = oz,
                Xx = r[0, 0] * sx, Xy = r[1, 0] * sx, Xz = r[2, 0] * sx,
                Yx = r[0, 1] * sy, Yy = r[1, 1] * sy, Yz = r[2, 1] * sy,
                Zx = r[0, 2] * sz, Zy = r[1, 2] * sz, Zz = r[2, 2] * sz };
        }

        static void Apply(Pose p, double x, double y, double z, out double ox, out double oy, out double oz)
        {
            ox = p.Ox + p.Xx * x + p.Yx * y + p.Zx * z;
            oy = p.Oy + p.Xy * x + p.Yy * y + p.Zy * z;
            oz = p.Oz + p.Xz * x + p.Yz * y + p.Zz * z;
        }

        public static IEnumerable<object[]> Poses()
        {
            yield return new object[] { Rot(0, 1, 0, 1.1, 1, 1, 1, 3, 4, -5) };
            yield return new object[] { Rot(1, 2, 3, 0.7, 2, 0.5, 3, -1, 2, 8) };
            yield return new object[] { Rot(0.3, -1, 0.2, 2.9, 1, 1, -1, 0, 0, 0) };     // зеркальная
            yield return new object[] { Pose.Identity };
        }

        [Theory]
        [MemberData(nameof(Poses))]
        public void MatrixMapsMirroredVertexToMirroredWorld(Pose p)
        {
            // Вершина после импорта уже зеркалена S·v; матрица Unity должна давать S·(Godot-мировая точка).
            double wx, wy, wz;
            Apply(p, 0.3, -1.2, 2.5, out wx, out wy, out wz);
            var m = Conv.ToUnityMatrix(p);
            double vx = 0.3, vy = -1.2, vz = -2.5;
            double ux = m[0] * vx + m[4] * vy + m[8] * vz + m[12];
            double uy = m[1] * vx + m[5] * vy + m[9] * vz + m[13];
            double uz = m[2] * vx + m[6] * vy + m[10] * vz + m[14];
            Assert.Equal(wx, ux, 4); Assert.Equal(wy, uy, 4); Assert.Equal(-wz, uz, 4);
            Assert.Equal(1f, m[15]);
        }

        [Theory]
        [MemberData(nameof(Poses))]
        public void TrsReproducesMatrix(Pose p)
        {
            var t = Conv.ToUnityTrs(p);
            var m = Conv.ToUnityMatrix(p);
            double qn = t.Qx * t.Qx + t.Qy * t.Qy + t.Qz * t.Qz + t.Qw * t.Qw;
            Assert.Equal(1.0, qn, 4);
            float[][] axes = { new float[] { 1, 0, 0 }, new float[] { 0, 1, 0 }, new float[] { 0, 0, 1 } };
            float[] sc = { t.Sx, t.Sy, t.Sz };
            for (int a = 0; a < 3; a++)
            {
                float rx, ry, rz;
                Conv.Rotate(t, axes[a][0] * sc[a], axes[a][1] * sc[a], axes[a][2] * sc[a], out rx, out ry, out rz);
                Assert.Equal(m[a * 4], rx, 3); Assert.Equal(m[a * 4 + 1], ry, 3); Assert.Equal(m[a * 4 + 2], rz, 3);
            }
            Assert.Equal(m[12], t.Px, 4); Assert.Equal(m[13], t.Py, 4); Assert.Equal(m[14], t.Pz, 4);
        }

        [Fact]
        public void ZeroScaleInstanceStaysFinite()
        {
            var p = Pose.Identity; p.Xx = p.Yy = p.Zz = 0;
            var t = Conv.ToUnityTrs(p);
            Assert.False(float.IsNaN(t.Qw) || float.IsNaN(t.Qx));
            Assert.Equal(0f, t.Sy);
        }

        [Fact]
        public void PoseMulMatchesApplication()
        {
            var a = Rot(0, 1, 0, 0.9, 1, 1, 1, 1, 2, 3);
            var b = Rot(1, 0, 0, -0.4, 1, 2, 1, -2, 0.5, 1);
            double x, y, z, x2, y2, z2, x3, y3, z3;
            Apply(b, 1, 2, 3, out x, out y, out z);
            Apply(a, x, y, z, out x2, out y2, out z2);
            Apply(a.Mul(b), 1, 2, 3, out x3, out y3, out z3);
            Assert.Equal(x2, x3, 9); Assert.Equal(y2, y3, 9); Assert.Equal(z2, z3, 9);
        }

        [Theory]
        [InlineData(0, 0)]
        [InlineData(1, 8)]
        [InlineData(2, 9)]
        [InlineData(1 << 20, 28)]
        [InlineData(1 << 30, 31)]
        [InlineData(6, 9)]
        public void LayerMap(int mask, int unity)
        {
            Assert.Equal(unity, Conv.UnityLayer(mask));
        }
    }

    public class FixtureTests
    {
        static string FixtureDir { get { return Path.Combine(AppContext.BaseDirectory, "fixture"); } }
        static WorldPackage Open() { return WorldPackage.Open(FixtureDir); }

        [Fact]
        public void FixtureIsValidExport()
        {
            var w = Open();
            Assert.Empty(w.Validate());
            Assert.Equal(2, w.Doc.Version);
            Assert.True(w.Doc.Meshes.Length > 5);
            Assert.True(w.Doc.Nodes.Length > 3);
            Assert.NotEmpty(w.Doc.Bodies); Assert.NotEmpty(w.Doc.Lights); Assert.NotEmpty(w.Doc.Markers);
        }

        [Fact]
        public void CorruptedPartIsReported()
        {
            var good = Open();
            var bytes = new Dictionary<string, byte[]>();
            foreach (var p in good.Doc.PartsMesh) bytes[p.File] = good.ReadFile(p.File);
            foreach (var p in good.Doc.PartsInst) bytes[p.File] = good.ReadFile(p.File);
            bytes[good.Doc.PartsMesh[0].File][100] ^= 0xFF;
            var bad = WorldPackage.Open(File.ReadAllText(Path.Combine(FixtureDir, "world.json")), n => bytes[n]);
            Assert.Contains(bad.Validate(), e => e.Contains("sha256"));
        }

        [Fact]
        public void MeshVerticesAreMirroredAndIndicesKept()
        {
            var w = Open();
            var m = w.Doc.Meshes[0];
            var surf = w.ReadSurface(m, 0);
            byte[] raw = w.ReadFile(w.Doc.PartsMesh[m.Part].File);
            int o = (int)m.Surfaces[0].Offset;
            Assert.Equal(m.Surfaces[0].Vertices, surf.VertexCount);
            Assert.Equal(BitConverter.ToSingle(raw, o), surf.Pos[0]);
            Assert.Equal(-BitConverter.ToSingle(raw, o + 8), surf.Pos[2]);
            Assert.Equal(-BitConverter.ToSingle(raw, o + 20), surf.Nrm[2]);
            Assert.Equal(1f - BitConverter.ToSingle(raw, o + 28), surf.Uv[1]);
            int ib = o + m.Surfaces[0].Vertices * 48;
            Assert.Equal((int)BitConverter.ToUInt32(raw, ib), surf.Indices[0]);
        }

        [Fact]
        public void AllMeshesDecodeWithSaneData()
        {
            var w = Open();
            for (int i = 0; i < w.Doc.Meshes.Length; i++)
            {
                var c = w.ReadMesh(i);
                Assert.Equal(w.Doc.Meshes[i].Surfaces.Length, c.Sub.Length);
                int total = 0, tris = 0;
                foreach (var s in w.Doc.Meshes[i].Surfaces) { total += s.Vertices; tris += s.Indices / 3; }
                Assert.Equal(total, c.VertexCount);
                int sumTri = 0;
                foreach (var idx in c.Sub) { sumTri += idx.Length / 3; foreach (int v in idx) Assert.InRange(v, 0, total - 1); }
                Assert.Equal(tris, sumTri);
                for (int v = 0; v < total; v++)
                {
                    float nl = c.Nrm[v * 3] * c.Nrm[v * 3] + c.Nrm[v * 3 + 1] * c.Nrm[v * 3 + 1] + c.Nrm[v * 3 + 2] * c.Nrm[v * 3 + 2];
                    Assert.True(nl < 1e-6f || Math.Abs(nl - 1) < 1e-2f, "нормаль не единичная в mesh " + i);
                }
            }
        }

        [Fact]
        public void SubmeshIndicesAreOffsetByEarlierSurfaces()
        {
            var w = Open();
            int id = -1;
            for (int i = 0; i < w.Doc.Meshes.Length; i++) if (w.Doc.Meshes[i].Surfaces.Length > 1) id = i;
            Assert.True(id >= 0, "в образце нет многоповерхностного меша");
            var c = w.ReadMesh(id);
            int first = w.Doc.Meshes[id].Surfaces[0].Vertices;
            foreach (int v in c.Sub[1]) Assert.True(v >= first);
        }

        [Fact]
        public void InstancesMatchRawRecords()
        {
            var w = Open();
            bool any = false;
            foreach (var n in w.Doc.Nodes)
            {
                if (n.Kind != "multimesh") continue;
                any = true;
                var s = w.ReadInstances(n);
                Assert.Equal(n.Count, s.Count);
                Assert.Equal(n.Count * 16, s.Matrices.Length);
                Assert.Equal(n.UseColor ? n.Count * 4 : 0, s.Colors.Length);
                Assert.Equal(n.UseCustom ? n.Count * 4 : 0, s.Custom.Length);
                byte[] raw = w.ReadFile(w.Doc.PartsInst[n.InstPart].File);
                int b = (int)n.InstOffset;
                Assert.Equal(BitConverter.ToSingle(raw, b), s.Matrices[12]);                       // O.x
                Assert.Equal(-BitConverter.ToSingle(raw, b + 8), s.Matrices[14]);                  // -O.z
                Assert.Equal(BitConverter.ToSingle(raw, b + 12), s.Matrices[0]);                   // X.x
                Assert.Equal(1f, s.Matrices[15]);
                if (n.UseColor) Assert.Equal(BitConverter.ToSingle(raw, b + 48), s.Colors[0]);
            }
            Assert.True(any);
        }

        [Fact]
        public void EveryMaterialGetsAPlan()
        {
            var w = Open();
            bool shader = false, standard = false;
            foreach (var m in w.Doc.Materials)
            {
                var p = MaterialMapper.Plan(m);
                Assert.Equal(4, p.BaseColor.Length);
                Assert.InRange(p.Cull, 0, 2);
                if (m.Type == "shader") { shader = true; Assert.Equal(MatKind.Placeholder, p.Kind); Assert.Contains("shader", p.Name); Assert.NotEmpty(p.Notes); }
                if (m.Type == "standard") { standard = true; Assert.NotEqual(MatKind.Placeholder, p.Kind); }
            }
            Assert.True(shader && standard);
        }

        [Fact]
        public void EveryShapeGetsACollider()
        {
            var w = Open();
            var kinds = new HashSet<ColliderKind>();
            foreach (var b in w.Doc.Bodies)
                foreach (var s in b.Shapes)
                {
                    var c = ColliderMapper.Plan(s);
                    kinds.Add(c.Kind);
                    if (c.Kind == ColliderKind.TriangleMesh) Assert.InRange(c.MeshId, 0, w.Doc.Meshes.Length - 1);
                    if (c.Kind == ColliderKind.ConvexMesh) { Assert.True(c.Points.Length >= 9); foreach (int t in c.Triangles) Assert.InRange(t, 0, c.Points.Length / 3 - 1); }
                }
            Assert.Contains(ColliderKind.Box, kinds);
            Assert.Contains(ColliderKind.ConvexMesh, kinds);
            Assert.Contains(ColliderKind.TriangleMesh, kinds);
        }

        [Fact]
        public void EveryLightGetsAPlan()
        {
            var w = Open();
            foreach (var l in w.Doc.Lights)
            {
                var p = LightMapper.Plan(l, 1f);
                Assert.Equal(l.Energy, p.Intensity);
                if (l.Type == "spot") Assert.Equal(l.Angle * 2, p.SpotAngle);
            }
        }

        [Fact]
        public void GradientBakeRunsFromTransparentToOpaque()
        {
            var w = Open();
            Assert.NotEmpty(w.Doc.Gradients);
            var g = w.Doc.Gradients[0];
            var px = GradientBaker.Bake(g);
            Assert.Equal(g.Width * g.Height * 4, px.Length);
            Assert.Equal(0f, px[3], 3);
            Assert.Equal(1f, px[(g.Height - 1) * g.Width * 4 + 3], 3);
        }

        [Fact]
        public void MarkersAndNodesKeepPathsAndGroups()
        {
            var w = Open();
            Assert.Contains(w.Doc.Markers, m => m.Name == "PlayerSpawn");
            foreach (var n in w.Doc.Nodes) Assert.False(string.IsNullOrEmpty(n.Path));
        }
    }

    public class MapperTests
    {
        [Fact]
        public void StandardMaterialMapping()
        {
            var m = new MaterialRec { Id = 3, Type = "standard", Rough = 0.25f, Metal = 0.5f, Cull = 2, Transparency = 1,
                UvScale = new float[] { 2, 3, 1 }, UvOffset = new float[] { 0.1f, 0.2f, 0 }, EmissionOn = true,
                Emission = new float[] { 1, 0.5f, 0, 1 }, EmissionEnergy = 4, VertexColorAlbedo = true, RoughTex = "res://a.png" };
            var p = MaterialMapper.Plan(m);
            Assert.Equal(0.75f, p.Smoothness, 4);
            Assert.Equal(0, p.Cull);                            // Godot «disabled» → Unity _Cull Off
            Assert.Equal(SurfaceMode.AlphaBlend, p.Surface);
            Assert.Equal(1f - 3f - 0.2f, p.OffsetY, 4);         // с учётом переворота V
            Assert.Equal(0.1f, p.OffsetX, 4);
            Assert.Equal(new[] { 4f, 2f, 0f }, p.EmissionColor);
            Assert.True(p.Notes.Count >= 2);
            Assert.Equal(1, MaterialMapper.Plan(new MaterialRec { Type = "standard", Cull = 1 }).Cull);
            Assert.Equal(2, MaterialMapper.Plan(new MaterialRec { Type = "standard", Cull = 0 }).Cull);
            Assert.Equal(MatKind.Unlit, MaterialMapper.Plan(new MaterialRec { Type = "standard", Unshaded = true }).Kind);
            Assert.Equal(SurfaceMode.AlphaClip, MaterialMapper.Plan(new MaterialRec { Type = "standard", Transparency = 2 }).Surface);
        }

        [Fact]
        public void PlaneBecomesBoxWithTopOnThePlane()
        {
            var shape = new ShapeRec { Type = "plane", Normal = new float[] { 0, 1, 0 }, D = 2, Local = Pose.Identity };
            var c = ColliderMapper.Plan(shape);
            Assert.Equal(ColliderKind.Box, c.Kind);
            Assert.Equal(2f - ColliderMapper.PlaneThickness / 2, c.Local.Py, 4);   // центр под плоскостью, верх на высоте d
            Assert.Equal(ColliderMapper.PlaneExtent, c.Size[0]);
            // Наклонная плоскость: ось Y бокса смотрит вдоль нормали, центр стоит на нормали
            var f = ColliderMapper.PlaneFrame(new float[] { 1, 0, 0 }, 3);
            Assert.Equal(1.0, f.Yx, 6);
            Assert.Equal(3 - ColliderMapper.PlaneThickness / 2, f.Ox, 6);
            Assert.Equal(0.0, f.Xx * f.Yx + f.Xy * f.Yy + f.Xz * f.Yz, 6);
        }

        [Fact]
        public void SphereAndCapsuleKeepDimensions()
        {
            var c = ColliderMapper.Plan(new ShapeRec { Type = "capsule", Radius = 0.3f, Height = 1.8f, Local = Pose.Identity });
            Assert.Equal(ColliderKind.Capsule, c.Kind);
            Assert.Equal(1.8f, c.Height);
            Assert.Equal(ColliderKind.Sphere, ColliderMapper.Plan(new ShapeRec { Type = "sphere", Radius = 1, Local = Pose.Identity }).Kind);
            Assert.Throws<ArgumentException>(() => ColliderMapper.Plan(new ShapeRec { Type = "cone", Local = Pose.Identity }));
        }

        [Fact]
        public void CylinderMeshHasExpectedExtent()
        {
            var c = ColliderMapper.Plan(new ShapeRec { Type = "cylinder", Radius = 0.5f, Height = 2, Local = Pose.Identity });
            float maxY = 0, maxR = 0;
            for (int i = 0; i < c.Points.Length; i += 3)
            {
                maxY = Math.Max(maxY, Math.Abs(c.Points[i + 1]));
                maxR = Math.Max(maxR, (float)Math.Sqrt(c.Points[i] * c.Points[i] + c.Points[i + 2] * c.Points[i + 2]));
            }
            Assert.Equal(1f, maxY, 4); Assert.Equal(0.5f, maxR, 4);
        }

        [Fact]
        public void ConvexPointsAreMirroredInZ()
        {
            var c = ColliderMapper.Plan(new ShapeRec { Type = "convex", Points = new float[] { 0, 0, 1, 1, 0, 0, 0, 1, 0, 1, 1, 1 }, Local = Pose.Identity });
            Assert.Equal(-1f, c.Points[2]);
            Assert.Equal(new[] { 0, 1, 2, 0, 2, 3 }, c.Triangles);
        }

        [Fact]
        public void LightKinds()
        {
            var spot = new LightRec { Type = "spot", Angle = 30, Energy = 2, Range = 7, Color = new float[] { 1, 0.5f, 0, 1 }, Pose = Pose.Identity, Visible = true };
            var p = LightMapper.Plan(spot, 3f);
            Assert.Equal(UnityLightType.Spot, p.Type); Assert.Equal(60f, p.SpotAngle); Assert.Equal(6f, p.Intensity);
            Assert.Equal(UnityLightType.Directional, LightMapper.Plan(new LightRec { Type = "directional", Color = new float[] { 1, 1, 1, 1 }, Pose = Pose.Identity }, 1).Type);
            // Godot светит вдоль -Z; после перевода должен светить вдоль +Z Unity (поворот единичный)
            Assert.Equal(0f, p.Pose.Qx, 4); Assert.Equal(1f, p.Pose.Qw, 4);
        }
    }

    public class FullExportTests
    {
        // Полная выгрузка (17 МБ) не лежит в Git: тест идёт, только если задана KVARTAL_WORLD_EXPORT.
        [Fact]
        public void FullWorldExportDecodesCompletely()
        {
            string dir = Environment.GetEnvironmentVariable("KVARTAL_WORLD_EXPORT");
            if (string.IsNullOrEmpty(dir) || !File.Exists(Path.Combine(dir, "world.json"))) return;
            var w = WorldPackage.Open(dir);
            Assert.Empty(w.Validate());
            Assert.Equal(168, w.Doc.Meshes.Length);
            long tris = 0;
            for (int i = 0; i < w.Doc.Meshes.Length; i++) { var c = w.ReadMesh(i); foreach (var s in c.Sub) tris += s.Length / 3; }
            Assert.Equal(114998, tris);
            long inst = 0;
            foreach (var n in w.Doc.Nodes) if (n.Kind == "multimesh") inst += w.ReadInstances(n).Count;
            Assert.Equal(39974, inst);
            foreach (var m in w.Doc.Materials) MaterialMapper.Plan(m);
            foreach (var b in w.Doc.Bodies) foreach (var s in b.Shapes) ColliderMapper.Plan(s);
            foreach (var l in w.Doc.Lights) LightMapper.Plan(l, 1);
            foreach (var g in w.Doc.Gradients) GradientBaker.Bake(g);
        }
    }
}
