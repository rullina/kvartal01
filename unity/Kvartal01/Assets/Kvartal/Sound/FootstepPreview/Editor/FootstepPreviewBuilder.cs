#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using Kvartal.Contracts;
using Kvartal.Core.Player.Adapter;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Kvartal.Sound.FootstepPreview
{
    public static class FootstepPreviewBuilder
    {
        const string Generated = "Assets/Kvartal/Sound/FootstepPreview/Generated";
        const float PanelLength = 6;
        const float TrackWidth = 3;
        static readonly Color[] Colors =
        {
            new Color(.23f, .52f, .30f), new Color(.43f, .55f, .67f), new Color(.68f, .49f, .29f)
        };

        [MenuItem("Kvartal/Audio/Open footstep test scene")]
        public static void Open()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var root = Path.GetFullPath(Path.Combine(Application.dataPath, "../../.."));
            var names = FootstepPreviewSamples.ClipNames().ToArray();
            var original = names.Select(name => Path.Combine(root, "audio", "sfx", name + ".wav")).ToArray();
            var missing = original.Where(path => !File.Exists(path)).ToArray();
            if (missing.Length > 0)
                throw new FileNotFoundException("Source WAV files required from a full clone: " + string.Join(", ", missing));

            string clipsPath = Generated + "/Clips";
            var outputClips = Path.GetFullPath(Path.Combine(Application.dataPath, "..", clipsPath));
            Directory.CreateDirectory(outputClips);
            for (int i = 0; i < names.Length; i++)
                File.Copy(original[i], Path.Combine(outputClips, names[i] + ".wav"), true);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var bank = names.Select(name => AssetDatabase.LoadAssetAtPath<AudioClip>(clipsPath + "/" + name + ".wav")).ToArray();
            for (int i = 0; i < bank.Length; i++)
                if (bank[i] == null) throw new InvalidOperationException("Unity failed to import " + names[i]);

            string shaderName = GraphicsSettings.currentRenderPipeline == null
                ? "Unlit/Color" : "Universal Render Pipeline/Unlit";
            var shader = Shader.Find(shaderName);
            if (shader == null) throw new InvalidOperationException("Missing test scene shader: " + shaderName);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var world = new GameObject("Footstep track").transform;
            int worldLayer = CollisionLayers.ToUnityLayer(CollisionLayers.World);
            for (int i = 0; i < FootstepPreviewSamples.Surfaces.Count; i++)
            {
                string kind = FootstepPreviewSamples.Surfaces[i];
                var panel = Box(kind, world, new Vector3(0, -.1f, (i + .5f) * PanelLength),
                    new Vector3(TrackWidth, .2f, PanelLength), worldLayer);
                panel.GetComponent<Renderer>().sharedMaterial = MaterialFor(kind, shader, Colors[i]);
            }
            float length = FootstepPreviewSamples.Surfaces.Count * PanelLength;
            Box("Start wall", world, new Vector3(0, .65f, -.15f), new Vector3(TrackWidth, 1.3f, .3f), worldLayer);
            Box("End wall", world, new Vector3(0, .65f, length + .15f), new Vector3(TrackWidth, 1.3f, .3f), worldLayer);

            var walker = new GameObject("Walker");
            walker.layer = CollisionLayers.ToUnityLayer(CollisionLayers.Player);
            walker.transform.position = new Vector3(0, .05f, 1);
            var controller = walker.AddComponent<CharacterController>();
            controller.radius = UnityPlayerWorld.Radius;
            controller.height = 1.74f;
            controller.center = new Vector3(0, .87f, 0);
            var adapter = walker.AddComponent<PlayerAdapter>();
            adapter.controller = controller;
            adapter.head = new GameObject("Ear height").transform;
            adapter.head.SetParent(walker.transform, false);
            adapter.cam = adapter.head.gameObject.AddComponent<Camera>();
            adapter.cam.clearFlags = CameraClearFlags.SolidColor;
            adapter.cam.backgroundColor = new Color(.09f, .12f, .16f);
            adapter.head.gameObject.AddComponent<AudioListener>();

            var steps = walker.AddComponent<PlayerFootsteps>();
            steps.player = adapter;
            var output = walker.AddComponent<AudioSource>();
            output.playOnAwake = false;
            output.spatialBlend = 0f;
            walker.AddComponent<FootstepPreviewPlayer>().Configure(adapter, steps, output, bank);

            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene, Generated + "/FootstepPreview.unity"))
                throw new InvalidOperationException("Failed to save the local footstep scene.");
        }

        static GameObject Box(string name, Transform parent, Vector3 center, Vector3 size, int layer)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.layer = layer;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = center;
            box.transform.localScale = size;
            return box;
        }

        static Material MaterialFor(string name, Shader shader, Color color)
        {
            string path = Generated + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            material.color = color;
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
#endif
