// Импортёр мира Kvartal (U-01b): читает выгрузку Godot v2 (docs/unity/export-format.md) и собирает префаб мира.
// Вся логика разбора и перевода данных — в Kvartal.World (чистый C#, под dotnet-тестами); здесь только вызовы Unity.
// НЕ ПРОВЕРЕНО в Unity: в облаке редактор не запускается, код ни разу не компилировался Unity.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Kvartal.World.Runtime;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Kvartal.World.Editor
{
    [Serializable]
    public sealed class WorldImportOptions
    {
        public string exportDir = "";                    // папка с world.json (результат export_world.gd)
        public string repoRoot = "";                     // корень репозитория: оттуда берутся res://-текстуры
        public string outDir = "Assets/Generated/World"; // куда писать меши, материалы, префаб
        public float lightEnergyScale = 1f;              // Godot energy → intensity URP (подбирается сверкой U-03)
        public string scope = "";                        // "" — всё, district или school — только эта область
        public bool createColliders = true;
        public bool createLights = true;
        public bool instantiateInScene = true;
    }

    public sealed class WorldImportReport
    {
        public int Meshes, Materials, Textures, Nodes, Groups, Bodies, Colliders, Lights, Markers, Labels;
        public List<string> Notes = new List<string>();
        public override string ToString()
        {
            return "Мир импортирован: мешей " + Meshes + ", материалов " + Materials + ", текстур " + Textures + ", узлов " + Nodes +
                   " (из них MultiMesh " + Groups + "), тел " + Bodies + ", коллайдеров " + Colliders + ", света " + Lights +
                   ", маркеров " + Markers + ", надписей " + Labels + ", замечаний " + Notes.Count;
        }
    }

    public static class WorldImporter
    {
        [MenuItem("Kvartal/Мир/Импортировать выгрузку мира…")]
        static void OpenWindow() { EditorWindow.GetWindow<WorldImportWindow>("Импорт мира").Show(); }

        /// <summary>Пакетный запуск: Unity -batchmode -quit -projectPath unity/Kvartal01 -executeMethod Kvartal.World.Editor.WorldImporter.ImportFromCommandLine -world-export ПАПКА [-repo-root КОРЕНЬ] [-world-scope district|school]</summary>
        public static void ImportFromCommandLine()
        {
            var o = new WorldImportOptions { exportDir = Arg("-world-export"), repoRoot = Arg("-repo-root") ?? DefaultRepoRoot(), scope = Arg("-world-scope") ?? "", instantiateInScene = false };
            if (string.IsNullOrEmpty(o.exportDir)) { Debug.LogError("[world] нужен -world-export ПАПКА"); EditorApplication.Exit(2); return; }
            try { Debug.Log("[world] " + Import(o)); }
            catch (Exception e) { Debug.LogError("[world] " + e); EditorApplication.Exit(1); }
        }

        static string Arg(string name)
        {
            string[] a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }

        /// <summary>Проект лежит в репозитории по пути unity/Kvartal01: корень репозитория — на два уровня выше проекта.</summary>
        public static string DefaultRepoRoot()
        {
            string project = Path.GetDirectoryName(Application.dataPath);
            return Path.GetFullPath(Path.Combine(project, "..", ".."));
        }

        public static WorldImportReport Import(WorldImportOptions o)
        {
            var pkg = WorldPackage.Open(o.exportDir);
            var errors = pkg.Validate();
            if (errors.Count > 0) throw new InvalidDataException("Выгрузка не прошла проверку:\n" + string.Join("\n", errors.ToArray()));
            var report = new WorldImportReport();
            var ctx = new Ctx { O = o, Pkg = pkg, Doc = pkg.Doc, R = report };
            EnsureFolder(o.outDir);
            foreach (string sub in new[] { "Meshes", "Materials", "Textures", "Collision" }) EnsureFolder(o.outDir + "/" + sub);
            PlanMaterials(ctx);
            try
            {
                AssetDatabase.StartAssetEditing();
                ImportTextures(ctx);
            }
            finally { AssetDatabase.StopAssetEditing(); }
            AssetDatabase.Refresh();
            ConfigureTextures(ctx);
            BuildMaterials(ctx);
            BuildMeshes(ctx);
            GameObject root = BuildScene(ctx);
            string prefabPath = o.outDir + "/KvartalWorld" + (o.scope == "" ? "" : "_" + o.scope) + ".prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            if (o.instantiateInScene) { var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab); Undo.RegisterCreatedObjectUndo(inst, "Импорт мира"); }
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(Application.dataPath), o.outDir, "import-report.txt"),
                report + "\n\n" + string.Join("\n", report.Notes.ToArray()) + "\n", Encoding.UTF8);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return report;
        }

        sealed class Ctx
        {
            public WorldImportOptions O; public WorldPackage Pkg; public WorldDoc Doc; public WorldImportReport R;
            public Dictionary<string, string> TexPaths = new Dictionary<string, string>();     // ссылка из выгрузки → путь ассета
            public HashSet<string> NormalTex = new HashSet<string>(), AlphaTransp = new HashSet<string>();
            public Dictionary<string, Texture2D> Tex = new Dictionary<string, Texture2D>();
            public MaterialPlan[] Plans;
            public Material[] Mats;
            public Mesh[] Meshes;
            public Material Fallback;
        }

        // ---------------------------------------------------------------- текстуры

        static void ImportTextures(Ctx c)
        {
            for (int i = 0; i < c.Doc.Materials.Length; i++)
            {
                var m = c.Doc.Materials[i];
                var plan = c.Plans[i];
                if (plan.Kind == MatKind.Custom)
                {
                    // Текстуры шейдеров квартала несут данные в альфе (шероховатость): прозрачность из альфы не делаем.
                    foreach (var sp in plan.ShaderParams)
                        if (sp.Kind == ParamKind.Texture || sp.Kind == ParamKind.NormalTexture) Want(c, sp.Texture, sp.Kind == ParamKind.NormalTexture, false);
                    continue;
                }
                if (m.Type != "standard") continue;
                Want(c, m.AlbedoTex, false, m.Transparency != 0); Want(c, m.NormalTex, true, false);
                Want(c, m.EmissionTex, false, false);
            }
            foreach (var kv in new List<KeyValuePair<string, string>>(c.TexPaths))
            {
                string src = kv.Key;
                string dst = kv.Value;
                string dstFull = Path.Combine(Path.GetDirectoryName(Application.dataPath), dst);
                Directory.CreateDirectory(Path.GetDirectoryName(dstFull));
                if (src.StartsWith("res://"))
                {
                    string from = Path.Combine(c.O.repoRoot, src.Substring(6));
                    if (!File.Exists(from)) { c.R.Notes.Add("нет файла текстуры " + src + " (проверь repoRoot)"); c.TexPaths.Remove(src); continue; }
                    File.Copy(from, dstFull, true);
                }
                else if (src.StartsWith("embedded:"))
                    File.WriteAllBytes(dstFull, c.Pkg.ReadFile(src.Substring(9)));
                else if (src.StartsWith("gradient:"))
                    File.WriteAllBytes(dstFull, BakeGradientPng(c.Doc.Gradients[int.Parse(src.Substring(9))]));
            }
        }

        static void Want(Ctx c, string tex, bool normal, bool alpha)
        {
            if (string.IsNullOrEmpty(tex)) return;
            if (!c.TexPaths.ContainsKey(tex)) c.TexPaths[tex] = TexAssetPath(c, tex);
            if (normal) c.NormalTex.Add(tex);
            if (alpha) c.AlphaTransp.Add(tex);
        }

        static string TexAssetPath(Ctx c, string tex)
        {
            string name;
            if (tex.StartsWith("res://")) name = "Godot/" + tex.Substring(6);
            else if (tex.StartsWith("embedded:")) name = "Embedded/" + Path.GetFileName(tex.Substring(9));
            else name = "Gradients/" + tex.Replace(':', '_') + ".png";
            return c.O.outDir + "/Textures/" + name;
        }

        static byte[] BakeGradientPng(GradientRec g)
        {
            float[] px = GradientBaker.Bake(g);
            var t = new Texture2D(g.Width, g.Height, TextureFormat.RGBA32, false);
            var cols = new Color[g.Width * g.Height];
            for (int y = 0; y < g.Height; y++)                       // строки Godot идут сверху вниз, у Texture2D — снизу вверх
                for (int x = 0; x < g.Width; x++)
                {
                    int s = (y * g.Width + x) * 4, d = (g.Height - 1 - y) * g.Width + x;
                    cols[d] = new Color(px[s], px[s + 1], px[s + 2], px[s + 3]);
                }
            t.SetPixels(cols);
            byte[] png = t.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(t);
            return png;
        }

        static void ConfigureTextures(Ctx c)
        {
            foreach (var kv in c.TexPaths)
            {
                AssetDatabase.ImportAsset(kv.Value, ImportAssetOptions.ForceSynchronousImport);
                var imp = AssetImporter.GetAtPath(kv.Value) as TextureImporter;
                if (imp == null) continue;
                bool normal = c.NormalTex.Contains(kv.Key);
                imp.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                imp.sRGBTexture = !normal;
                imp.mipmapEnabled = true;
                imp.alphaIsTransparency = c.AlphaTransp.Contains(kv.Key);
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.filterMode = FilterMode.Trilinear;
                imp.anisoLevel = 8;
                imp.SaveAndReimport();
                c.Tex[kv.Key] = AssetDatabase.LoadAssetAtPath<Texture2D>(kv.Value);
                c.R.Textures++;
            }
        }

        // ---------------------------------------------------------------- материалы

        static void PlanMaterials(Ctx c)
        {
            c.Plans = new MaterialPlan[c.Doc.Materials.Length];
            for (int i = 0; i < c.Plans.Length; i++) c.Plans[i] = MaterialMapper.Plan(c.Doc.Materials[i]);
        }

        static void BuildMaterials(Ctx c)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit"), unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (lit == null) { lit = Shader.Find("Standard"); c.R.Notes.Add("URP/Lit не найден (URP не подключён?), взят Standard"); }
            if (unlit == null) unlit = Shader.Find("Unlit/Texture");
            c.Mats = new Material[c.Doc.Materials.Length];
            for (int i = 0; i < c.Mats.Length; i++)
            {
                var p = c.Plans[i];
                Shader custom = p.Kind == MatKind.Custom ? Shader.Find(p.UnityShader) : null;
                if (p.Kind == MatKind.Custom && custom == null) c.R.Notes.Add("материал " + p.Name + ": шейдер " + p.UnityShader + " не найден (Assets/Kvartal/Shaders/Env), заглушка");
                var m = new Material(custom != null ? custom : p.Kind == MatKind.Unlit ? unlit : lit) { name = p.Name, enableInstancing = true };
                if (custom != null)
                {
                    ApplyShaderParams(c, m, p);
                    foreach (string n in p.Notes) c.R.Notes.Add("материал " + p.Name + ": " + n);
                    AssetDatabase.CreateAsset(m, c.O.outDir + "/Materials/" + SafeName(p.Name) + ".mat");
                    c.Mats[i] = m;
                    c.R.Materials++;
                    continue;
                }
                var col = new Color(p.BaseColor[0], p.BaseColor[1], p.BaseColor[2], p.BaseColor[3]);
                SetColorIf(m, "_BaseColor", col); SetColorIf(m, "_Color", col);
                SetFloatIf(m, "_Smoothness", p.Smoothness); SetFloatIf(m, "_Glossiness", p.Smoothness);
                SetFloatIf(m, "_Metallic", p.Metallic);
                Texture2D t;
                if (!string.IsNullOrEmpty(p.AlbedoTex) && c.Tex.TryGetValue(p.AlbedoTex, out t))
                {
                    SetTexIf(m, "_BaseMap", t); SetTexIf(m, "_MainTex", t);
                }
                foreach (string prop in new[] { "_BaseMap", "_MainTex" })
                    if (m.HasProperty(prop)) { m.SetTextureScale(prop, new Vector2(p.TilingX, p.TilingY)); m.SetTextureOffset(prop, new Vector2(p.OffsetX, p.OffsetY)); }
                if (!string.IsNullOrEmpty(p.NormalTex) && c.Tex.TryGetValue(p.NormalTex, out t) && m.HasProperty("_BumpMap"))
                { m.SetTexture("_BumpMap", t); m.EnableKeyword("_NORMALMAP"); }
                if (p.EmissionOn)
                {
                    m.EnableKeyword("_EMISSION");
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
                    SetColorIf(m, "_EmissionColor", new Color(p.EmissionColor[0], p.EmissionColor[1], p.EmissionColor[2], 1));
                    if (!string.IsNullOrEmpty(p.EmissionTex) && c.Tex.TryGetValue(p.EmissionTex, out t)) SetTexIf(m, "_EmissionMap", t);
                }
                SetFloatIf(m, "_Cull", p.Cull);
                if (p.Surface == SurfaceMode.AlphaBlend)
                {
                    SetFloatIf(m, "_Surface", 1); SetFloatIf(m, "_Blend", 0);
                    SetFloatIf(m, "_SrcBlend", (float)BlendMode.SrcAlpha); SetFloatIf(m, "_DstBlend", (float)BlendMode.OneMinusSrcAlpha); SetFloatIf(m, "_ZWrite", 0);
                    m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    m.SetOverrideTag("RenderType", "Transparent");
                    m.renderQueue = (int)RenderQueue.Transparent;
                }
                else if (p.Surface == SurfaceMode.AlphaClip)
                {
                    SetFloatIf(m, "_AlphaClip", 1); SetFloatIf(m, "_Cutoff", 0.5f);
                    m.EnableKeyword("_ALPHATEST_ON");
                    m.renderQueue = (int)RenderQueue.AlphaTest;
                }
                foreach (string n in p.Notes) c.R.Notes.Add("материал " + p.Name + ": " + n);
                AssetDatabase.CreateAsset(m, c.O.outDir + "/Materials/" + SafeName(p.Name) + ".mat");
                c.Mats[i] = m;
                c.R.Materials++;
            }
            c.Fallback = new Material(lit) { name = "mat_fallback" };
            SetColorIf(c.Fallback, "_BaseColor", new Color(0.8f, 0.8f, 0.8f, 1));
            AssetDatabase.CreateAsset(c.Fallback, c.O.outDir + "/Materials/mat_fallback.mat");
        }

        static void ApplyShaderParams(Ctx c, Material m, MaterialPlan p)
        {
            foreach (var sp in p.ShaderParams)
            {
                if (!m.HasProperty(sp.Property)) { c.R.Notes.Add("материал " + p.Name + ": у шейдера нет свойства " + sp.Property); continue; }
                switch (sp.Kind)
                {
                    case ParamKind.Float: m.SetFloat(sp.Property, sp.Float); break;
                    // Color: Material.SetColor переводит значения в линейное пространство, как source_color в Godot.
                    case ParamKind.Color: m.SetColor(sp.Property, new Color(sp.Vector[0], sp.Vector[1], sp.Vector[2], sp.Vector[3])); break;
                    case ParamKind.Vector: m.SetVector(sp.Property, new Vector4(sp.Vector[0], sp.Vector[1], sp.Vector[2], sp.Vector[3])); break;
                    default:
                        Texture2D t;
                        if (c.Tex.TryGetValue(sp.Texture, out t)) m.SetTexture(sp.Property, t);
                        else c.R.Notes.Add("материал " + p.Name + ": текстура " + sp.Texture + " не загружена");
                        break;
                }
            }
            if (p.RenderPriority != 0) m.renderQueue = m.renderQueue + p.RenderPriority;
        }

        static void SetColorIf(Material m, string prop, Color v) { if (m.HasProperty(prop)) m.SetColor(prop, v); }
        static void SetFloatIf(Material m, string prop, float v) { if (m.HasProperty(prop)) m.SetFloat(prop, v); }
        static void SetTexIf(Material m, string prop, Texture t) { if (m.HasProperty(prop)) m.SetTexture(prop, t); }

        // ---------------------------------------------------------------- меши

        static void BuildMeshes(Ctx c)
        {
            c.Meshes = new Mesh[c.Doc.Meshes.Length];
            var used = new HashSet<int>();
            foreach (var n in c.Doc.Nodes) if (InScope(c, n.Scope)) used.Add(n.Mesh);
            foreach (var b in c.Doc.Bodies) if (InScope(c, b.Scope)) foreach (var s in b.Shapes) if (s.Type == "trimesh") used.Add(s.Mesh);
            foreach (int id in used)
            {
                var cm = c.Pkg.ReadMesh(id);
                var mesh = new Mesh { name = "mesh_" + id };
                int n = cm.VertexCount;
                mesh.indexFormat = n > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                mesh.SetVertices(ToV3(cm.Pos));
                mesh.SetNormals(ToV3(cm.Nrm));
                mesh.SetUVs(0, ToV2(cm.Uv));
                mesh.SetColors(ToColors(cm.Col));
                mesh.subMeshCount = cm.Sub.Length;
                for (int s = 0; s < cm.Sub.Length; s++) mesh.SetTriangles(cm.Sub[s], s, false);
                mesh.RecalculateBounds();
                mesh.RecalculateTangents();
                mesh.UploadMeshData(false);
                AssetDatabase.CreateAsset(mesh, c.O.outDir + "/Meshes/mesh_" + id + ".asset");
                c.Meshes[id] = mesh;
                c.R.Meshes++;
            }
            c.Pkg.DropCache();
        }

        static List<Vector3> ToV3(float[] a)
        {
            var l = new List<Vector3>(a.Length / 3);
            for (int i = 0; i < a.Length; i += 3) l.Add(new Vector3(a[i], a[i + 1], a[i + 2]));
            return l;
        }

        static List<Vector2> ToV2(float[] a)
        {
            var l = new List<Vector2>(a.Length / 2);
            for (int i = 0; i < a.Length; i += 2) l.Add(new Vector2(a[i], a[i + 1]));
            return l;
        }

        static List<Color> ToColors(float[] a)
        {
            var l = new List<Color>(a.Length / 4);
            for (int i = 0; i < a.Length; i += 4) l.Add(new Color(a[i], a[i + 1], a[i + 2], a[i + 3]));
            return l;
        }

        // ---------------------------------------------------------------- сцена

        static bool InScope(Ctx c, string scope) { return c.O.scope == "" || c.O.scope == scope; }

        static GameObject BuildScene(Ctx c)
        {
            var root = new GameObject("KvartalWorld" + (c.O.scope == "" ? "" : "_" + c.O.scope));
            var scopes = new Dictionary<string, Transform>();
            Func<string, Transform> scopeRoot = name =>
            {
                Transform t;
                if (!scopes.TryGetValue(name, out t)) { var g = new GameObject(name); g.transform.SetParent(root.transform, false); t = g.transform; scopes[name] = t; }
                return t;
            };

            foreach (var n in c.Doc.Nodes)
            {
                if (!InScope(c, n.Scope)) continue;
                var go = NewNode(scopeRoot(n.Scope), n.Path, n.Pose, true);
                Tag(go, n.Kind, n.Scope, n.Path, n.Groups, n.Meta, n.InstParams);
                var tag = go.GetComponent<WorldTag>();
                tag.visibleFrom = (float)n.VisBegin; tag.visibleTo = (float)n.VisEnd;
                var mats = NodeMaterials(c, n);
                if (n.Kind == "multimesh")
                {
                    var inst = c.Pkg.ReadInstances(n);
                    var g = go.AddComponent<InstancedMeshGroup>();
                    g.mesh = c.Meshes[n.Mesh]; g.materials = mats;
                    g.shadows = n.Shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
                    g.matrices = new Matrix4x4[inst.Count];
                    for (int i = 0; i < inst.Count; i++)
                    {
                        int o = i * 16;
                        g.matrices[i] = new Matrix4x4(
                            new Vector4(inst.Matrices[o], inst.Matrices[o + 1], inst.Matrices[o + 2], inst.Matrices[o + 3]),
                            new Vector4(inst.Matrices[o + 4], inst.Matrices[o + 5], inst.Matrices[o + 6], inst.Matrices[o + 7]),
                            new Vector4(inst.Matrices[o + 8], inst.Matrices[o + 9], inst.Matrices[o + 10], inst.Matrices[o + 11]),
                            new Vector4(inst.Matrices[o + 12], inst.Matrices[o + 13], inst.Matrices[o + 14], inst.Matrices[o + 15]));
                    }
                    if (inst.Colors.Length > 0) g.colors = ToV4(inst.Colors);
                    if (inst.Custom.Length > 0) g.custom = ToV4(inst.Custom);
                    g.enabled = n.Visible;
                    c.R.Groups++;
                }
                else
                {
                    if (n.InstParams.Count > 0) go.AddComponent<InstanceUniformApplier>();
                    go.AddComponent<MeshFilter>().sharedMesh = c.Meshes[n.Mesh];
                    var r = go.AddComponent<MeshRenderer>();
                    r.sharedMaterials = mats;
                    r.shadowCastingMode = n.Shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
                    r.enabled = n.Visible;
                }
                c.R.Nodes++;
            }

            if (c.O.createColliders)
                for (int bi = 0; bi < c.Doc.Bodies.Length; bi++)
                {
                    var b = c.Doc.Bodies[bi];
                    if (InScope(c, b.Scope)) BuildBody(c, scopeRoot(b.Scope), b, bi);
                }

            if (c.O.createLights)
                foreach (var l in c.Doc.Lights)
                {
                    if (!InScope(c, l.Scope)) continue;
                    var plan = LightMapper.Plan(l, c.O.lightEnergyScale);
                    var go = NewNode(scopeRoot(l.Scope), l.Path, plan.Pose);
                    Tag(go, "light", l.Scope, l.Path, l.Groups, l.Meta, null);
                    var lt = go.AddComponent<UnityEngine.Light>();
                    lt.type = plan.Type == UnityLightType.Point ? LightType.Point : plan.Type == UnityLightType.Spot ? LightType.Spot : LightType.Directional;
                    lt.color = new Color(plan.Color[0], plan.Color[1], plan.Color[2]);
                    lt.intensity = plan.Intensity;
                    if (plan.Type != UnityLightType.Directional) lt.range = plan.Range;
                    if (plan.Type == UnityLightType.Spot) lt.spotAngle = plan.SpotAngle;
                    lt.shadows = plan.Shadows ? LightShadows.Soft : LightShadows.None;
                    lt.enabled = plan.Enabled;
                    c.R.Lights++;
                }

            foreach (var m in c.Doc.Markers)
            {
                if (!InScope(c, m.Scope)) continue;
                var go = NewNode(scopeRoot(m.Scope), m.Path, m.Pose);
                Tag(go, "marker", m.Scope, m.Path, m.Groups, m.Meta, null);
                c.R.Markers++;
            }

            foreach (var l in c.Doc.Labels)
            {
                if (!InScope(c, l.Scope)) continue;
                var go = NewNode(scopeRoot(l.Scope), l.Path, l.Pose);
                Tag(go, "label", l.Scope, l.Path, new string[0], null, null);
                var tm = go.AddComponent<TextMesh>();
                tm.text = l.Text;
                tm.fontSize = 64;
                tm.characterSize = l.Font * l.Pixel / (64f * 0.1f);   // приблизительно: высота букв ≈ font_size × pixel_size метров
                tm.anchor = TextAnchor.MiddleCenter;
                tm.color = new Color(l.Color[0], l.Color[1], l.Color[2], l.Color[3]);
                var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (font != null) { tm.font = font; go.GetComponent<MeshRenderer>().sharedMaterial = font.material; }
                go.GetComponent<MeshRenderer>().enabled = l.Visible;
                c.R.Labels++;
            }

            c.R.Notes.Add("не импортируются (по спецификации строит Unity сам или другие задачи): FogVolume " + c.Doc.FogVolumes + ", частицы " + c.Doc.ParticleEffects + ", Environment " + c.Doc.Environments + " (U-21)");
            foreach (var kv in c.Doc.Unsupported) c.R.Notes.Add("выгрузка не содержит: " + kv.Key + " × " + MiniJson.Write(kv.Value));
            return root;
        }

        static Vector4[] ToV4(float[] a)
        {
            var r = new Vector4[a.Length / 4];
            for (int i = 0; i < r.Length; i++) r[i] = new Vector4(a[i * 4], a[i * 4 + 1], a[i * 4 + 2], a[i * 4 + 3]);
            return r;
        }

        static Material[] NodeMaterials(Ctx c, NodeRec n)
        {
            var mats = new Material[Math.Max(n.Mats.Length, c.Meshes[n.Mesh].subMeshCount)];
            for (int i = 0; i < mats.Length; i++)
            {
                int id = i < n.Mats.Length ? n.Mats[i] : -1;
                if (id < 0 && i < c.Doc.Meshes[n.Mesh].Mats.Length) id = c.Doc.Meshes[n.Mesh].Mats[i];
                mats[i] = id >= 0 && id < c.Mats.Length ? c.Mats[id] : c.Fallback;
            }
            return mats;
        }

        static GameObject NewNode(Transform parent, string path, Pose pose, bool withScale = false)
        {
            return NewNode(parent, path, withScale ? Conv.ToUnityTrs(pose) : Conv.ToUnityRigid(pose));
        }

        static GameObject NewNode(Transform parent, string path, Trs t)
        {
            int slash = path.LastIndexOf('/');
            var go = new GameObject(slash >= 0 ? path.Substring(slash + 1) : path);
            go.transform.SetParent(parent, false);
            Apply(go.transform, t);
            return go;
        }

        static void Apply(Transform tr, Trs t)
        {
            tr.localPosition = new Vector3(t.Px, t.Py, t.Pz);
            tr.localRotation = new Quaternion(t.Qx, t.Qy, t.Qz, t.Qw);
            tr.localScale = new Vector3(t.Sx, t.Sy, t.Sz);
        }

        static void Tag(GameObject go, string kind, string scope, string path, string[] groups, Dictionary<string, object> meta, Dictionary<string, object> instParams)
        {
            var t = go.AddComponent<WorldTag>();
            t.kind = kind; t.scope = scope; t.path = path; t.groups = groups ?? new string[0];
            Split(meta, out t.metaKeys, out t.metaValues);
            Split(instParams, out t.instanceParamKeys, out t.instanceParamValues);
        }

        static void Split(Dictionary<string, object> d, out string[] keys, out string[] values)
        {
            int n = d == null ? 0 : d.Count;
            keys = new string[n]; values = new string[n];
            if (d == null) return;
            int i = 0;
            foreach (var kv in d) { keys[i] = kv.Key; values[i] = MiniJson.Write(kv.Value); i++; }
        }

        // ---------------------------------------------------------------- физика

        static void BuildBody(Ctx c, Transform parent, BodyRec b, int index)
        {
            var go = NewNode(parent, b.Path, b.Pose);
            go.name = "Body_" + go.name;
            Tag(go, "body", b.Scope, b.Path, b.Groups, b.Meta, null);
            var tag = go.GetComponent<WorldTag>();
            tag.godotLayer = b.Layer; tag.godotMask = b.Mask;
            go.layer = Conv.UnityLayer(b.Layer);
            bool trigger = b.Type == "area";
            if (b.Type == "rigid" || b.Type == "animatable" || b.Type == "character")
            {
                var rb = go.AddComponent<Rigidbody>();
                rb.mass = b.Mass > 0 ? b.Mass : 1f;
                rb.isKinematic = b.Type != "rigid" || b.Frozen;
            }
            for (int si = 0; si < b.Shapes.Length; si++)
            {
                var plan = ColliderMapper.Plan(b.Shapes[si]);
                var sg = new GameObject("shape" + si);
                sg.transform.SetParent(go.transform, false);
                sg.layer = go.layer;
                Apply(sg.transform, plan.Local);
                Collider col;
                switch (plan.Kind)
                {
                    case ColliderKind.Box: { var bc = sg.AddComponent<BoxCollider>(); bc.size = new Vector3(plan.Size[0], plan.Size[1], plan.Size[2]); col = bc; break; }
                    case ColliderKind.Sphere: { var sc = sg.AddComponent<SphereCollider>(); sc.radius = plan.Radius; col = sc; break; }
                    case ColliderKind.Capsule: { var cc = sg.AddComponent<CapsuleCollider>(); cc.radius = plan.Radius; cc.height = plan.Height; cc.direction = 1; col = cc; break; }
                    case ColliderKind.ConvexMesh:
                    {
                        var mc = sg.AddComponent<MeshCollider>();
                        var m = new Mesh { name = "col_" + index + "_" + si };
                        m.SetVertices(ToV3(plan.Points));
                        m.SetTriangles(plan.Triangles, 0);
                        AssetDatabase.CreateAsset(m, c.O.outDir + "/Collision/" + m.name + ".asset");
                        mc.sharedMesh = m; mc.convex = true; col = mc;
                        break;
                    }
                    default:
                    {
                        var mc = sg.AddComponent<MeshCollider>();
                        mc.sharedMesh = c.Meshes[plan.MeshId]; mc.convex = false; col = mc;
                        break;
                    }
                }
                col.isTrigger = trigger;
                col.enabled = !plan.Disabled;
                c.R.Colliders++;
            }
            go.SetActive(b.Enabled);
            c.R.Bodies++;
        }

        static void EnsureFolder(string assetPath)
        {
            string[] parts = assetPath.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = cur + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }

        static string SafeName(string s)
        {
            foreach (char ch in Path.GetInvalidFileNameChars()) s = s.Replace(ch, '_');
            return s;
        }
    }

    public sealed class WorldImportWindow : EditorWindow
    {
        WorldImportOptions o = new WorldImportOptions();
        string status = "";

        void OnEnable()
        {
            o.repoRoot = WorldImporter.DefaultRepoRoot();
            o.exportDir = EditorPrefs.GetString("Kvartal.World.exportDir", "");
        }

        void OnGUI()
        {
            EditorGUILayout.HelpBox("Папка выгрузки: godot --headless --path . -s tools/unity-export/world/export_world.gd -- --out=ПАПКА. Подробности: docs/unity/export-format.md. Не проверено: Unity в облаке не запускался.", MessageType.Info);
            o.exportDir = PathField("Выгрузка (world.json)", o.exportDir);
            o.repoRoot = PathField("Корень репозитория (res://)", o.repoRoot);
            o.outDir = EditorGUILayout.TextField("Куда писать (Assets/…)", o.outDir);
            string[] scopes = { "всё", "district", "school" };
            int si = o.scope == "" ? 0 : o.scope == "district" ? 1 : 2;
            si = EditorGUILayout.Popup("Область", si, scopes);
            o.scope = si == 0 ? "" : scopes[si];
            o.lightEnergyScale = EditorGUILayout.FloatField("Множитель яркости света", o.lightEnergyScale);
            o.createColliders = EditorGUILayout.Toggle("Коллайдеры", o.createColliders);
            o.createLights = EditorGUILayout.Toggle("Свет", o.createLights);
            o.instantiateInScene = EditorGUILayout.Toggle("Поставить в открытую сцену", o.instantiateInScene);
            using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(o.exportDir)))
                if (GUILayout.Button("Импортировать"))
                {
                    EditorPrefs.SetString("Kvartal.World.exportDir", o.exportDir);
                    try { status = WorldImporter.Import(o).ToString(); }
                    catch (Exception e) { status = "Ошибка: " + e.Message; Debug.LogError(e); }
                }
            if (status != "") EditorGUILayout.HelpBox(status, MessageType.None);
        }

        static string PathField(string label, string value)
        {
            EditorGUILayout.BeginHorizontal();
            value = EditorGUILayout.TextField(label, value);
            if (GUILayout.Button("…", GUILayout.Width(28)))
            {
                string p = EditorUtility.OpenFolderPanel(label, value, "");
                if (!string.IsNullOrEmpty(p)) value = p;
            }
            EditorGUILayout.EndHorizontal();
            return value;
        }
    }
}
