// Процедурные сцены замера URP против HDRP (U-00c, docs/unity/render-bench.md).
// Не требуют ассетов из репозитория: коробки, лампы, эмиссия, туман, дождь, скиннинг-«люди», ткань-шторы.
// Это НЕ кабинет 203 из Godot: форма и свет упрощены, цель сцен — нагрузка и поведение конвейера, а не сверка картинки.
// Сверка картинки с Godot делается на настоящем кабинете 203 (tools/unity203, Run203.ps1) в каждом варианте отдельно.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Kvartal.Bench;

namespace Kvartal.BenchTools
{
    public static class BenchSceneBuilder
    {
        public const string Dir = "Assets/Kvartal/Bench/Generated";
        public static readonly string[] SceneNames = { "Bench_A_Room", "Bench_B_Night", "Bench_C_Load" };

        static string pipeline = "urp";
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

        [MenuItem("Kvartal/Замер/Построить сцены замера (URP)")]
        public static void BuildFromMenu() { BuildAll("urp"); }

        public static void BuildAll(string kind)
        {
            pipeline = kind;
            mats.Clear();
            Directory.CreateDirectory(Dir);
            var list = new List<EditorBuildSettingsScene>();
            string boot = "Assets/Kvartal/Scenes/Boot.unity";
            string[] paths = { Build(SceneNames[0], RoomA), Build(SceneNames[1], NightB), Build(SceneNames[2], LoadC) };
            list.Add(new EditorBuildSettingsScene(boot, true));
            foreach (string p in paths) list.Add(new EditorBuildSettingsScene(p, true));
            EditorBuildSettings.scenes = list.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log("KVARTAL-BOOT: сцены замера построены: " + string.Join(", ", paths));
        }

        static string Build(string name, Action<Transform> fill)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Bench").transform;
            fill(root);
            string path = Dir + "/" + name + ".unity";
            EditorSceneManager.SaveScene(scene, path);
            return path;
        }

        // ---------- A: класс ----------
        static void RoomA(Transform root)
        {
            Material floor = Mat("floor", new Color(0.30f, 0.20f, 0.12f), 0.65f, 0f);
            Material wall = Mat("wall", new Color(0.86f, 0.85f, 0.80f), 0.1f, 0f);
            Material wood = Mat("wood", new Color(0.55f, 0.38f, 0.22f), 0.3f, 0f);
            Material board = Mat("board", new Color(0.08f, 0.22f, 0.14f), 0.2f, 0f);
            Material win = Emissive("window", new Color(0.65f, 0.8f, 1f), 6f);

            // комната 8 x 3.2 x 10 (x, y, z), коридор за дверью
            Box("Floor", root, new Vector3(0, -0.05f, 0), new Vector3(8, 0.1f, 10), floor);
            Box("Ceiling", root, new Vector3(0, 3.25f, 0), new Vector3(8, 0.1f, 10), wall);
            Box("WallBack", root, new Vector3(0, 1.6f, 5.05f), new Vector3(8.2f, 3.2f, 0.1f), wall);
            Box("WallRight", root, new Vector3(4.05f, 1.6f, 0), new Vector3(0.1f, 3.2f, 10), wall);
            Box("WallFrontL", root, new Vector3(-2.5f, 1.6f, -5.05f), new Vector3(3f, 3.2f, 0.1f), wall);
            Box("WallFrontR", root, new Vector3(2.5f, 1.6f, -5.05f), new Vector3(3f, 3.2f, 0.1f), wall);
            Box("DoorHead", root, new Vector3(0, 2.7f, -5.05f), new Vector3(2f, 1f, 0.1f), wall);
            // левая стена с тремя окнами
            for (int i = 0; i < 4; i++)
            {
                float z = -4.2f + i * 2.8f;
                Box("WallLeftPier" + i, root, new Vector3(-4.05f, 1.6f, z), new Vector3(0.1f, 3.2f, 1.1f), wall);
            }
            for (int i = 0; i < 3; i++)
            {
                float z = -2.8f + i * 2.8f;
                Box("WallLeftSill" + i, root, new Vector3(-4.05f, 0.45f, z), new Vector3(0.1f, 0.9f, 1.7f), wall);
                Box("WallLeftHead" + i, root, new Vector3(-4.05f, 2.95f, z), new Vector3(0.1f, 0.5f, 1.7f), wall);
                Box("WindowGlow" + i, root, new Vector3(-4.2f, 1.75f, z), new Vector3(0.05f, 1.7f, 1.7f), win);
            }
            Box("Board", root, new Vector3(0, 1.6f, 4.95f), new Vector3(4f, 1.2f, 0.05f), board);
            // коридор
            Box("CorFloor", root, new Vector3(0, -0.05f, -10f), new Vector3(2.4f, 0.1f, 10), floor);
            Box("CorCeiling", root, new Vector3(0, 3.25f, -10f), new Vector3(2.4f, 0.1f, 10), wall);
            Box("CorL", root, new Vector3(-1.25f, 1.6f, -10f), new Vector3(0.1f, 3.2f, 10), wall);
            Box("CorR", root, new Vector3(1.25f, 1.6f, -10f), new Vector3(0.1f, 3.2f, 10), wall);
            Box("CorEnd", root, new Vector3(0, 1.6f, -15.05f), new Vector3(2.5f, 3.2f, 0.1f), wall);
            Box("CorLamp", root, new Vector3(0, 3.15f, -11f), new Vector3(0.3f, 0.05f, 1.6f), Emissive("lamp", new Color(1f, 0.95f, 0.8f), 8f));
            // парты 3 x 4
            for (int r = 0; r < 4; r++)
                for (int c = -1; c <= 1; c++)
                {
                    Vector3 p = new Vector3(c * 2.2f, 0, -2.5f + r * 1.7f);
                    Box("DeskTop", root, p + new Vector3(0, 0.74f, 0), new Vector3(1.2f, 0.04f, 0.6f), wood);
                    Box("DeskBody", root, p + new Vector3(0, 0.37f, 0), new Vector3(1.1f, 0.7f, 0.5f), wood);
                    Box("Chair", root, p + new Vector3(0, 0.45f, -0.55f), new Vector3(0.4f, 0.04f, 0.4f), wood);
                    Box("ChairBack", root, p + new Vector3(0, 0.75f, -0.73f), new Vector3(0.4f, 0.5f, 0.04f), wood);
                }
            AddLight("Sun", root, LightType.Directional, new Vector3(-3, 6, 2), Quaternion.Euler(35, 80, 0), new Color(1f, 0.93f, 0.8f), Sun(), 0f, true);
            AddLight("CeilingL", root, LightType.Point, new Vector3(0, 3.0f, -1.5f), Quaternion.identity, new Color(1f, 0.95f, 0.85f), Point(), 7f, true);
            AddLight("CeilingR", root, LightType.Point, new Vector3(0, 3.0f, 2.5f), Quaternion.identity, new Color(1f, 0.95f, 0.85f), Point(), 7f, true);
            AddLight("CorridorL", root, LightType.Point, new Vector3(0, 3.0f, -11f), Quaternion.identity, new Color(1f, 0.9f, 0.7f), Point(), 6f, false);
            AddCamera("Main Camera", root, 62.2f);
            AddPath(root, new[]
            {
                P(0, 1.6f, -13, 0, 1.6f, -4), P(0, 1.6f, -6, 0, 1.4f, 3), P(1.8f, 1.6f, 1, 0, 1.6f, 5), P(-2.5f, 1.4f, 3.5f, -4.2f, 1.7f, 0), P(-1.5f, 1.6f, -3, 0, 1.2f, -13),
            });
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.12f, 0.13f, 0.15f);
        }

        // ---------- B: ночной коридор, туман, дождь ----------
        static void NightB(Transform root)
        {
            Material floor = Mat("floor", new Color(0.26f, 0.19f, 0.12f), 0.75f, 0f);
            Material wall = Mat("wall", new Color(0.7f, 0.7f, 0.66f), 0.1f, 0f);
            Material tube = Emissive("tube", new Color(0.8f, 0.95f, 1f), 10f);
            Material dark = Mat("dark", new Color(0.02f, 0.03f, 0.05f), 0.9f, 0f);
            float len = 40f;
            Box("Floor", root, new Vector3(0, -0.05f, 0), new Vector3(3f, 0.1f, len), floor);
            Box("Ceiling", root, new Vector3(0, 3.25f, 0), new Vector3(3f, 0.1f, len), wall);
            Box("WallR", root, new Vector3(1.55f, 1.6f, 0), new Vector3(0.1f, 3.2f, len), wall);
            Box("WallL", root, new Vector3(-1.55f, 1.6f, 0), new Vector3(0.1f, 3.2f, len), dark);
            Box("End", root, new Vector3(0, 1.6f, len / 2 + 0.05f), new Vector3(3.2f, 3.2f, 0.1f), wall);
            for (int i = 0; i < 10; i++)
            {
                float z = -17f + i * 4f;
                Box("Tube" + i, root, new Vector3(0, 3.15f, z), new Vector3(0.2f, 0.05f, 1.2f), tube);
                if (i % 2 == 0) AddLight("PL" + i, root, LightType.Point, new Vector3(0, 2.9f, z), Quaternion.identity, new Color(0.85f, 0.95f, 1f), Point(), 6f, i % 4 == 0);
                Box("Door" + i, root, new Vector3(1.48f, 1.1f, z + 1.5f), new Vector3(0.06f, 2.2f, 1.0f), Mat("door", new Color(0.35f, 0.25f, 0.18f), 0.3f, 0f));
            }
            // «окна» слева: яркие пятна лунного света и дождь снаружи
            for (int i = 0; i < 5; i++)
                Box("Moon" + i, root, new Vector3(-1.6f, 1.8f, -14f + i * 7f), new Vector3(0.04f, 1.4f, 1.6f), Emissive("moon", new Color(0.4f, 0.5f, 0.8f), 1.2f));
            Rain(root, new Vector3(-4f, 6f, 0f));
            AddLight("Moon", root, LightType.Directional, new Vector3(0, 8, 0), Quaternion.Euler(50, 100, 0), new Color(0.45f, 0.55f, 0.85f), Moon(), 0f, true);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.035f;
            RenderSettings.fogColor = new Color(0.08f, 0.1f, 0.14f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.03f, 0.035f, 0.05f);
            AddCamera("Main Camera", root, 62.2f);
            AddPath(root, new[]
            {
                P(0, 1.6f, -19, 0, 1.6f, 0), P(0, 1.6f, -5, 0.4f, 1.5f, 10), P(0.4f, 1.6f, 8, -1.2f, 1.7f, 3), P(0, 1.6f, 12, 0, 1.6f, -10), P(0, 1.6f, -6, 0, 1.6f, 10),
            });
        }

        // ---------- C: нагрузка — 30 «людей» со скиннингом, 6 штор на ткани, много света ----------
        static void LoadC(Transform root)
        {
            Material floor = Mat("floor", new Color(0.30f, 0.20f, 0.12f), 0.65f, 0f);
            Material wall = Mat("wall", new Color(0.86f, 0.85f, 0.80f), 0.1f, 0f);
            Material wood = Mat("wood", new Color(0.55f, 0.38f, 0.22f), 0.3f, 0f);
            Material skin = Mat("skin", new Color(0.75f, 0.55f, 0.45f), 0.35f, 0f);
            Material cloth = Mat("cloth", new Color(0.7f, 0.3f, 0.25f), 0.2f, 0f);
            Box("Floor", root, new Vector3(0, -0.05f, 0), new Vector3(16, 0.1f, 22), floor);
            Box("Ceiling", root, new Vector3(0, 3.25f, 0), new Vector3(16, 0.1f, 22), wall);
            Box("WallL", root, new Vector3(-8.05f, 1.6f, 0), new Vector3(0.1f, 3.2f, 22), wall);
            Box("WallR", root, new Vector3(8.05f, 1.6f, 0), new Vector3(0.1f, 3.2f, 22), wall);
            Box("WallB", root, new Vector3(0, 1.6f, 11.05f), new Vector3(16.2f, 3.2f, 0.1f), wall);
            Box("WallF", root, new Vector3(0, 1.6f, -11.05f), new Vector3(16.2f, 3.2f, 0.1f), wall);
            int n = 0;
            for (int r = 0; r < 5; r++)
                for (int c = 0; c < 6; c++)
                {
                    Vector3 p = new Vector3(-6.2f + c * 2.5f, 0, -7f + r * 3.4f);
                    Box("DeskTop", root, p + new Vector3(0, 0.74f, 0), new Vector3(1.2f, 0.04f, 0.6f), wood);
                    Box("DeskBody", root, p + new Vector3(0, 0.37f, 0), new Vector3(1.1f, 0.7f, 0.5f), wood);
                    Person(root, p + new Vector3(0, 0, -0.7f), skin, n++);
                }
            for (int i = 0; i < 6; i++) Curtain(root, new Vector3(-7.9f, 2.7f, -9f + i * 3.6f), cloth);
            for (int i = 0; i < 6; i++)
                AddLight("PL" + i, root, LightType.Point, new Vector3(-5f + (i % 3) * 5f, 3.0f, -5f + (i / 3) * 10f), Quaternion.identity, new Color(1f, 0.95f, 0.85f), Point(), 8f, i < 2);
            AddLight("Sun", root, LightType.Directional, new Vector3(0, 8, 0), Quaternion.Euler(40, 60, 0), new Color(1f, 0.93f, 0.8f), Sun() * 0.6f, 0f, true);
            AddCamera("Main Camera", root, 62.2f);
            AddPath(root, new[]
            {
                P(0, 1.7f, -10, 0, 1.2f, 0), P(-5, 1.7f, -4, 3, 1.0f, 3), P(5, 1.7f, 4, -3, 1.0f, -3), P(0, 1.7f, 10, 0, 1.2f, -5),
            });
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.12f, 0.13f, 0.15f);
        }

        // ---------- «человек»: капсульный меш со скиннингом по одной кости ----------
        static Mesh capsuleCopy;

        static void Person(Transform root, Vector3 at, Material m, int index)
        {
            var go = new GameObject("Person" + index);
            go.transform.SetParent(root, false);
            go.transform.position = at;
            var bone = new GameObject("Bone").transform;
            bone.SetParent(go.transform, false);
            bone.localPosition = new Vector3(0, 0.55f, 0);
            go.transform.localScale = new Vector3(0.45f, 0.5f, 0.45f);
            go.transform.position = at + new Vector3(0, 0.5f, 0);
            Mesh src = Resources.GetBuiltinResource<Mesh>("Capsule.fbx");
            var mesh = UnityEngine.Object.Instantiate(src);
            mesh.name = "PersonMesh";
            var weights = new BoneWeight[mesh.vertexCount];
            for (int i = 0; i < weights.Length; i++) weights[i].weight0 = 1f;
            mesh.boneWeights = weights;
            mesh.bindposes = new[] { bone.worldToLocalMatrix * go.transform.localToWorldMatrix };
            var smr = go.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = mesh;
            smr.bones = new[] { bone };
            smr.rootBone = bone;
            smr.sharedMaterial = m;
            var motion = bone.gameObject.AddComponent<BenchMotion>();
            motion.phase = index * 0.7f;
        }

        // ---------- штора: сетка 12 x 20 вершин с компонентом Cloth ----------
        static void Curtain(Transform root, Vector3 top, Material m)
        {
            const int nx = 12, ny = 20;
            const float w = 1.6f, h = 2.4f;
            var verts = new Vector3[nx * ny];
            var uv = new Vector2[nx * ny];
            for (int y = 0; y < ny; y++)
                for (int x = 0; x < nx; x++)
                {
                    int i = y * nx + x;
                    verts[i] = new Vector3(0, -h * y / (ny - 1), -w * 0.5f + w * x / (nx - 1));
                    uv[i] = new Vector2(x / (float)(nx - 1), 1f - y / (float)(ny - 1));
                }
            var tris = new List<int>();
            for (int y = 0; y < ny - 1; y++)
                for (int x = 0; x < nx - 1; x++)
                {
                    int a = y * nx + x, b = a + 1, c = a + nx, d = c + 1;
                    tris.AddRange(new[] { a, c, b, b, c, d, a, b, c, b, d, c });
                }
            var mesh = new Mesh { name = "CurtainMesh" };
            mesh.vertices = verts;
            mesh.uv = uv;
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            var go = new GameObject("Curtain");
            go.transform.SetParent(root, false);
            go.transform.position = top;
            var bone = new GameObject("Bone").transform;
            bone.SetParent(go.transform, false);
            var weights = new BoneWeight[verts.Length];
            for (int i = 0; i < weights.Length; i++) weights[i].weight0 = 1f;
            mesh.boneWeights = weights;
            mesh.bindposes = new[] { bone.worldToLocalMatrix * go.transform.localToWorldMatrix };
            var smr = go.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = mesh;
            smr.bones = new[] { bone };
            smr.rootBone = bone;
            smr.sharedMaterial = m;
            var cl = go.AddComponent<Cloth>();
            var coef = cl.coefficients;
            for (int i = 0; i < coef.Length; i++)
            {
                coef[i].maxDistance = i < nx ? 0f : float.MaxValue;   // верхний ряд закреплён
                coef[i].collisionSphereDistance = 0f;
            }
            cl.coefficients = coef;
            cl.useGravity = true;
            cl.damping = 0.1f;
            cl.stretchingStiffness = 0.9f;
            cl.bendingStiffness = 0.3f;
        }

        // ---------- дождь: ParticleSystem с растянутыми частицами ----------
        static void Rain(Transform root, Vector3 at)
        {
            var go = new GameObject("Rain");
            go.transform.SetParent(root, false);
            go.transform.position = at;
            go.transform.rotation = Quaternion.Euler(90, 0, 0);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = 0.9f;
            main.startSpeed = 18f;
            main.startSize = 0.03f;
            main.maxParticles = 6000;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 4000f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(20f, 40f, 0.1f);
            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Stretch;
            rend.lengthScale = 6f;
            Material pm = ParticleMat();
            if (pm != null) rend.sharedMaterial = pm;
        }

        static Material ParticleMat()
        {
            string[] names = pipeline == "hdrp"
                ? new[] { "HDRP/Unlit", "Universal Render Pipeline/Particles/Unlit", "Particles/Standard Unlit" }
                : new[] { "Universal Render Pipeline/Particles/Unlit", "Particles/Standard Unlit", "HDRP/Unlit" };
            foreach (string n in names)
            {
                Shader s = Shader.Find(n);
                if (s == null) continue;
                var m = new Material(s) { name = "BenchRain" };
                Tint(m, new Color(0.7f, 0.8f, 1f, 0.5f));
                Save(m);
                return m;
            }
            return null;
        }

        // ---------- материалы ----------
        static Shader LitShader()
        {
            string[] names = pipeline == "hdrp"
                ? new[] { "HDRP/Lit", "Universal Render Pipeline/Lit", "Standard" }
                : new[] { "Universal Render Pipeline/Lit", "HDRP/Lit", "Standard" };
            foreach (string n in names)
            {
                Shader s = Shader.Find(n);
                if (s != null) return s;
            }
            return null;
        }

        static void Tint(Material m, Color c)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }

        static Material Mat(string name, Color c, float smooth, float metal)
        {
            string key = name + "|" + c + "|" + smooth;
            Material m;
            if (mats.TryGetValue(key, out m)) return m;
            m = new Material(LitShader()) { name = "Bench_" + name };
            Tint(m, c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            Save(m);
            mats[key] = m;
            return m;
        }

        static Material Emissive(string name, Color c, float intensity)
        {
            string key = "E|" + name;
            Material m;
            if (mats.TryGetValue(key, out m)) return m;
            m = new Material(LitShader()) { name = "Bench_E_" + name };
            Tint(m, Color.black);
            Color e = c * intensity;
            if (m.HasProperty("_EmissionColor")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", e); }
            if (m.HasProperty("_EmissiveColor")) m.SetColor("_EmissiveColor", e);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            Save(m);
            mats[key] = m;
            return m;
        }

        static int matCounter;

        static void Save(Material m)
        {
            AssetDatabase.CreateAsset(m, Dir + "/" + (matCounter++).ToString("D3") + "_" + m.name + ".mat");
        }

        // ---------- объекты ----------
        static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, Material m)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = m;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            return go;
        }

        // Единицы света различаются: в URP intensity условная, в HDRP люксы и люмены.
        static float Sun() { return pipeline == "hdrp" ? 20000f : 1.2f; }
        static float Moon() { return pipeline == "hdrp" ? 0.4f : 0.15f; }
        static float Point() { return pipeline == "hdrp" ? 900f : 2.2f; }

        static void AddLight(string name, Transform parent, LightType type, Vector3 pos, Quaternion rot, Color c, float intensity, float range, bool shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot;
            var l = go.AddComponent<Light>();
            l.type = type;
            l.color = c;
            l.intensity = intensity;
            if (type != LightType.Directional) l.range = range;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        }

        static void AddCamera(string name, Transform parent, float fov)
        {
            var go = new GameObject(name) { tag = "MainCamera" };
            go.transform.SetParent(parent, false);
            var cam = go.AddComponent<UnityEngine.Camera>();
            cam.fieldOfView = fov;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 200f;
            cam.allowHDR = true;
            go.AddComponent<AudioListener>();
        }

        struct CamPose { public Vector3 pos, look; }

        static CamPose P(float x, float y, float z, float lx, float ly, float lz)
        {
            return new CamPose { pos = new Vector3(x, y, z), look = new Vector3(lx, ly, lz) };
        }

        static void AddPath(Transform parent, CamPose[] poses)
        {
            var root = new GameObject("BenchPath");
            for (int i = 0; i < poses.Length; i++)
            {
                var p = new GameObject("P" + i.ToString("D2")).transform;
                p.SetParent(root.transform, false);
                p.position = poses[i].pos;
                p.rotation = Quaternion.LookRotation(poses[i].look - poses[i].pos, Vector3.up);
            }
        }
    }
}
