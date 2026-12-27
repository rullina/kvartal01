using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Kvartal.FpsViewmodelLab
{
    public static class FpsViewmodelLabScene
    {
        private const string Local = "Assets/FpsViewmodelLabLocal";
        private const string Pro = Local + "/Pro";
        private const string Knife = Local + "/Knife";
        private const string Generated = Local + "/Generated";
        private const string ScenePath = Generated + "/FpsViewmodelLab.unity";
        private const string Arms = Pro + "/Character/SK_Arms_Mono.fbx";
        private const string KnifeHands = Knife + "/Character/Animations/AS_Hands_";
        private const string KnifeClips = Knife + "/Weapon/Animations/AS_Knife_";

        [MenuItem("Kvartal 01/FPS Lab/Build and open scene")]
        public static void Create()
        {
            var assets = new LabAssets();
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Build(assets);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException($"Could not save {ScenePath}.");
            Debug.Log($"FPS lab ready for Play Mode: {ScenePath}");
        }

        public static void BuildWin64()
        {
            const string output = "Build/FpsViewmodelLab/Win64/Kvartal01FpsLab.exe";
            var arguments = Environment.GetCommandLineArgs();
            var revisionIndex = Array.IndexOf(arguments, "-kvFpsLabSource");
            var revision = revisionIndex >= 0 && revisionIndex + 1 < arguments.Length
                ? arguments[revisionIndex + 1]
                : "local";

            Create();
            var directory = Path.GetDirectoryName(output);
            Directory.CreateDirectory(directory);
            var summary = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = output,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.StrictMode
            }).summary;
            if (summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"FPS lab Win64 build: {summary.result}, errors: {summary.totalErrors}.");

            var credits = Path.GetFullPath(Path.Combine(Application.dataPath, "../../..", "credits/fps-viewmodel-lab.md"));
            File.Copy(credits, Path.Combine(directory, "credits.md"), true);
            File.WriteAllText(Path.Combine(directory, "build.txt"),
                $"Win64 Succeeded — {ScenePath} sha={revision} Unity={Application.unityVersion}\n");
        }

        /// <summary>The same hands and weapons as a prefab for a host room: no camera, lights or HUD.</summary>
        public static void SaveRoomRig(string prefabPath)
        {
            var assets = new LabAssets();
            assets.Items[2].attacks = Enumerable.Range(0, 4).Select(assets.KnifeSwing).ToArray();
            MakePlayable(assets.Items);
            // Unity cannot open an additive scene while the courtyard is still untitled.
            // Build only the model tree, without the stand camera, lights or ambient settings.
            var root = new GameObject("FPS Viewmodel Lab");
            try
            {
                ConfigureRig(root, assets, null);
                root.GetComponent<FpsViewmodelLab>().ConfigureForRoom(PreviewEye);
                Directory.CreateDirectory(Path.GetDirectoryName(prefabPath));
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath, out var saved);
                if (!saved) throw new IOException($"Could not save {prefabPath}.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // SampleAnimation needs an Animator for generic clips in a Player, even for .anim fire clips.
        // Copy only transform channels. Never modify the original clip or invoke its events.
        public static AnimationClip BakeTransformClip(AnimationClip source)
        {
            if (!source || source.humanMotion || source.length <= 0f)
                throw new InvalidDataException("Expected a nonempty, non-humanoid first-person clip.");
            var copy = new AnimationClip { name = source.name, legacy = true, frameRate = source.frameRate };
            try
            {
                foreach (var binding in AnimationUtility.GetCurveBindings(source))
                    if (binding.type == typeof(Transform))
                        copy.SetCurve(binding.path, typeof(Transform), binding.propertyName,
                            AnimationUtility.GetEditorCurve(source, binding));
                copy.EnsureQuaternionContinuity();
                if (copy.empty || copy.length <= 0f)
                    throw new InvalidDataException($"Missing transform motion in {source.name}.");
                return copy;
            }
            catch
            {
                Object.DestroyImmediate(copy);
                throw;
            }
        }

        private static void MakePlayable(FpsViewmodelLab.Item[] items)
        {
            if (!AssetDatabase.IsValidFolder(Generated))
                AssetDatabase.CreateFolder(Local, "Generated");
            var copies = new System.Collections.Generic.Dictionary<AnimationClip, AnimationClip>();
            AnimationClip Copy(AnimationClip clip)
            {
                if (!clip || clip.legacy) return clip;
                if (copies.TryGetValue(clip, out var copy)) return copy;
                copy = BakeTransformClip(clip);
                AssetDatabase.CreateAsset(copy, AssetDatabase.GenerateUniqueAssetPath(
                    Generated + "/Room_" + copies.Count + ".anim"));
                copies.Add(clip, copy);
                return copy;
            }
            foreach (var item in items)
            {
                var motions = new[] { item.idle, item.primary, item.secondary, item.emptyReload }
                    .Concat(item.attacks ?? Array.Empty<FpsViewmodelLab.Motion>());
                foreach (var motion in motions.Where(m => m != null))
                {
                    motion.hands = Copy(motion.hands);
                    motion.weapon = Copy(motion.weapon);
                }
            }
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Kvartal 01/FPS Lab/Verify imports")]
        public static void ValidateImport()
        {
            _ = new LabAssets();
            Debug.Log("FPS lab imported the source models, rigs, clips, materials and sounds.");
        }

        private static readonly Vector3 PreviewEye = new Vector3(0.012f, 1.654f, 0.06f);

        private static GameObject Build(LabAssets assets)
        {
            if (!AssetDatabase.IsValidFolder(Generated))
                AssetDatabase.CreateFolder(Local, "Generated");

            var root = new GameObject("FPS Viewmodel Lab");
            var camera = NewChild(root.transform, "Preview Camera").AddComponent<Camera>();
            camera.transform.localPosition = PreviewEye;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.145f, 0.165f, 0.19f);
            camera.nearClipPlane = 0.015f;
            camera.farClipPlane = 25f;
            camera.fieldOfView = 80f;
            camera.gameObject.AddComponent<AudioListener>();

            AddLight(root.transform, "Key", new Vector3(35f, 35f, 0f), new Color(1f, 0.94f, 0.86f), 1.65f);
            AddLight(root.transform, "Fill", new Vector3(10f, -72f, 0f), new Color(0.73f, 0.84f, 1f), 0.95f);
            AddLight(root.transform, "Rim", new Vector3(28f, 157f, 0f), new Color(0.90f, 0.95f, 1f), 0.70f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.43f, 0.46f, 0.51f);

            ConfigureRig(root, assets, camera);
            return root;
        }

        private static void ConfigureRig(GameObject root, LabAssets assets, Camera camera)
        {
            var hands = Model(assets.Hands, root.transform, "KINEMATION Arms");
            var gunMount = NewChild(Find(hands, "ik_hand_gun"), "Gun Mount").transform;
            var pistol = Model(assets.Pistol, gunMount, "M1911");
            var carbine = Model(assets.Carbine, gunMount, "AKX200");
            ApplyCarbineMaterial(carbine);

            var source = Model(assets.KnifeRig, root.transform, "Knife Source Rig");
            foreach (var renderer in source.GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
            var socket = Find(source, "weapon_r");
            var knifeMount = NewChild(root.transform, "Knife Mount").transform;
            var knife = Model(assets.KnifeModel, knifeMount, "Dubinin knife");
            var material = KnifeMaterial();
            foreach (var renderer in knife.GetComponentsInChildren<Renderer>(true))
                renderer.sharedMaterials = Enumerable.Repeat(material, renderer.sharedMaterials.Length).ToArray();

            var audio = root.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 0f;
            audio.volume = 0.65f;
            assets.Items[0].weapon = pistol;
            assets.Items[1].weapon = carbine;
            assets.Items[2].weapon = knife;
            carbine.SetActive(false);
            knife.SetActive(false);
            root.AddComponent<FpsViewmodelLab>().Configure(hands, source, socket, knifeMount,
                camera, audio, assets.Items);
        }

        private static void ApplyCarbineMaterial(GameObject carbine)
        {
            var mesh = Find(carbine, "AK-200").GetComponent<SkinnedMeshRenderer>();
            var materials = mesh.sharedMaterials;
            // The supplied AK prefab replaces FBX Default Material 6 with M_Finish.
            const int finishSlot = 6;
            if (materials.Length != finishSlot + 1)
                throw new InvalidDataException("AKX200: material layout changed.");
            materials[finishSlot] = Load<Material>(Pro + "/Animations/AK/Weapon/Materials_URP/M_Finish.mat");
            mesh.sharedMaterials = materials;
        }

        private static Material KnifeMaterial()
        {
            const string materialPath = Generated + "/Knife.mat";
            const string maskPath = Generated + "/KnifeMask.asset";
            const string textures = Knife + "/Weapon/Textures/2k/T_ViperFANG_2k_";
            var mask = AssetDatabase.LoadAssetAtPath<Texture2D>(maskPath);
            if (!mask)
            {
                mask = new Texture2D(2, 2, TextureFormat.RGBA32, true, true);
                var png = File.ReadAllBytes(textures + "OcclusionRoughnessMetallic.png");
                if (!ImageConversion.LoadImage(mask, png))
                {
                    Object.DestroyImmediate(mask);
                    throw new InvalidDataException("Could not read the knife ORM texture.");
                }

                var pixels = mask.GetPixels32();
                for (var i = 0; i < pixels.Length; i++)
                {
                    var orm = pixels[i];
                    // URP Lit reads metallic in R, occlusion in G and smoothness in A.
                    pixels[i] = new Color32(orm.b, orm.r, 0, (byte)(255 - orm.g));
                }
                mask.SetPixels32(pixels);
                mask.Apply(true, false);
                AssetDatabase.CreateAsset(mask, maskPath);
            }

            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (!material)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, materialPath);
            }
            material.SetTexture("_BaseMap", Load<Texture2D>(textures + "BaseColor.png"));
            material.SetTexture("_BumpMap", Load<Texture2D>(textures + "Normal.png"));
            material.SetTexture("_MetallicGlossMap", mask);
            material.SetTexture("_OcclusionMap", mask);
            material.SetFloat("_Smoothness", 1f);
            material.EnableKeyword("_NORMALMAP");
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.EnableKeyword("_OCCLUSIONMAP");
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets();
            return material;
        }

        private static GameObject Model(GameObject asset, Transform parent, string name)
        {
            var model = Object.Instantiate(asset, parent, false);
            model.name = name;
            model.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (var animator in model.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
            foreach (var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                renderer.updateWhenOffscreen = true;
            return model;
        }

        private static GameObject NewChild(Transform parent, string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            return child;
        }

        private static void AddLight(Transform parent, string name, Vector3 rotation, Color color, float intensity)
        {
            var light = NewChild(parent, name).AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.transform.localRotation = Quaternion.Euler(rotation);
        }

        private static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!asset)
                throw new InvalidDataException($"Missing {path}. Stage the packages with tools/fps-viewmodel-lab/stage.py.");
            return asset;
        }

        private static Transform Find(GameObject model, string name)
        {
            var matches = model.GetComponentsInChildren<Transform>(true).Where(t => t.name == name).ToArray();
            if (matches.Length != 1)
                throw new InvalidDataException($"{model.name}: expected one {name} bone, found {matches.Length}.");
            return matches[0];
        }

        private static AnimationClip Clip(string path, GameObject model)
        {
            var clips = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                .Where(clip => !clip.name.StartsWith("__preview__", StringComparison.Ordinal)).ToArray();
            if (clips.Length != 1 || clips[0].length <= 0f)
                throw new InvalidDataException($"{path}: expected one nonempty clip.");

            var clip = clips[0];
            var bindings = AnimationUtility.GetCurveBindings(clip).Where(b => b.type == typeof(Transform)).ToArray();
            // Pro reloads also key the demo's auxiliary camera bone. The lab has its own camera.
            var auxiliaryCameraPath = AssetDatabase.GetAssetPath(model) == Arms ? "root/camera_bone" : null;
            var missing = bindings.Select(b => b.path).Distinct()
                .Where(p => p.Length != 0 && p != auxiliaryCameraPath && !model.transform.Find(p)).ToArray();
            if (bindings.Length == 0 || missing.Length != 0)
                throw new InvalidDataException($"{clip.name} → {model.name}: incompatible animation paths {string.Join(", ", missing)}.");
            return clip;
        }

        private static void CheckMaterials(GameObject model, params string[] expected)
        {
            var materials = model.GetComponentsInChildren<Renderer>(true)
                .SelectMany(renderer => renderer.sharedMaterials).Where(material => material).ToArray();
            foreach (var name in expected)
            {
                if (!materials.Any(m => m.name == name && m.shader && m.shader.name == "Universal Render Pipeline/Lit"))
                    throw new InvalidDataException($"{model.name}: missing material {name}.");
            }
        }

        private sealed class LabAssets
        {
            public readonly GameObject Hands;
            public readonly GameObject Pistol;
            public readonly GameObject Carbine;
            public readonly GameObject KnifeRig;
            public readonly GameObject KnifeModel;
            public readonly FpsViewmodelLab.Item[] Items;

            public LabAssets()
            {
                if (GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset ||
                    !Shader.Find("Universal Render Pipeline/Lit"))
                    throw new InvalidOperationException("Enable URP to use the FPS lab.");

                Hands = Load<GameObject>(Arms);
                Pistol = Load<GameObject>(Pro + "/Animations/M1911/Weapon/M1911.FBX");
                Carbine = Load<GameObject>(Pro + "/Animations/AK/Weapon/AK-200.FBX");
                KnifeRig = Load<GameObject>(KnifeHands + "idle.fbx");
                // The animated export contains the same blade and the control hierarchy the clips key.
                KnifeModel = Load<GameObject>(KnifeClips + "idle.fbx");

                CheckMaterials(Hands, "M_Cloth", "M_Glove", "M_Arm");
                CheckMaterials(Pistol, "chromed", "finish", "wood");
                CheckMaterials(Carbine, "M_Finish", "M_Polymer_Furniture");
                if (KnifeModel.GetComponentsInChildren<Renderer>(true).Length == 0)
                    throw new InvalidDataException("The knife has no visible mesh.");

                Find(Hands, "ik_hand_gun");
                Find(Hands, "index_01_r");
                Find(KnifeRig, "weapon_r");
                if (!KnifeModel.transform.Find("body/spin"))
                    throw new InvalidDataException("Could not find the center of the knife’s body/spin ring.");
                foreach (var wrist in new[] { "hand_l", "hand_r" })
                {
                    Find(Hands, wrist);
                    Find(KnifeRig, wrist);
                }

                Items = new[]
                {
                    Gun("M1911", "M1911", "M1911", Pistol, "M1911",
                        "X18/S_X18_01_Sounds.WAV", "M1911/S_M1911_Reload_Tac.wav", "M1911/S_M1911_Reload_Empty.wav",
                        450f, 4f),
                    Gun("AKX200", "AK", "AKX", Carbine, "AKX200",
                        "AK/S_AKX200_Shot_0.WAV", "AK/S_AKX200_Reload_Tac_Full.WAV", "AK/S_AKX200_Reload_Empty_Full.WAV",
                        600f, 3f, automatic: true),
                    new FpsViewmodelLab.Item
                    {
                        label = "Dubinin knife",
                        usesKnifeRig = true,
                        idle = KnifeMotion("idle"),
                        primary = KnifeMotion("draw")
                    }
                };
            }

            private FpsViewmodelLab.Item Gun(string label, string directory, string name, GameObject model,
                string emptyName, string shot, string reload, string empty, float roundsPerMinute, float recoil,
                bool automatic = false)
            {
                Find(model, "Root");
                var folder = $"{Pro}/Animations/{directory}";
                FpsViewmodelLab.Motion Motion(string action, string weaponName, string sound = null)
                {
                    return new FpsViewmodelLab.Motion
                    {
                        hands = Clip($"{folder}/Character/A_FP_{name}_{action}.anim", Hands),
                        weapon = Clip($"{folder}/Weapon/A_W_{weaponName}_{action}.FBX", model),
                        sound = sound == null ? null : Load<AudioClip>($"{Pro}/SFX/{sound}")
                    };
                }

                return new FpsViewmodelLab.Item
                {
                    label = label,
                    automatic = automatic,
                    idle = Motion("Idle", name),
                    primary = new FpsViewmodelLab.Motion
                    {
                        weapon = Clip($"{folder}/Weapon/A_W_{name}_Fire.anim", model),
                        sound = Load<AudioClip>($"{Pro}/SFX/{shot}"),
                        recoilDegrees = recoil,
                        minimumDuration = 60f / roundsPerMinute
                    },
                    secondary = Motion("Reload_Tac", name, reload),
                    emptyReload = Motion("Reload_Empty", emptyName, empty)
                };
            }

            public FpsViewmodelLab.Motion KnifeSwing(int index) => new FpsViewmodelLab.Motion
            {
                hands = Clip(KnifeHands + "swing_" + index + ".fbx", KnifeRig),
                sound = Load<AudioClip>(Knife + "/Weapon/Audio/SW_Swing_" + index + ".WAV")
            };

            private FpsViewmodelLab.Motion KnifeMotion(string action)
            {
                return new FpsViewmodelLab.Motion
                {
                    hands = Clip(KnifeHands + action + ".fbx", KnifeRig),
                    weapon = Clip(KnifeClips + action + ".fbx", KnifeModel)
                };
            }
        }
    }
}
