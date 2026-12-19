#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Kvartal.CheckpointPreview
{
    public static class CheckpointPreviewBuilder
    {
        const string Generated = "Assets/Generated/CheckpointPreview";

        [MenuItem("Kvartal/Проверки/Открыть полигон контрольной точки")]
        public static void Open()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var shader = Shader.Find(GraphicsSettings.currentRenderPipeline == null
                ? "Unlit/Color" : "Universal Render Pipeline/Unlit");
            if (shader == null) throw new InvalidOperationException("Не найден Unlit-шейдер полигона.");
            Directory.CreateDirectory(Path.GetFullPath(Path.Combine(Application.dataPath, "..", Generated)));
            AssetDatabase.Refresh();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camera = new GameObject("Preview camera");
            var view = camera.AddComponent<Camera>();
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color(.10f, .13f, .18f);
            camera.AddComponent<CheckpointPreviewPanel>();

            Marker("Station A", shader, new Color(.21f, .65f, .83f), new Vector3(0, 1.2f, 4), new Vector3(2, 2, 1));
            Marker("Station B", shader, new Color(.91f, .59f, .21f), new Vector3(10, .9f, 3), new Vector3(1, 1.6f, 3));

            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene, Generated + "/CheckpointPreview.unity"))
                throw new InvalidOperationException("Локальная сцена контрольной точки не сохранена.");
        }

        static void Marker(string name, Shader shader, Color color, Vector3 position, Vector3 scale)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.position = position;
            box.transform.localScale = scale;
            string path = Generated + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            material.color = color;
            box.GetComponent<Renderer>().sharedMaterial = material;
            EditorUtility.SetDirty(material);
        }
    }
}
#endif
