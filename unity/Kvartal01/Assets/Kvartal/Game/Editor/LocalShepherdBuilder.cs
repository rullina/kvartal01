using System;
using System.Linq;
using Kvartal.Game.PredatorArt;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Build;
using UnityEngine;
using Object = UnityEngine.Object;
using Motion = Kvartal.Game.PredatorArt.ShepherdPresentation.Motion;

namespace Kvartal.Game.Editor
{
    // Invoked only by the local art build. Never alter the supplied model or importer settings.
    public static class LocalShepherdBuilder
    {
        const string Root = "Assets/Red_Deer/Dogs/Shepherd/Dog/";
        const string Model = Root + "FBX/Shepherd.fbx";
        const string Animation = Root + "FBX/Anim/Shepherd_anim_IP.fbx";
        const string Folder = "Assets/Resources/LocalShepherd";
        public const string Output = "Assets/Resources/" + ShepherdPresentation.Key + ".prefab";

        [MenuItem("Kvartal/Local art/Build staged Shepherd")]
        public static void Build()
        {
            var model = Require<GameObject>(Model);
            if (AssetDatabase.AssetPathToGUID(Model) != "8574e577127e57c44a30f6a770e7c9fc")
                throw new BuildFailedException("Restore the staged Shepherd mesh and original .meta.");
            var avatar = AssetDatabase.LoadAllAssetsAtPath(Model).OfType<Avatar>().FirstOrDefault(a => a.isValid);
            var importer = AssetImporter.GetAtPath(Animation) as ModelImporter;
            if (!avatar || avatar.isHuman || !importer || importer.animationType != ModelImporterAnimationType.Generic ||
                importer.sourceAvatar != avatar)
                throw new BuildFailedException("Shepherd requires the mesh Generic avatar and the original IP animation .meta.");

            if (!AssetDatabase.IsValidFolder("Assets/Resources"))
                AssetDatabase.CreateFolder("Assets", "Resources");
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder("Assets/Resources", "LocalShepherd");
            var controller = BuildController();
            var material = Coat();
            var holder = new GameObject("Shepherd");
            try
            {
                var fit = new GameObject("Ground alignment").transform;
                fit.SetParent(holder.transform, false);
                var modelRoot = Object.Instantiate(model, fit, false);
                modelRoot.name = model.name;
                var animator = modelRoot.GetComponent<Animator>() ?? modelRoot.AddComponent<Animator>();
                animator.avatar = avatar;
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var skins = modelRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                if (skins.Length == 0 || skins.Any(s => !s.sharedMesh || s.bones.Length == 0) ||
                    modelRoot.GetComponentInChildren<Collider>(true))
                    throw new BuildFailedException("Expected a skinned Shepherd mesh without gameplay colliders.");
                foreach (var skin in skins)
                {
                    skin.sharedMaterials = Enumerable.Repeat(material, skin.sharedMesh.subMeshCount).ToArray();
                    skin.updateWhenOffscreen = true;
                }
                Fit(fit, skins.OrderByDescending(s => s.sharedMesh.vertexCount).First());
                if (!PrefabUtility.SaveAsPrefabAsset(holder, Output))
                    throw new BuildFailedException("Could not save " + Output);
                AssetDatabase.SaveAssets();
                Debug.Log($"KV-SHEPHERD BUILD resource={ShepherdPresentation.Key} skins={skins.Length} " +
                    $"avatar={avatar.name} clips={controller.animationClips.Length} cutout={material.GetFloat("_Cutoff"):F2}");
            }
            finally { Object.DestroyImmediate(holder); }
        }

        static T Require<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!asset) throw new BuildFailedException("Missing staged Shepherd asset " + path);
            return asset;
        }

        static Material Coat()
        {
            const string path = Folder + "/K01 Shepherd coat.mat";
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) throw new BuildFailedException("Shepherd requires URP Lit.");
            var coat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!coat)
            {
                coat = new Material(shader);
                AssetDatabase.CreateAsset(coat, path);
            }
            coat.name = "K01 Shepherd coat";
            coat.shader = shader;
            const string textures = Root + "Textures/Shepherd_";
            coat.SetTexture("_BaseMap", Require<Texture2D>(textures + "Albedo1.tif"));
            coat.SetTexture("_BumpMap", Require<Texture2D>(textures + "Normal.tif"));
            coat.SetTexture("_MetallicGlossMap", Require<Texture2D>(textures + "Metallic.tif"));
            coat.SetColor("_BaseColor", Color.white);
            coat.SetFloat("_Surface", 0);
            coat.SetFloat("_AlphaClip", 1);
            coat.SetFloat("_Cutoff", .35f);
            coat.SetFloat("_Cull", 0);
            coat.SetFloat("_Smoothness", .35f);
            coat.SetFloat("_ZWrite", 1);
            coat.SetOverrideTag("RenderType", "TransparentCutout");
            coat.EnableKeyword("_ALPHATEST_ON");
            coat.EnableKeyword("_NORMALMAP");
            coat.EnableKeyword("_METALLICSPECGLOSSMAP");
            coat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            EditorUtility.SetDirty(coat);
            return coat;
        }

        static AnimatorController BuildController()
        {
            const string path = Folder + "/Shepherd.controller";
            var clips = AssetDatabase.LoadAllAssetsAtPath(Animation).OfType<AnimationClip>()
                .Where(c => !c.legacy && c.length > 0 && !c.name.StartsWith("__preview__", StringComparison.Ordinal))
                .OrderBy(c => c.name, StringComparer.Ordinal).ToArray();
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (!controller) controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            var layer = controller.layers[0].stateMachine;
            foreach (Motion motion in Enum.GetValues(typeof(Motion)))
            {
                string name = motion.ToString();
                var clip = clips.FirstOrDefault(c => Matches(motion, c.name));
                if (!clip)
                    throw new BuildFailedException($"Missing Shepherd {motion} motion in {Animation}. " +
                        string.Join(", ", clips.Select(c => c.name)));
                var state = layer.states.Select(s => s.state).FirstOrDefault(s => s.name == name) ??
                    layer.AddState(name, new Vector3(260, 80 * (int)motion, 0));
                bool loop = motion == Motion.Idle || motion == Motion.Walk || motion == Motion.Run;
                if (clip.isLooping != loop)
                    throw new BuildFailedException($"Restore authored Shepherd loop settings for {clip.name}.");
                state.motion = clip;
                state.speed = motion switch
                {
                    // Bark contains several calls over 110 frames. Play the first at natural speed.
                    Motion.Bark => 1,
                    Motion.Bite => clip.length / .38f,
                    Motion.Hit => clip.length / .27f,
                    _ => 1
                };
                if (motion == Motion.Idle) layer.defaultState = state;
                EditorUtility.SetDirty(state);
                Debug.Log($"KV-SHEPHERD CLIP state={name} source={clip.name} seconds={clip.length:F3} loop={loop}");
            }
            EditorUtility.SetDirty(controller);
            return controller;
        }

        public static bool Matches(Motion motion, string clip)
        {
            string take = clip.Substring(clip.LastIndexOf('|') + 1).Trim().ToLowerInvariant();
            return motion switch
            {
                Motion.Idle => take == "idle_1",
                Motion.Walk => take == "walk_f_ip",
                Motion.Run => take == "run_f_ip",
                Motion.Bark => take == "bark",
                Motion.Bite => take == "attack_bite_ip",
                Motion.Hit => take == "hit_f",
                Motion.Death => take == "death_l",
                _ => false
            };
        }

        // Fit the standing bind mesh once. Its high end is the ears, independent of FBX axis conversion.
        static void Fit(Transform model, SkinnedMeshRenderer skin)
        {
            var sample = new Mesh();
            try
            {
                skin.BakeMesh(sample);
                var points = sample.vertices;
                if (points.Length == 0) throw new BuildFailedException("Empty Shepherd bind mesh.");
                var bounds = new Bounds(skin.transform.TransformPoint(points[0]), Vector3.zero);
                for (int i = 0; i < points.Length; i++)
                {
                    points[i] = skin.transform.TransformPoint(points[i]);
                    bounds.Encapsulate(points[i]);
                }
                if (bounds.size.y < .001f) throw new BuildFailedException("Degenerate Shepherd bounds.");
                bool alongX = bounds.size.x > bounds.size.z;
                float sign = 0;
                foreach (var p in points)
                    if (p.y > bounds.max.y - bounds.size.y * .09f)
                        sign += alongX ? p.x - bounds.center.x : p.z - bounds.center.z;
                var forward = (alongX ? Vector3.right : Vector3.forward) * Mathf.Sign(sign);
                var rotation = Quaternion.FromToRotation(forward, Vector3.forward);
                // For opposite axes use a horizontal half-turn so the dog remains upright.
                if (forward == Vector3.back) rotation = Quaternion.Euler(0, 180, 0);
                float scale = .76f / bounds.size.y;
                model.localRotation = rotation * model.localRotation;
                model.localScale *= scale;
                var center = rotation * (bounds.center * scale);
                float nose = .5f * (alongX ? bounds.size.x : bounds.size.z) * scale;
                model.localPosition = rotation * (model.localPosition * scale) - center +
                    new Vector3(0, .38f, .65f - nose);
                Debug.Log($"KV-SHEPHERD FIT source={bounds.size:F3} forward={forward} scale={scale:F4}");
            }
            finally { Object.DestroyImmediate(sample); }
        }
    }
}
