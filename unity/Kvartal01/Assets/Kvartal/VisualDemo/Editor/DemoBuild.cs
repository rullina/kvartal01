using System;
using System.IO;
using Kvartal.BenchTools;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Kvartal.VisualDemo.Editor
{
    public static class DemoBuild
    {
        public const string ScenePath = "Assets/Kvartal/VisualDemo/Courtyard.unity";

        [MenuItem("Kvartal/Visual Demo/Открыть двор (URP)")]
        public static void Open()
        {
            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset))
            {
                EditorUtility.DisplayDialog(
                    "The courtyard requires URP",
                    "The current quality level does not use URP. Select a level with URP or run " +
                    "Kvartal → Подготовить проект (URP, настройки игрока). Then reopen the courtyard.",
                    "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("Kvartal/Visual Demo/Собрать отдельный Win64")]
        public static void Win64()
        {
            ProjectBootstrap.Apply("urp", false);
            CheckImport();

            Directory.CreateDirectory("Build/VisualDemo");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = "Build/VisualDemo/Courtyard.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("KV-VISUAL: " + report.summary.result);
            Debug.Log($"KV-VISUAL Win64 OK, {report.summary.totalWarnings} warnings");
        }

        public static void CheckImport()
        {
            var scene = EditorSceneManager.OpenPreviewScene(ScenePath);
            try { Validate(scene); }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        static void Validate(Scene scene)
        {
            int count = 0, benches = 0;
            bool camera = false, sun = false;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.TryGetComponent<CourtyardView>(out var view) && view.GetComponent<Camera>())
                    camera = true;
                if (root.TryGetComponent<Light>(out var light) && light.type == LightType.Directional)
                    sun = true;
                if (!root.TryGetComponent<MeshRenderer>(out var renderer)) continue;
                var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                var mat = renderer.sharedMaterial;
                if (!mesh || !mat || mat.shader.name != "Universal Render Pipeline/Lit")
                    throw new InvalidDataException($"KV-VISUAL {renderer.name}: mesh={mesh}, material={mat}");
                if (mat.name == "Bench")
                {
                    benches++;
                    if (Mathf.Abs(mesh.bounds.size.x - 1.165f) > .005f || !mat.GetTexture("_OcclusionMap"))
                        throw new InvalidDataException("KV-VISUAL: bench scale or AO");
                }
                if (mat.name == "Bench" || mat.name == "Brick" || mat.name == "Paving" ||
                    mat.name == "Base" || mat.name == "Cement" || mat.name == "Pipe" || mat.name == "Bark")
                {
                    var normal = mat.GetTexture("_BumpMap");
                    var importer = normal ? AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(normal)) as TextureImporter : null;
                    if (!mat.GetTexture("_BaseMap") || !importer ||
                        importer.textureType != TextureImporterType.NormalMap ||
                        !mat.IsKeywordEnabled("_NORMALMAP") ||
                        !mat.IsKeywordEnabled("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A") ||
                        !mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0) ||
                        !mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Tangent))
                        throw new InvalidDataException("KV-VISUAL: UV/normal/smoothness import failed on " + renderer.name);
                }
                Debug.Log($"KV-VISUAL {renderer.name} {mesh.vertexCount} vertices, {mesh.bounds.size} m, {mat.name}");
                count++;
            }
            if (!camera || !sun || count != 13 || benches != 2)
                throw new InvalidDataException($"KV-VISUAL: camera={camera}, sun={sun}, renderers={count}, benches={benches}");
        }
    }
}
