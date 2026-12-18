using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Kvartal.DemoPistol.Editor
{
    [InitializeOnLoad]
    public static class D1BenchMenu
    {
        const string Folder = "Assets/Kvartal/DemoPistol/Generated";
        const string ScenePath = Folder + "/NeutralRange.unity";
        const string Flag = "Kvartal.D1.RunningAcceptance";
        const string Started = "Kvartal.D1.Started";

        static D1BenchMenu() => EditorApplication.update += Watch;

        [MenuItem("Kvartal/D1/Open neutral range")]
        public static void OpenRange()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Create(false);
        }

        [MenuItem("Kvartal/D1/Play acceptance and capture")]
        public static void PlayAcceptanceWithCapture()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Create(true, true);
            EditorApplication.isPlaying = true;
        }

        // Unity -batchmode -projectPath ... -executeMethod Kvartal.DemoPistol.Editor.D1BenchMenu.RunAcceptance -logFile ...
        // Do not pass -quit: this entry point owns the exit code after the Play Mode scenario.
        public static void RunAcceptance()
        {
            Create(true);
            SessionState.SetString(Started, DateTime.UtcNow.Ticks.ToString());
            SessionState.SetBool(Flag, true);
            EditorApplication.isPlaying = true;
        }

        // A separate local player; the common scene list, player configuration and project files are untouched.
        [MenuItem("Kvartal/D1/Build local Win64 range")]
        public static void BuildLocalWindows()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Create(false);
            if (PlayerSettings.GetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone) != ScriptingImplementation.Mono2x)
                throw new InvalidOperationException("Set up the requested Win64 Mono toolchain; D1 does not change player settings.");
            // The build enumerates ALL target quality levels, not just the Editor's current one.
            // Null quality overrides inherit GraphicsSettings.defaultRenderPipeline. A current-level
            // override alone mixes Built-in and URP in a clean checkout and fails before a player exists.
            var pipeline = EnsurePipeline();
            var initialDefault = GraphicsSettings.defaultRenderPipeline;
            var initialLevel = QualitySettings.GetQualityLevel();
            var overrides = new RenderPipelineAsset[QualitySettings.names.Length];
            if (initialDefault != null && !(initialDefault is UniversalRenderPipelineAsset))
                throw new InvalidOperationException("D1 does not replace a configured non-URP default.");
            for (int i = 0; i < overrides.Length; ++i)
            {
                overrides[i] = QualitySettings.GetRenderPipelineAssetAt(i);
                if (overrides[i] != null && !(overrides[i] is UniversalRenderPipelineAsset))
                    throw new InvalidOperationException("D1 does not replace a non-URP quality override.");
            }
            UnityEditor.Build.Reporting.BuildReport report;
            try
            {
                if (initialDefault == null) GraphicsSettings.defaultRenderPipeline = pipeline;
                report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                    scenes = new[] { ScenePath },
                    locationPathName = "Build/D1Range/D1Range.exe",
                    target = BuildTarget.StandaloneWindows64,
                    options = BuildOptions.None
                });
            }
            finally
            {
                if (initialDefault == null) GraphicsSettings.defaultRenderPipeline = initialDefault;
                AssetDatabase.SaveAssets();
            }
            if (GraphicsSettings.defaultRenderPipeline != initialDefault || QualitySettings.GetQualityLevel() != initialLevel)
                throw new InvalidOperationException("D1 build did not restore the original graphics default/quality level.");
            for (int i = 0; i < overrides.Length; ++i)
                if (QualitySettings.GetRenderPipelineAssetAt(i) != overrides[i])
                    throw new InvalidOperationException("D1 build changed a quality override.");
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                throw new InvalidOperationException("D1 range build failed: " + report.summary.result);
            Debug.Log("KV-D1 BUILD player=Win64 scene=NeutralRange graphicsDefault=restored qualityOverrides=unchanged");
            System.IO.File.Copy("Assets/Kvartal/DemoPistol/CREDITS.txt", "Build/D1Range/D1-CREDITS.txt", true);
        }

        public static void PrepareAcceptanceScene() => Create(true);

        static void Watch()
        {
            if (!SessionState.GetBool(Flag, false)) return;
            var elapsed = DateTime.UtcNow - new DateTime(long.Parse(SessionState.GetString(Started, "0")), DateTimeKind.Utc);
            int code = elapsed.TotalSeconds > 90 ? 2 : 0;
            if (EditorApplication.isPlaying && D1Bench.AcceptanceResult != 0)
                code = D1Bench.AcceptanceResult == 1 ? 1 : 2;
            if (code == 0) return;
            SessionState.SetBool(Flag, false);
            if (code == 2) Debug.LogError("KV-D1 acceptance failed or timed out.");
            if (Application.isBatchMode)
            {
                if (code == 1) try
                {
                    D1LocalVideo.Encode(D1Bench.LastEvidenceDirectory, "shot");
                    D1LocalVideo.Encode(D1Bench.LastEvidenceDirectory, "reload");
                }
                catch (Exception ex) { Debug.LogError("KV-D1 video verification failed: " + ex.Message); code = 2; }
                EditorApplication.Exit(code - 1);
            }
            else EditorApplication.isPlaying = false;
        }

        static GameObject Box(string name, Vector3 position, Vector3 scale, Color color, string surface)
        {
            var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = name;
            obj.transform.SetPositionAndRotation(position, Quaternion.identity);
            obj.transform.localScale = scale;
            var tag = obj.AddComponent<D1Surface>();
            tag.kind = surface;
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.color = color;
            string materialPath = Folder + "/" + name + ".mat";
            var retained = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (retained == null) AssetDatabase.CreateAsset(material, materialPath);
            else
            {
                retained.color = color;
                EditorUtility.SetDirty(retained);
                UnityEngine.Object.DestroyImmediate(material);
                material = retained;
            }
            obj.GetComponent<Renderer>().sharedMaterial = material;
            return obj;
        }

        static UniversalRenderPipelineAsset EnsurePipeline()
        {
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset current) return current;
            if (GraphicsSettings.currentRenderPipeline != null)
                throw new InvalidOperationException("D1 expects URP; an already configured alternative pipeline will not be overwritten.");
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Kvartal/DemoPistol", "Generated");
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(Folder + "/RangePipeline.asset");
            if (urp != null) return urp;
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(Folder + "/RangeRenderer.asset");
            if (renderer == null)
            {
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, Folder + "/RangeRenderer.asset");
            }
            urp = UniversalRenderPipelineAsset.Create(renderer);
            AssetDatabase.CreateAsset(urp, Folder + "/RangePipeline.asset");
            return urp;
        }

        readonly struct PipelineScope : IDisposable
        {
            readonly RenderPipelineAsset old, selected;
            public PipelineScope(RenderPipelineAsset pipeline)
            {
                old = QualitySettings.renderPipeline;
                selected = GraphicsSettings.currentRenderPipeline == null ? pipeline : null;
                if (selected != null) QualitySettings.renderPipeline = selected;
            }
            public void Dispose()
            {
                if (selected != null && QualitySettings.renderPipeline == selected) QualitySettings.renderPipeline = old;
            }
        }

        static void Create(bool acceptance, bool evidence = false)
        {
            var pipeline = EnsurePipeline();
            // The importer's material choice must see URP even on a clean batch checkout.
            using (new PipelineScope(pipeline)) Kvartal.DemoPistol.D1ModelSetup.Prepare();
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Kvartal/DemoPistol", "Generated");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sun = new GameObject("Range lighting").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.6f;
            sun.transform.rotation = Quaternion.Euler(38f, -23f, 0f);
            Box("Floor", new Vector3(0f, -0.5f, 10f), new Vector3(24f, 1f, 28f), new Color(.3f,.33f,.34f), "stone");
            Box("Backstop", new Vector3(0f, 2f, 20f), new Vector3(22f, 4f, 0.4f), new Color(.4f,.42f,.45f), "stone");
            Box("Wood sample", new Vector3(-3f, 1.4f, 10f), new Vector3(1f, 2f, .22f), new Color(.55f,.34f,.17f), "wood");
            Box("Metal sample", new Vector3(3f, 1.4f, 10f), new Vector3(1f, 2f, .22f), new Color(.25f,.37f,.54f), "metal");
            var plate = Box("Practice plate", new Vector3(0f, 1.25f, 10f), new Vector3(1.7f, 2.4f, 0.2f), new Color(.93f,.64f,.19f), "metal");
            plate.AddComponent<D1Target>();
            var prefab = PrefabUtility.SaveAsPrefabAsset(plate, Folder + "/PracticePlate.prefab");
            UnityEngine.Object.DestroyImmediate(plate);
            var target = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, scene)).GetComponent<D1Target>();
            var blocker = Box("Near obstruction", new Vector3(0f, 1.5f, 3f), new Vector3(2f, 2f, .2f), new Color(.55f,.34f,.17f), "wood");
            blocker.SetActive(false);
            var close = Box("Close obstruction", new Vector3(0f, 1.5f, .16f), new Vector3(3f, 3f, .05f), new Color(.42f,.44f,.47f), "stone");
            close.SetActive(false);
            var observer = new GameObject("Range observer").transform;
            observer.position = new Vector3(0f, 1.5f, 0f);
            var own = new GameObject("Excluded observer collider");
            own.transform.SetParent(observer, false);
            own.transform.localPosition = new Vector3(0f, 0f, .09f);
            own.AddComponent<BoxCollider>().size = new Vector3(.10f, .10f, .018f);
            var cam = new GameObject("Range camera").AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.transform.SetParent(observer, false);
            cam.nearClipPlane = .025f;
            cam.gameObject.AddComponent<AudioListener>();
            var root = new GameObject("D1 range driver");
            root.AddComponent<D1RangePipeline>().fallback = pipeline;
            root.AddComponent<D1BenchAudio>();
            var bench = root.AddComponent<D1Bench>();
            bench.session = root.AddComponent<D1Session>();
            bench.rangeCamera = cam;
            bench.observer = observer;
            bench.target = target;
            bench.blocker = blocker;
            bench.closeWall = close;
            bench.runAcceptance = acceptance;
            bench.captureEvidence = evidence;
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("Could not save " + ScenePath);
            AssetDatabase.SaveAssets();
        }
    }
}
