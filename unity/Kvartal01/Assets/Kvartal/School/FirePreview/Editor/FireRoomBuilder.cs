using System;
using System.IO;
using Kvartal.BenchTools;
using Kvartal.Contracts;
using Kvartal.Core.Player.Adapter;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Kvartal.School.FirePreview.Editor
{
    public static class FireRoomBuilder
    {
        const string Assets = "Assets/Kvartal/Bench/Generated/FireRoom";
        const string ScenePath = Assets + "/FireRoom.unity";
        static readonly int WorldLayer = CollisionLayers.ToUnityLayer(CollisionLayers.World);

        [MenuItem("Kvartal/Школа/Открыть пробу огня и дыма")]
        public static void Open()
        {
            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset))
            {
                EditorUtility.DisplayDialog("Fire and smoke test", "Enable URP with Kvartal → Подготовить проект (URP, настройки игрока).", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Save(EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single));
        }

        [MenuItem("Kvartal/Школа/Собрать пробу огня и дыма Win64")]
        public static void BuildWin64()
        {
            bool interactive = !Application.isBatchMode;
            bool keepOpenScenes = interactive && CanOpenAdditively();
            if (interactive && !keepOpenScenes)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                keepOpenScenes = CanOpenAdditively();
            }

            ProjectBootstrap.Apply("urp", false);
            var args = Environment.GetCommandLineArgs();
            int revision = Array.IndexOf(args, "-kvFireSource");
            string source = revision >= 0 && revision + 1 < args.Length ? args[revision + 1] : "local";
            Scene previous = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,
                keepOpenScenes ? NewSceneMode.Additive : NewSceneMode.Single);
            try { Save(scene, source); }
            finally
            {
                if (keepOpenScenes)
                {
                    SceneManager.SetActiveScene(previous);
                    EditorSceneManager.CloseScene(scene, true);
                }
            }

            Directory.CreateDirectory("Build/FireRoom");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = "Build/FireRoom/FireRoom.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException("FireRoom Win64: " + report.summary.result);
        }

        static bool CanOpenAdditively() => Array.TrueForAll(EditorSceneManager.GetSceneManagerSetup(),
            state => !state.isLoaded || !string.IsNullOrEmpty(state.path));

        static void Save(Scene scene, string source = "local")
        {
            Populate(scene).buildRevision = source;
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException("Failed to save scene " + ScenePath);
        }

        public static FireRoomPreview Populate(Scene scene)
        {
            Directory.CreateDirectory(Assets);
            AssetDatabase.Refresh();
            SceneManager.SetActiveScene(scene);
            var root = new GameObject("Fire and smoke test").transform;
            var preview = root.gameObject.AddComponent<FireRoomPreview>();

            Material plaster = Opaque("Plaster", new Color(.71f, .69f, .61f));
            Material enamel = Opaque("Sage", new Color(.32f, .42f, .34f));
            Material concrete = Opaque("Concrete", new Color(.37f, .39f, .40f));
            Material floor = Opaque("Floor", new Color(.48f, .35f, .25f));
            Material frame = Opaque("Frame", new Color(.56f, .57f, .52f));
            Material wood = Opaque("Desk", new Color(.42f, .28f, .17f));
            Box(root, "Courtyard", new Vector3(0, -.16f, -3.4f), new Vector3(13, .32f, 6.9f), concrete);
            Box(root, "Floor", new Vector3(0, -.14f, 2.8f), new Vector3(6.2f, .28f, 5.7f), floor);
            Box(root, "Ceiling", new Vector3(0, 3.03f, 2.8f), new Vector3(6.2f, .25f, 5.75f), plaster);
            Box(root, "Back wall", new Vector3(0, 1.5f, 5.62f), new Vector3(6.2f, 3, .23f), plaster);
            Box(root, "Left wall", new Vector3(-3, 1.5f, 2.8f), new Vector3(.2f, 3, 5.65f), plaster);
            Box(root, "Right wall", new Vector3(3, 1.5f, 2.8f), new Vector3(.2f, 3, 5.65f), plaster);
            Box(root, "Lower back wall", new Vector3(0, .55f, 5.49f), new Vector3(6, 1.1f, .026f), enamel, false);
            Box(root, "Lower right wall", new Vector3(2.89f, .55f, 2.8f), new Vector3(.026f, 1.1f, 5.52f), enamel, false);
            Box(root, "Lower left wall", new Vector3(-2.89f, .55f, 2.8f), new Vector3(.026f, 1.1f, 5.52f), enamel, false);

            // The doorway is open from x=.70 to 2.20. The adjacent window has its own pane.
            Panel(root, plaster, -3.1f, -2.5f, 0, 3);
            Panel(root, plaster, -.55f, .70f, 0, 3);
            Panel(root, plaster, 2.20f, 3.1f, 0, 3);
            Panel(root, enamel, -2.5f, -.55f, 0, 1);
            Panel(root, plaster, -2.5f, -.55f, 2.45f, 3);
            Panel(root, plaster, .70f, 2.20f, 2.23f, 3);
            Box(root, "Window sill", new Vector3(-1.525f, 1.02f, -.02f), new Vector3(2.03f, .085f, .46f), frame);
            Box(root, "Mullion", new Vector3(-1.525f, 1.76f, .02f), new Vector3(.063f, 1.48f, .095f), frame, false);

            Material glass = SpriteMaterial("Pane", Sprite("Glass", PanePixel), BlendMode.OneMinusSrcAlpha, 1f);
            preview.pane = GameObject.CreatePrimitive(PrimitiveType.Quad);
            preview.pane.name = "Glass";
            preview.pane.layer = WorldLayer;
            preview.pane.transform.SetParent(root, false);
            preview.pane.transform.localPosition = new Vector3(-1.525f, 1.74f, .04f);
            preview.pane.transform.localScale = new Vector3(1.93f, 1.43f, 1f);
            preview.pane.GetComponent<MeshRenderer>().sharedMaterial = glass;

            Desk(root, new Vector3(-1.78f, 0, 1.7f), wood, enamel);
            Desk(root, new Vector3(-1.78f, 0, 3.38f), wood, enamel);
            var lintel = Box(root, "Trim above window", new Vector3(-1.525f, 2.57f, .137f), new Vector3(2.1f, .22f, .039f), frame, false);
            var soffit = Box(root, "Ceiling trim", new Vector3(-1.60f, 2.89f, 1.30f), new Vector3(2.3f, .035f, 2.55f), plaster, false);
            preview.scorchSurfaces = new[] { lintel, soffit };

            Material flames = SpriteMaterial("Flames", Sprite("Flame", FlamePixel), BlendMode.One, 2.3f);
            Material haze = SpriteMaterial("Smoke", Sprite("SmokeSprite", SmokePixel), BlendMode.OneMinusSrcAlpha, 1f);
            Material shards = SpriteMaterial("Fragments", Sprite("GlassShard", ShardPixel), BlendMode.OneMinusSrcAlpha, 1.5f);
            var ember = new Color(1f, .38f, .08f, .65f);
            var yellow = new Color(1f, .82f, .38f, .78f);
            var flameColor = new ParticleSystem.MinMaxGradient(ember, yellow);
            var smokeColor = new ParticleSystem.MinMaxGradient(new Color(.24f, .23f, .22f, .45f), new Color(.44f, .41f, .38f, .54f));
            preview.floor = Emitter(root, "Lower wall", new Vector3(-2.43f, .25f, .65f), Vector3.up,
                new Vector2(.68f, .50f), flames, flameColor, .43f, .43f, .6f, 51);
            preview.wall = Emitter(root, "Wall", new Vector3(-2.33f, 1.16f, .46f), new Vector3(.14f, .91f, .20f),
                new Vector2(.73f, .86f), flames, flameColor, .54f, .66f, .85f, 73);
            preview.ceiling = Emitter(root, "Ceiling and top of opening", new Vector3(-1.63f, 2.46f, .53f), new Vector3(.16f, .08f, .73f),
                new Vector2(1.65f, .45f), flames, flameColor, .62f, .83f, 1.25f, 97);
            preview.window = Emitter(root, "Window flames", new Vector3(-1.55f, 2.16f, -.14f), new Vector3(.16f, .67f, -.49f),
                new Vector2(1.36f, .31f), flames, flameColor, .66f, .60f, 1.05f, 113);
            preview.smoke = Emitter(root, "Smoke", new Vector3(-1.51f, 2.11f, .38f), new Vector3(-.20f, .48f, -.77f),
                new Vector2(1.38f, .38f), haze, smokeColor, 1.68f, 2.15f, .83f, 139);
            preview.fragments = Emitter(root, "Window shards", new Vector3(-1.525f, 1.68f, -.13f), -Vector3.forward,
                new Vector2(1.68f, 1.16f), shards, new Color(.68f, .84f, .92f, .84f), .115f, 1f, 1.5f, 167);
            var fragmentSettings = preview.fragments.main;
            fragmentSettings.loop = false;
            fragmentSettings.gravityModifier = .7f;

            var sun = new GameObject("Courtyard light").AddComponent<Light>();
            sun.transform.SetParent(root, false);
            sun.type = LightType.Directional;
            sun.color = new Color(.89f, .93f, 1f);
            sun.transform.localRotation = Quaternion.Euler(45f, -34f, 0f);
            sun.intensity = 1.1f;
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.36f, .39f, .44f);
            preview.fireLight = new GameObject("Fire light").AddComponent<Light>();
            preview.fireLight.transform.SetParent(root, false);
            preview.fireLight.transform.localPosition = new Vector3(-1.60f, 1.95f, .67f);
            preview.fireLight.type = LightType.Point;
            preview.fireLight.color = new Color(1f, .47f, .15f);
            preview.fireLight.range = 6.3f;
            preview.player = MakePlayer(root);
            preview.Restart();
            return preview;
        }

        static PlayerAdapter MakePlayer(Transform root)
        {
            var player = new GameObject("Player").AddComponent<PlayerAdapter>();
            player.gameObject.layer = CollisionLayers.ToUnityLayer(CollisionLayers.Player);
            player.transform.SetParent(root, false);
            player.transform.localPosition = new Vector3(1.45f, .035f, -4.25f);
            player.controller = player.gameObject.AddComponent<CharacterController>();
            player.controller.radius = .32f;
            player.controller.height = 1.72f;
            player.controller.center = new Vector3(0f, .86f, 0f);
            player.controller.stepOffset = .25f;
            player.bob = false;
            player.head = new GameObject("Eyes").transform;
            player.head.SetParent(player.transform, false);
            player.head.localPosition = new Vector3(0f, 1.62f, 0f);
            player.cam = new GameObject("Camera").AddComponent<Camera>();
            player.cam.transform.SetParent(player.head, false);
            player.cam.tag = "MainCamera";
            player.cam.clearFlags = CameraClearFlags.SolidColor;
            player.cam.backgroundColor = new Color(.49f, .58f, .70f);
            player.cam.nearClipPlane = .04f;
            player.cam.farClipPlane = 70f;
            player.cam.fieldOfView = 62f;
            return player;
        }

        static void Desk(Transform root, Vector3 origin, Material wood, Material legs)
        {
            Box(root, "Tabletop", origin + new Vector3(0, .72f, 0), new Vector3(1.29f, .082f, .67f), wood);
            foreach (float x in new[] { -.54f, .54f })
            foreach (float z in new[] { -.24f, .24f })
                Box(root, "Table leg", origin + new Vector3(x, .33f, z), new Vector3(.065f, .66f, .065f), legs, false);
        }

        static void Panel(Transform root, Material material, float left, float right, float bottom, float top)
        {
            Box(root, "Facade", new Vector3((left + right) * .5f, (bottom + top) * .5f, 0),
                new Vector3(right - left, top - bottom, .23f), material);
        }

        static Renderer Box(Transform root, string name, Vector3 pos, Vector3 size, Material material, bool solid = true)
        {
            var item = GameObject.CreatePrimitive(PrimitiveType.Cube);
            item.name = name;
            item.layer = WorldLayer;
            item.transform.SetParent(root, false);
            item.transform.localPosition = pos;
            item.transform.localScale = size;
            if (!solid) UnityEngine.Object.DestroyImmediate(item.GetComponent<Collider>());
            var renderer = item.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            return renderer;
        }

        static ParticleSystem Emitter(Transform root, string name, Vector3 pos, Vector3 aim, Vector2 spread,
            Material material, ParticleSystem.MinMaxGradient color, float size, float life, float speed, uint seed)
        {
            var emitter = new GameObject(name).AddComponent<ParticleSystem>();
            emitter.transform.SetParent(root, false);
            emitter.transform.localPosition = pos;
            emitter.transform.localRotation = Quaternion.FromToRotation(Vector3.forward, aim.normalized);
            emitter.useAutoRandomSeed = false;
            emitter.randomSeed = seed;
            var main = emitter.main;
            main.playOnAwake = false;
            main.maxParticles = 110;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * .71f, life * 1.19f);
            main.startSize = new ParticleSystem.MinMaxCurve(size * .62f, size * 1.29f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * .62f, speed * 1.18f);
            main.startRotation = new ParticleSystem.MinMaxCurve(-.28f, .28f);
            main.startColor = color;
            var shape = emitter.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(spread.x, spread.y, .08f);
            var emission = emitter.emission;
            emission.rateOverTime = 0f;
            var alpha = emitter.colorOverLifetime;
            alpha.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .18f), new GradientAlphaKey(.78f, .59f), new GradientAlphaKey(0, 1) });
            alpha.color = gradient;
            var growth = emitter.sizeOverLifetime;
            growth.enabled = true;
            growth.size = new ParticleSystem.MinMaxCurve(1.35f, AnimationCurve.Linear(0f, .42f, 1f, 1f));
            var renderer = emitter.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.alignment = ParticleSystemRenderSpace.View;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return emitter;
        }

        static Material Opaque(string name, Color color)
        {
            Material material = GetMaterial(name, "Universal Render Pipeline/Lit");
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", .18f);
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material SpriteMaterial(string name, Texture sprite, BlendMode blend, float brightness)
        {
            Material material = GetMaterial(name, "Kvartal/Fire Room Sprite");
            material.SetTexture("_BaseMap", sprite);
            material.SetFloat("_DstBlend", (float)blend);
            material.SetFloat("_Brightness", brightness);
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material GetMaterial(string name, string shaderName)
        {
            string path = $"{Assets}/{name}.mat";
            var shader = Shader.Find(shaderName);
            if (!shader) throw new BuildFailedException("Shader not found: " + shaderName);
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material) return material;

            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static Texture2D Sprite(string name, Func<float, float, Color> paint)
        {
            const int size = 96;
            string path = $"{Assets}/{name}.asset";
            Texture2D sprite = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            bool create = !sprite;
            if (create) sprite = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = name };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; ++y)
            for (int x = 0; x < size; ++x)
                pixels[y * size + x] = paint((x + .5f) / size, (y + .5f) / size);
            sprite.SetPixels32(pixels);
            sprite.wrapMode = TextureWrapMode.Clamp;
            sprite.Apply();
            if (create) AssetDatabase.CreateAsset(sprite, path);
            else EditorUtility.SetDirty(sprite);
            return sprite;
        }

        static Color FlamePixel(float u, float v)
        {
            float warp = Mathf.Sin(v * 11.4f) * (.04f + v * .075f);
            float edge = Mathf.Abs(u - .50f - warp) / (.30f - .23f * v);
            float taper = Mathf.SmoothStep(0, 1, v * 6f) * (1 - Mathf.SmoothStep(0, 1, (v - .70f) * 3.34f));
            float ink = (1f - Mathf.SmoothStep(.23f, 1f, Mathf.InverseLerp(0f, 1.24f, edge))) * taper;
            float core = Mathf.Clamp01(ink * (1f - v * .5f));
            var color = Color.Lerp(new Color(1f, .34f, .12f), new Color(1f, 1f, .87f), core);
            color.a = ink * .8f;
            return color;
        }

        static Color SmokePixel(float u, float v)
        {
            float radius = new Vector2(u * 2f - 1f, v * 2f - 1f).magnitude;
            float noise = Mathf.PerlinNoise(1.4f + u * 5.2f, 3.4f + v * 5.2f);
            float opacity = (1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.28f, .98f, radius))) * (.37f + .57f * noise);
            float value = .74f + noise * .26f;
            return new Color(value, value, value, opacity);
        }

        static Color PanePixel(float u, float v)
        {
            float rim = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
            float streak = Mathf.Abs(u + v * .42f - .76f);
            float reflection = 1f - Mathf.SmoothStep(0f, 1f, streak * 44f);
            return new Color(.64f, .79f, .88f, (rim < .025f ? .33f : .18f) + reflection * .13f);
        }

        static Color ShardPixel(float u, float v)
        {
            float side = Mathf.Abs(u - .49f + v * .11f);
            float alpha = v > .09f && v < .92f && side < .30f * (1 - v) ? .76f : 0f;
            return new Color(.83f, .93f, 1f, alpha);
        }
    }
}
