// Initial project setup (U-00c). Run from First-Run.ps1
//   Unity -batchmode -nographics -quit -projectPath <project> -executeMethod Kvartal.BenchTools.ProjectBootstrap.Run [-kvPipeline urp|hdrp|none] [-kvBenchScenes]
// or via the project setup command in the Kvartal menu. Safe to rerun.
// First-Run.ps1 parses log lines prefixed with KVARTAL-BOOT.
using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;

namespace Kvartal.BenchTools
{
    public static class ProjectBootstrap
    {
        public const string RenderingDir = "Assets/Kvartal/Rendering";

        [MenuItem("Kvartal/Подготовить проект (URP, настройки игрока)")]
        public static void RunFromMenu()
        {
            Apply("urp", false);
        }

        public static void Run()
        {
            string[] args = Environment.GetCommandLineArgs();
            string pipeline = Arg(args, "-kvPipeline") ?? "urp";
            bool bench = Array.IndexOf(args, "-kvBenchScenes") >= 0;
            int code = 0;
            try { Apply(pipeline, bench); }
            catch (Exception e) { Debug.LogError("KVARTAL-BOOT: failed: " + e); code = 1; }
            EditorApplication.Exit(code);
        }

        static string Arg(string[] args, string key)
        {
            int i = Array.IndexOf(args, key);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        public static void Apply(string pipeline, bool benchScenes)
        {
            PlayerSettings.companyName = "Kvartal";
            PlayerSettings.productName = "Kvartal01";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.runInBackground = true;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.enableFrameTimingStats = true;
            try
            {
                PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
                PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D12, GraphicsDeviceType.Direct3D11 });
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
                Debug.Log("KVARTAL-BOOT: Player settings: Linear, D3D12 then D3D11, Mono, frame timing enabled");
            }
            catch (Exception e) { Debug.LogWarning("KVARTAL-BOOT: some Player settings could not be applied: " + e.Message); }

            if (pipeline == "urp") SetPipeline("UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset, Unity.RenderPipelines.Universal.Runtime",
                "UnityEngine.Rendering.Universal.UniversalRendererData, Unity.RenderPipelines.Universal.Runtime", "Kvartal_URP");
            else if (pipeline == "hdrp") SetPipeline("UnityEngine.Rendering.HighDefinition.HDRenderPipelineAsset, Unity.RenderPipelines.HighDefinition.Runtime",
                null, "Kvartal_HDRP");
            else Debug.Log("KVARTAL-BOOT: keeping current pipeline (" + pipeline + ")");

            if (benchScenes) BenchSceneBuilder.BuildAll(pipeline);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("KVARTAL-BOOT: OK");
        }

        // Create pipeline assets via reflection so the code compiles with URP, HDRP or neither.
        static void SetPipeline(string assetType, string rendererType, string name)
        {
            Type asset = Type.GetType(assetType);
            if (asset == null) throw new InvalidOperationException("KVARTAL-BOOT: missing render pipeline package (type not found: " + assetType + ")");
            Directory.CreateDirectory(RenderingDir);
            string assetPath = RenderingDir + "/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(assetPath);
            RenderPipelineAsset rp = existing;
            if (rp == null)
            {
                if (rendererType != null)
                {
                    Type rt = Type.GetType(rendererType);
                    if (rt == null) throw new InvalidOperationException("KVARTAL-BOOT: missing renderer type " + rendererType);
                    ScriptableObject renderer = ScriptableObject.CreateInstance(rt);
                    TrySetEnum(renderer, "renderingMode", "ForwardPlus");
                    AssetDatabase.CreateAsset(renderer, RenderingDir + "/" + name + "_Renderer.asset");
                    MethodInfo create = asset.GetMethod("Create", BindingFlags.Public | BindingFlags.Static);
                    rp = create != null ? create.Invoke(null, new object[] { renderer }) as RenderPipelineAsset : null;
                    if (rp == null) rp = ScriptableObject.CreateInstance(asset) as RenderPipelineAsset;
                }
                else
                {
                    rp = ScriptableObject.CreateInstance(asset) as RenderPipelineAsset;
                }
                if (rp == null) throw new InvalidOperationException("KVARTAL-BOOT: failed to create " + assetType);
                AssetDatabase.CreateAsset(rp, assetPath);
            }
            GraphicsSettings.defaultRenderPipeline = rp;
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = rp;
            }
            EditorUtility.SetDirty(rp);
            Debug.Log("KVARTAL-BOOT: pipeline " + rp.GetType().Name + " assigned: " + assetPath);
        }

        static void TrySetEnum(object target, string property, string value)
        {
            PropertyInfo p = target.GetType().GetProperty(property, BindingFlags.Public | BindingFlags.Instance);
            if (p == null || !p.PropertyType.IsEnum || !p.CanWrite) { Debug.LogWarning("KVARTAL-BOOT: missing writable enum property " + property); return; }
            try { p.SetValue(target, Enum.Parse(p.PropertyType, value)); }
            catch (Exception e) { Debug.LogWarning("KVARTAL-BOOT: " + property + " = " + value + " could not be set: " + e.Message); }
        }
    }
}
