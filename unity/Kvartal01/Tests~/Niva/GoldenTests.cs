using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text.Json;

namespace Kvartal.Vehicles.Niva.Tests
{
    /// <summary>
    /// Сверка с Godot. golden/niva_golden.json и niva_rig.bin пишет tests/niva_damage_trace.tscn: настоящие damage.gd и effects.gd
    /// на настоящей модели niva_v2.glb получают ряд ударов, тиков и сбросов; после каждого шага записано всё, что они выставили.
    /// Два прогона: машина в нуле (масса 1210) и повёрнутая, сдвинутая (масса 1500).
    /// Допуски: числа 1e-6..1e-4 (float32 в GDScript и C#), цвет краски и число сдвинутых вершин строго.
    /// </summary>
    public static class GoldenTests
    {
        const double Tol = 1e-4;

        // ------------------------------------------------------------------ чтение

        static Vector3 V(JsonElement e, int at = 0) => new Vector3((float)e[at].GetDouble(), (float)e[at + 1].GetDouble(), (float)e[at + 2].GetDouble());

        /// <summary>Xf из 12 чисел трассы: столбцы x, y, z базиса и начало.</summary>
        static Xf X(JsonElement e) => new Xf(B(e, 0), V(e, 9));

        static Basis B(JsonElement e, int at = 0) => Basis.FromColumns(V(e, at), V(e, at + 3), V(e, at + 6));

        // ------------------------------------------------------------------ хост

        sealed class Part : INivaPart
        {
            public Xf Global;
            public bool Visible { get; set; } = true;
            public Xf GlobalTransform => Global;
        }

        sealed class PanelNode : IPanelPart
        {
            public Xf Global;
            public int Uploads;
            public bool Visible { get; set; } = true;
            public Xf GlobalTransform => Global;
            public void Upload(PanelSurface surface) { Uploads++; }
        }

        sealed class GlassNode : IGlassPart
        {
            public Xf Global; public Vector3 Center;
            public GlassLook Look;
            public bool Visible { get; set; } = true;
            public Xf GlobalTransform => Global;
            public Vector3 GlobalCenter => Global.Xform(Center);
            public void SetLook(GlassLook look) { Look = look; }
        }

        /// <summary>Бампер в Godot один узел и панель, и навесная деталь: провисает, скрывается и мнётся как одно целое.</summary>
        sealed class MovableNode : IMovablePart, IPanelPart
        {
            public Xf Parent; public Xf Local;
            public bool Visible { get; set; } = true;
            public Xf GlobalTransform => Parent * Local;
            public Xf LocalTransform { get => Local; set => Local = value; }
            public void Upload(PanelSurface surface) { }
        }

        sealed class HingeNode : IHingePart
        {
            public Xf Global; public Basis Basis0; public double Rx;
            public bool Visible { get; set; } = true;
            public Basis LocalBasis { get => Basis0; set => Basis0 = value; }
            public double RotationX => Rx;
            // Поворот около начала не двигает начало узла.
            public Xf GlobalTransform => new Xf(Global.Basis, Global.Origin);
        }

        sealed class MountPart : IMountPart
        {
            public string Name { get; set; }
            public Vector3 Position { get; set; }
        }

        sealed class Host : INivaHost, ISparkSink
        {
            public double Mass { get; set; }
            public Xf Shell;
            public Xf ShellGlobal => Shell;
            public int Debris, Freed, Shards, SparkCalls;
            public object SpawnDebris(string part, Xf world, Vector3 normal, double severity, double mass) { Debris++; return new object(); }
            public void FreeDebris(object handle) { Freed++; }
            public void SpawnGlassShards(Vector3 world) { Shards++; }
            public void SpawnSparks(Vector3 world, Vector3 normal, double intensity) { SparkCalls++; }
        }

        // ------------------------------------------------------------------ прогон

        public static void Run(TestContext t)
        {
            string dir = Path.Combine(AppContext.BaseDirectory, "golden");
            if (!File.Exists(Path.Combine(dir, "niva_golden.json"))) dir = "golden";
            if (!File.Exists(Path.Combine(dir, "niva_golden.json"))) { t.Check(false, "нет golden/niva_golden.json"); return; }
            byte[] bin = File.ReadAllBytes(Path.Combine(dir, "niva_rig.bin"));
            using (var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "niva_golden.json"))))
            {
                foreach (JsonElement run in doc.RootElement.GetProperty("runs").EnumerateArray())
                    RunOne(t, run, bin);
            }
        }

        static Vector3[] ReadVectors(byte[] bin, JsonElement blob)
        {
            int off = blob.GetProperty("offset").GetInt32(), len = blob.GetProperty("length").GetInt32();
            var r = new Vector3[len / 12];
            for (int i = 0; i < r.Length; i++)
                r[i] = new Vector3(BitConverter.ToSingle(bin, off + i * 12), BitConverter.ToSingle(bin, off + i * 12 + 4), BitConverter.ToSingle(bin, off + i * 12 + 8));
            return r;
        }

        static float[] ReadFloats(byte[] bin, JsonElement blob)
        {
            int off = blob.GetProperty("offset").GetInt32(), len = blob.GetProperty("length").GetInt32();
            var r = new float[len / 4];
            for (int i = 0; i < r.Length; i++) r[i] = BitConverter.ToSingle(bin, off + i * 4);
            return r;
        }

        static byte[] ReadBytes(byte[] bin, JsonElement blob)
        {
            int off = blob.GetProperty("offset").GetInt32(), len = blob.GetProperty("length").GetInt32();
            var r = new byte[len];
            Array.Copy(bin, off, r, 0, len);
            return r;
        }

        sealed class World
        {
            public Host Host;
            public NivaRig Rig = new NivaRig();
                        public Dictionary<string, List<PanelSurface>> Surfaces = new Dictionary<string, List<PanelSurface>>();
            public Dictionary<string, GlassNode> Glass = new Dictionary<string, GlassNode>();
            public Dictionary<string, MovableNode> Movables = new Dictionary<string, MovableNode>();
            public Dictionary<string, HingeNode> Hinges = new Dictionary<string, HingeNode>();
            public Dictionary<string, Part> Lenses = new Dictionary<string, Part>();
            public MountSet Mounts = new MountSet();
            public List<MountPart[]> MountParts = new List<MountPart[]>();
            public NivaDamage Damage;
            public NivaEffects Effects;
        }

        static World Build(TestContext t, string label, JsonElement run, byte[] bin)
        {
            var w = new World { Host = new Host { Mass = run.GetProperty("mass").GetDouble(), Shell = X(run.GetProperty("shell_xf")) } };
            Xf shellInverse = w.Host.Shell.AffineInverse();
            var bindSurfaces = new Dictionary<string, List<DamageMount.BindSurface>>();
            foreach (JsonElement d in run.GetProperty("detach").EnumerateArray())
            {
                string name = d.GetProperty("name").GetString();
                Xf local = X(d.GetProperty("local"));
                var node = new MovableNode { Local = local, Parent = X(d.GetProperty("xf")) * local.AffineInverse() };
                w.Movables[name] = node; w.Rig.Movables[name] = node;
            }
            foreach (JsonElement p in run.GetProperty("panels").EnumerateArray())
            {
                string name = p.GetProperty("name").GetString();
                IPanelPart node = w.Movables.TryGetValue(name, out MovableNode shared) ? (IPanelPart)shared : new PanelNode { Global = X(p.GetProperty("xf")) };
                JsonElement ab = p.GetProperty("aabb");
                var setup = new PanelSetup { Name = name, Part = node, Bounds = new Aabb(V(ab, 0), V(ab, 3)) };
                var bs = new List<DamageMount.BindSurface>();
                foreach (JsonElement s in p.GetProperty("surfaces").EnumerateArray())
                {
                    int stride = s.GetProperty("stride").GetInt32(), off = s.GetProperty("color_offset").GetInt32(), n = s.GetProperty("count").GetInt32();
                    Vector3[] rest = ReadVectors(bin, s.GetProperty("rest"));
                    byte[] colors = ReadBytes(bin, s.GetProperty("colors"));
                    var attributes = new byte[n * stride];
                    for (int i = 0; i < n; i++)
                        for (int c = 0; c < 4; c++) attributes[i * stride + off + c] = colors[i * 4 + c];
                    string material = s.GetProperty("material").GetString();
                    int index = s.GetProperty("index").GetInt32();
                    PanelSurface surf = PanelSurface.Build(name, index, material, rest, attributes, stride, off, shellInverse * X(p.GetProperty("xf")));
                    t.Check(surf != null, label + " " + name + "#" + index + " металл");
                    if (surf == null) continue;
                    float[] gw = ReadFloats(bin, s.GetProperty("front_weights"));
                    bool weightsOk = (gw.Length == 0) == (surf.FrontWeights == null);
                    if (weightsOk && gw.Length > 0)
                        for (int i = 0; i < gw.Length; i++)
                            if (Math.Abs(gw[i] - surf.FrontWeights[i]) > 1e-6) { weightsOk = false; break; }
                    t.Check(weightsOk, label + " " + name + "#" + index + " веса носа совпали с Godot");
                    setup.Surfaces.Add(surf);
                    bs.Add(new DamageMount.BindSurface { Index = index, Material = material, Vertices = rest });
                }
                t.Check(Math.Abs(p.GetProperty("max_disp").GetDouble() - (name == "ShellFrame" || name.EndsWith("Bumper") ? 0.43 : 0.29)) < 1e-12, label + " " + name + " предел смещения");
                w.Rig.Panels.Add(setup);
                                w.Surfaces[name] = setup.Surfaces;
                bindSurfaces[name] = bs;
            }
            foreach (JsonElement g in run.GetProperty("glass").EnumerateArray())
            {
                var node = new GlassNode { Global = X(g.GetProperty("xf")), Center = V(g.GetProperty("center")) };
                string name = g.GetProperty("name").GetString();
                w.Glass[name] = node; w.Rig.Glass[name] = node;
            }
            foreach (JsonElement h in run.GetProperty("hinges").EnumerateArray())
            {
                string name = h.GetProperty("name").GetString();
                var node = new HingeNode { Global = X(h.GetProperty("xf")), Basis0 = B(h.GetProperty("basis")) };
                w.Hinges[name] = node; w.Rig.Hinges[name] = node;
            }
            foreach (JsonElement l in run.GetProperty("lenses").EnumerateArray())
            {
                string name = l.GetProperty("name").GetString();
                var node = new Part { Global = new Xf(Basis.Identity, V(l.GetProperty("pos"))) };
                w.Lenses[name] = node; w.Rig.Lenses[name] = node;
            }

            // Крепления: привязку считаем сами и сверяем с тем, что насчитал Godot.
            JsonElement anchors = run.GetProperty("anchors");
            int mi = 0;
            foreach (JsonElement m in run.GetProperty("mounts").EnumerateArray())
            {
                var parts = new List<MountPart>();
                foreach (JsonElement pp in m.GetProperty("parts").EnumerateArray())
                    parts.Add(new MountPart { Name = pp.GetProperty("name").GetString(), Position = V(pp.GetProperty("pos")) });
                string panel = m.GetProperty("panel").GetString();
                DamageMount mount = DamageMount.Bind(panel, V(anchors[mi]), bindSurfaces[panel], parts.ToArray(), B(m.GetProperty("panel_to_parent")));
                t.Check(mount != null, label + " крепление " + mi + " создано");
                if (mount != null)
                {
                    t.Check(mount.Surface == m.GetProperty("surface").GetInt32(), label + " крепление " + mi + " поверхность");
                    int[] gi = ToInts(m.GetProperty("indices"));
                    t.Check(SameInts(gi, mount.Indices), label + " крепление " + mi + " индексы вершин");
                    JsonElement gwts = m.GetProperty("weights");
                    bool ok = gwts.GetArrayLength() == mount.Weights.Length;
                    for (int i = 0; ok && i < mount.Weights.Length; i++) ok = Math.Abs(gwts[i].GetDouble() - mount.Weights[i]) < 1e-6;
                    t.Check(ok, label + " крепление " + mi + " веса");
                    w.Mounts.Add(mount);
                    w.MountParts.Add(parts.ToArray());
                }
                mi++;
            }

            w.Damage = new NivaDamage(w.Host, w.Mounts);
            w.Damage.Setup(w.Rig);
            w.Effects = new NivaEffects(w.Host, w.Host);
            w.Effects.Setup();
            return w;
        }

        static int[] ToInts(JsonElement e)
        {
            var r = new int[e.GetArrayLength()];
            for (int i = 0; i < r.Length; i++) r[i] = e[i].GetInt32();
            return r;
        }

        static bool SameInts(int[] a, int[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        static void RunOne(TestContext t, JsonElement run, byte[] bin)
        {
            string label = "golden[" + run.GetProperty("label").GetString() + "]";
            World w = Build(t, label, run, bin);
            t.Check(w.Damage.Enabled, label + " повреждения включены");
            var events = new List<string>();
            w.Damage.GlassStateChanged += (n, a, b, p) => events.Add("glass|" + n + "|" + (int)a + "|" + (int)b + "|" + Fmt(G.FromContract(p)));
            w.Damage.PartVisualChanged += (n, d) => events.Add("part|" + n + "|" + d);

            int stepNo = 0;
            foreach (JsonElement step in run.GetProperty("steps").EnumerateArray())
            {
                string op = step.GetProperty("op").GetString();
                string at = label + " шаг " + stepNo + " " + op;
                events.Clear();
                switch (op)
                {
                    case "hit":
                    {
                        Vector3 p = V(step.GetProperty("p")), n = V(step.GetProperty("n"));
                        double impulse = step.GetProperty("impulse").GetDouble(), slide = step.GetProperty("slide").GetDouble();
                        ImpactResult r = w.Damage.ApplyImpact(p, n, impulse, slide);
                        JsonElement gr = step.GetProperty("result");
                        t.Check(r.DeformedMeshes == gr.GetProperty("deformed_meshes").GetInt32(), at + " сколько панелей помято: " + r.DeformedMeshes + " против " + gr.GetProperty("deformed_meshes").GetInt32());
                        t.Near(r.MaxDent, gr.GetProperty("max_dent").GetDouble(), Tol, at + " глубина вмятины");
                        t.Check(r.GlassChanges == gr.GetProperty("glass_changes").GetInt32(), at + " сколько стёкол сменили состояние");
                        t.Check(SameStrings(r.Detached, gr.GetProperty("detached")), at + " что оторвалось");
                        t.Near(r.TotalDamage, gr.GetProperty("total_damage").GetDouble(), 1e-9, at + " общий износ");
                        NivaEffects.ImpactInfo info = w.Effects.OnImpact(p, n, impulse, slide);
                        JsonElement fi = step.GetProperty("fx_info");
                        t.Near(info.EngineDamage, fi.GetProperty("engine_damage").GetDouble(), 1e-9, at + " износ мотора");
                        t.Check(info.Sparks == fi.GetProperty("sparks").GetBoolean(), at + " искры");
                        break;
                    }
                    case "tick":
                    {
                        int n = step.GetProperty("n").GetInt32();
                        double dt = step.GetProperty("dt").GetDouble(), speed = step.GetProperty("speed").GetDouble();
                        for (int i = 0; i < n; i++) { w.Damage.Update(dt, speed); w.Effects.Update(dt, speed); }
                        break;
                    }
                    case "tailgate_x":
                        // node.rotation.x = x: у крышки исходный базис единичный, поворот становится самим базисом.
                        w.Hinges["Tailgate"].Rx = step.GetProperty("x").GetDouble();
                        w.Hinges["Tailgate"].Basis0 = Basis.Axis(new Vector3(1, 0, 0), step.GetProperty("x").GetDouble());
                        break;
                    case "reset":
                        w.Damage.ResetDamage();
                        w.Effects.Reset();
                        break;
                    case "bottomed":
                        w.Effects.OnBottomed(V(step.GetProperty("p")), step.GetProperty("speed").GetDouble());
                        break;
                }
                // События (signals) выпускаются только ударом; тик и сброс их не дают.
                var expected = new List<string>();
                foreach (JsonElement ev in step.GetProperty("events").EnumerateArray())
                {
                    string kind = ev[0].GetString();
                    if (kind == "glass") expected.Add("glass|" + ev[1].GetString() + "|" + ev[2].GetInt32() + "|" + ev[3].GetInt32() + "|" + Fmt(V(ev[4])));
                    else expected.Add("part|" + ev[1].GetString() + "|" + ev[2].GetBoolean());
                }
                t.Check(events.Count == expected.Count, at + " число сигналов " + events.Count + " против " + expected.Count);
                for (int i = 0; i < Math.Min(events.Count, expected.Count); i++)
                    t.Check(SameEvent(events[i], expected[i]), at + " сигнал " + events[i] + " против " + expected[i]);
                CompareSnap(t, at, w, step.GetProperty("snap"));
                stepNo++;
            }
            t.Check(w.Host.Debris > 0 && w.Host.Shards > 0, label + " обломки и осколки запрошены у хоста (" + w.Host.Debris + ", " + w.Host.Shards + ")");
        }

        static string Fmt(Vector3 v) => v.X.ToString("F3") + "," + v.Y.ToString("F3") + "," + v.Z.ToString("F3");

        static bool SameEvent(string a, string b)
        {
            string[] x = a.Split('|'), y = b.Split('|');
            if (x.Length != y.Length) return false;
            for (int i = 0; i < x.Length; i++)
            {
                if (x[i] == y[i]) continue;
                if (i == x.Length - 1 && x[0] == "glass")
                {
                    // Точка: допуск 2e-3 на каждой координате.
                    string[] p = x[i].Split(','), q = y[i].Split(',');
                    for (int k = 0; k < 3; k++)
                        if (Math.Abs(double.Parse(p[k], System.Globalization.CultureInfo.InvariantCulture) - double.Parse(q[k], System.Globalization.CultureInfo.InvariantCulture)) > 2e-3) return false;
                    continue;
                }
                return false;
            }
            return true;
        }

        static bool SameStrings(List<string> a, JsonElement b)
        {
            if (a.Count != b.GetArrayLength()) return false;
            for (int i = 0; i < a.Count; i++) if (a[i] != b[i].GetString()) return false;
            return true;
        }

        static void NearV(TestContext t, string at, Vector3 a, Vector3 e, double tol)
        {
            t.Check(Math.Abs(a.X - e.X) <= tol && Math.Abs(a.Y - e.Y) <= tol && Math.Abs(a.Z - e.Z) <= tol, at + " " + a + " против " + e);
        }

        static void NearXf(TestContext t, string at, Xf a, Xf e, double tol)
        {
            NearV(t, at + " x", a.Basis.ColX, e.Basis.ColX, tol);
            NearV(t, at + " y", a.Basis.ColY, e.Basis.ColY, tol);
            NearV(t, at + " z", a.Basis.ColZ, e.Basis.ColZ, tol);
            NearV(t, at + " o", a.Origin, e.Origin, tol);
        }

        static void CompareSnap(TestContext t, string at, World w, JsonElement snap)
        {
            JsonElement st = snap.GetProperty("state");
            NivaDamage.State s = w.Damage.GetState();
            t.Near(s.TotalDamage, st.GetProperty("total_damage").GetDouble(), 1e-9, at + " состояние: износ");
            t.Check(s.Impacts == st.GetProperty("impacts").GetInt32(), at + " состояние: ударов");
            t.Check(s.GlassCracked == st.GetProperty("glass_cracked").GetInt32() && s.GlassShattered == st.GetProperty("glass_shattered").GetInt32(), at + " состояние: стёкла");
            t.Check(SameStrings(s.Detached, st.GetProperty("detached")), at + " состояние: оторвано");

            foreach (JsonProperty g in snap.GetProperty("glass").EnumerateObject())
            {
                GlassNode node = w.Glass[g.Name];
                t.Check((int)w.Damage.GlassStateOf(g.Name) == g.Value[0].GetInt32(), at + " стекло " + g.Name + " состояние");
                t.Near(w.Damage.GlassHp(g.Name), g.Value[1].GetDouble(), 1e-6, at + " стекло " + g.Name + " прочность");
                t.Check(node.Visible == g.Value[2].GetBoolean(), at + " стекло " + g.Name + " видимость");
                t.Check((int)node.Look == g.Value[3].GetInt32(), at + " стекло " + g.Name + " материал");
            }
            foreach (JsonProperty d in snap.GetProperty("detach").EnumerateObject())
            {
                MovableNode node = w.Movables[d.Name];
                t.Near(w.Damage.DetachHp(d.Name), d.Value[0].GetDouble(), 1e-6, at + " деталь " + d.Name + " прочность");
                t.Check(w.Damage.IsDetached(d.Name) == d.Value[1].GetBoolean(), at + " деталь " + d.Name + " оторвана");
                t.Check(node.Visible == d.Value[2].GetBoolean(), at + " деталь " + d.Name + " видимость");
                NearXf(t, at + " деталь " + d.Name + " перекос", node.Local, X(d.Value[3]), 2e-5);
            }
            foreach (JsonProperty h in snap.GetProperty("hinges").EnumerateObject())
            {
                t.Near(w.Damage.HingeDamage(h.Name), h.Value[0].GetDouble(), 1e-6, at + " петля " + h.Name + " износ");
                Basis b = w.Hinges[h.Name].Basis0;
                Basis e = B(h.Value[1]);
                NearV(t, at + " петля " + h.Name + " x", b.ColX, e.ColX, 2e-5);
                NearV(t, at + " петля " + h.Name + " y", b.ColY, e.ColY, 2e-5);
                NearV(t, at + " петля " + h.Name + " z", b.ColZ, e.ColZ, 2e-5);
            }
            foreach (JsonProperty l in snap.GetProperty("lenses").EnumerateObject())
            {
                t.Near(w.Damage.LensHp(l.Name), l.Value[0].GetDouble(), 1e-6, at + " линза " + l.Name + " прочность");
                t.Check(w.Damage.LensBroken(l.Name) == l.Value[1].GetBoolean(), at + " линза " + l.Name + " разбита");
                t.Check(w.Lenses[l.Name].Visible == l.Value[2].GetBoolean(), at + " линза " + l.Name + " видимость");
            }
            if (snap.TryGetProperty("panels", out JsonElement panels))
            {
                foreach (JsonProperty p in panels.EnumerateObject())
                {
                    List<PanelSurface> surfaces = w.Surfaces[p.Name];
                    int k = 0;
                    foreach (JsonElement sf in p.Value.EnumerateArray())
                    {
                        PanelSurface surf = surfaces[k++];
                        string pt = at + " панель " + p.Name + "#" + surf.Index;
                        t.Check(surf.Index == sf.GetProperty("index").GetInt32(), pt + " индекс");
                        int changed = 0;
                        Vector3 sum = Vector3.Zero;
                        for (int i = 0; i < surf.Vertices.Length; i++)
                        {
                            sum += surf.Vertices[i];
                            if (G.Distance(surf.Vertices[i], surf.Rest[i]) > 0f) changed++;
                        }
                        t.Check(changed == sf.GetProperty("changed").GetInt32(), pt + " сдвинуто вершин " + changed + " против " + sf.GetProperty("changed").GetInt32());
                        NearV(t, pt + " сумма вершин", sum, V(sf.GetProperty("sum")), 2e-3);
                        foreach (JsonElement top in sf.GetProperty("top").EnumerateArray())
                            NearV(t, pt + " вершина " + top[0].GetInt32(), surf.Vertices[top[0].GetInt32()], V(top, 1), 1e-5);
                        long colsum = 0, hash = 0;
                        for (int i = 0; i < surf.Vertices.Length; i++)
                            for (int c = 0; c < 3; c++)
                            {
                                int bv = surf.Attributes[i * surf.Stride + surf.ColorOffset + c];
                                colsum += bv;
                                hash = (hash * 31 + bv) % 1000000007;
                            }
                        t.Check(colsum == sf.GetProperty("colsum").GetInt64(), pt + " сумма цвета " + colsum + " против " + sf.GetProperty("colsum").GetInt64());
                        t.Check(hash == sf.GetProperty("colhash").GetInt64(), pt + " цвет побайтно");
                    }
                }
            }
            JsonElement mt = snap.GetProperty("mounts");
            for (int i = 0; i < w.MountParts.Count; i++)
                for (int j = 0; j < w.MountParts[i].Length; j++)
                    NearV(t, at + " крепление " + i + "/" + j, w.MountParts[i][j].Position, V(mt[i][j]), 2e-5);
            JsonElement fx = snap.GetProperty("fx");
            t.Near(w.Effects.EngineDamage, fx.GetProperty("engine_damage").GetDouble(), 1e-9, at + " эффекты: износ мотора");
            t.Check(w.Effects.SmokeEmitting == fx.GetProperty("smoke_active").GetBoolean(), at + " эффекты: дым");
            t.Check(w.Effects.SparkBursts == fx.GetProperty("spark_bursts").GetInt32(), at + " эффекты: искры");
            t.Check(w.Effects.SmokeAmount == fx.GetProperty("smoke_amount").GetInt32(), at + " эффекты: частиц");
            NearV(t, at + " эффекты: направление дыма", w.Effects.SmokeDirection, V(fx.GetProperty("smoke_dir")), 1e-6);
            JsonElement col = fx.GetProperty("smoke_color");
            for (int c = 0; c < 4; c++) t.Near(w.Effects.SmokeColor[c], col[c].GetDouble(), 1e-6, at + " эффекты: цвет дыма " + c);
        }
    }
}
