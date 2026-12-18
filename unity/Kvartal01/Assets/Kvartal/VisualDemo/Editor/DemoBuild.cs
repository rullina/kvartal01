using System;
using System.IO;
using Kvartal.BenchTools;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kvartal.VisualDemo.Editor
{
    public static class DemoBuild
    {
        public const string ScenePath = "Assets/Kvartal/VisualDemo/Courtyard.unity";

        [MenuItem("Kvartal/Visual Demo/Открыть двор (URP)")]
        public static void Open()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            ProjectBootstrap.Apply("urp", false);
            EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("Kvartal/Visual Demo/Собрать отдельный Win64")]
        public static void Win64()
        {
            ProjectBootstrap.Apply("urp", false);
            // Диагностика импорта OBJ в чистой рабочей копии раннера.
            if (Application.isBatchMode)
            {
                var source = File.ReadAllText(ScenePath);
                foreach (var model in Directory.GetFiles("Assets/Kvartal/VisualDemo/Models", "*.obj"))
                {
                    Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(model);
                    if (mesh == null) throw new InvalidDataException(model);
                    AssetDatabase.TryGetGUIDAndLocalFileIdentifier(mesh, out string guid, out long id);
                    Debug.Log($"KV-OBJ {Path.GetFileName(model)} {guid} {id} {mesh.name} {mesh.bounds} tangent={mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Tangent)}");
                    source = source.Replace($"fileID: 4300000, guid: {guid}", $"fileID: {id}, guid: {guid}");
                }
                if (source != File.ReadAllText(ScenePath))
                {
                    string path = "Assets/Kvartal/VisualDemo/ImportProbe.unity";
                    File.WriteAllText(path, source);
                    AssetDatabase.ImportAsset(path);
                    BuildScene(path);
                    return;
                }
            }
            BuildScene(ScenePath);
        }

        static void BuildScene(string scenePath)
        {
            var scene = EditorSceneManager.OpenPreviewScene(scenePath);
            try { CheckImport(scene); }
            finally { EditorSceneManager.ClosePreviewScene(scene); }

            Directory.CreateDirectory("Build/VisualDemo");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { scenePath },
                locationPathName = "Build/VisualDemo/Courtyard.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("KV-VISUAL: " + report.summary.result);
            Debug.Log($"KV-VISUAL Win64 OK, {report.summary.totalWarnings} warnings");
        }

        static void CheckImport(Scene scene)
        {
            int count = 0;
            foreach (var root in scene.GetRootGameObjects())
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>())
            {
                var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                var mat = renderer.sharedMaterial;
                if (!mesh || !mat || mat.shader.name != "Universal Render Pipeline/Lit")
                    throw new InvalidDataException($"KV-VISUAL {renderer.name}: mesh={mesh}, material={mat}");
                if (mat.IsKeywordEnabled("_NORMALMAP"))
                {
                    var normal = mat.GetTexture("_BumpMap");
                    var importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(normal)) as TextureImporter;
                    if (!mat.GetTexture("_BaseMap") || !normal || !importer ||
                        importer.textureType != TextureImporterType.NormalMap ||
                        !mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Tangent))
                        throw new InvalidDataException("KV-VISUAL: UV/normal import failed on " + renderer.name);
                }
                Debug.Log($"KV-VISUAL {renderer.name} {mesh.vertexCount} vertices, {mesh.bounds.size} m, {mat.name}");
                count++;
            }
            if (count == 0) throw new InvalidDataException("KV-VISUAL: empty scene");
        }
    }
}
