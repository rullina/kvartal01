#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.TestTools;

namespace Kvartal.Actors.Civilian.Tests
{
    // Author serialized Unity assets once using the exact project editor.
    public sealed class CivilianAuthoring : IPrebuildSetup
    {
        const string Module = "Assets/Kvartal/Actors/Civilian";
        const string Model = Module + "/Model/";
        static readonly (string Human, string Bone)[] Bones =
        {
            ("Hips", "Bip01 Pelvis"),
            ("Spine", "Bip01 Spine"),
            ("Chest", "Bip01 Spine1"),
            ("UpperChest", "Bip01 Spine2"),
            ("Neck", "Bip01 Neck"),
            ("Head", "Bip01 Head"),
            ("LeftShoulder", "Bip01 L Clavicle"),
            ("LeftUpperArm", "Bip01 L UpperArm"),
            ("LeftLowerArm", "Bip01 L Forearm"),
            ("LeftHand", "Bip01 L Hand"),
            ("LeftUpperLeg", "Bip01 L Thigh"),
            ("LeftLowerLeg", "Bip01 L Calf"),
            ("LeftFoot", "Bip01 L Foot"),
            ("LeftToes", "Bip01 L Toe0"),
            ("LeftThumbProximal", "Bip01 L Finger0"),
            ("LeftThumbIntermediate", "Bip01 L Finger01"),
            ("LeftThumbDistal", "Bip01 L Finger02"),
            ("LeftIndexProximal", "Bip01 L Finger1"),
            ("LeftIndexIntermediate", "Bip01 L Finger11"),
            ("LeftIndexDistal", "Bip01 L Finger12"),
            ("LeftMiddleProximal", "Bip01 L Finger2"),
            ("LeftMiddleIntermediate", "Bip01 L Finger21"),
            ("LeftMiddleDistal", "Bip01 L Finger22"),
            ("LeftRingProximal", "Bip01 L Finger3"),
            ("LeftRingIntermediate", "Bip01 L Finger31"),
            ("LeftRingDistal", "Bip01 L Finger32"),
            ("LeftLittleProximal", "Bip01 L Finger4"),
            ("LeftLittleIntermediate", "Bip01 L Finger41"),
            ("LeftLittleDistal", "Bip01 L Finger42"),
            ("RightShoulder", "Bip01 R Clavicle"),
            ("RightUpperArm", "Bip01 R UpperArm"),
            ("RightLowerArm", "Bip01 R Forearm"),
            ("RightHand", "Bip01 R Hand"),
            ("RightUpperLeg", "Bip01 R Thigh"),
            ("RightLowerLeg", "Bip01 R Calf"),
            ("RightFoot", "Bip01 R Foot"),
            ("RightToes", "Bip01 R Toe0"),
            ("RightThumbProximal", "Bip01 R Finger0"),
            ("RightThumbIntermediate", "Bip01 R Finger01"),
            ("RightThumbDistal", "Bip01 R Finger02"),
            ("RightIndexProximal", "Bip01 R Finger1"),
            ("RightIndexIntermediate", "Bip01 R Finger11"),
            ("RightIndexDistal", "Bip01 R Finger12"),
            ("RightMiddleProximal", "Bip01 R Finger2"),
            ("RightMiddleIntermediate", "Bip01 R Finger21"),
            ("RightMiddleDistal", "Bip01 R Finger22"),
            ("RightRingProximal", "Bip01 R Finger3"),
            ("RightRingIntermediate", "Bip01 R Finger31"),
            ("RightRingDistal", "Bip01 R Finger32"),
            ("RightLittleProximal", "Bip01 R Finger4"),
            ("RightLittleIntermediate", "Bip01 R Finger41"),
            ("RightLittleDistal", "Bip01 R Finger42"),
        };

        public void Setup()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(Module + "/CivilianHumanoid.prefab")) return;
            var importer = (ModelImporter)AssetImporter.GetAtPath(Model + "Male_Adult_01.fbx");
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            importer.bakeAxisConversion = true;
            importer.preserveHierarchy = true;
            importer.importAnimation = true;
            importer.importCameras = false;
            importer.importLights = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.SaveAndReimport();

            var genericModel = AssetDatabase.LoadAssetAtPath<GameObject>(importer.assetPath);
            var description = importer.humanDescription;
            description.skeleton = genericModel.GetComponentsInChildren<Transform>(true)
                .Select(bone => new SkeletonBone
                {
                    name = bone.name,
                    position = bone.localPosition,
                    rotation = bone.localRotation,
                    scale = bone.localScale
                }).ToArray();
            description.human = Bones.Select(pair => new HumanBone
            {
                humanName = HumanTrait.BoneName.Single(name => name.Replace(" ", "") == pair.Human),
                boneName = pair.Bone,
                limit = new HumanLimit { useDefaultValues = true }
            }).ToArray();
            description.hasTranslationDoF = false;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.humanDescription = description;
            var clips = importer.defaultClipAnimations;
            if (clips.Length != 2)
                throw new InvalidOperationException("Expected two FBX takes, got " + clips.Length);
            foreach (var clip in clips)
            {
                clip.name = clip.takeName.Split('|').Last();
                clip.loopTime = true;
                clip.loopPose = true;
                clip.lockRootRotation = true;
                clip.lockRootHeightY = true;
                clip.lockRootPositionXZ = true;
                clip.keepOriginalOrientation = true;
                clip.keepOriginalPositionY = false;
                clip.heightFromFeet = true;
                clip.keepOriginalPositionXZ = true;
            }
            importer.clipAnimations = clips;
            foreach (var surface in new[] { "body", "head", "opacity" })
            {
                var material = MakeMaterial(surface);
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "m002_" + surface), material);
            }
            importer.SaveAndReimport();

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(importer.assetPath);
            var animations = AssetDatabase.LoadAllAssetsAtPath(importer.assetPath).OfType<AnimationClip>().ToArray();
            var controller = AnimatorController.CreateAnimatorControllerAtPath(Module + "/CivilianLocomotion.controller");
            controller.AddParameter("GroundSpeed", AnimatorControllerParameterType.Float);
            controller.AddParameter(new AnimatorControllerParameter
            {
                name = "WalkRate", type = AnimatorControllerParameterType.Float, defaultFloat = 1f
            });
            var graph = controller.layers[0].stateMachine;
            var idle = AddState(graph, animations, "rb_m_idle_neutral_01", new Vector3(260, 80));
            var walk = AddState(graph, animations, "rb_m_walk_neutral", new Vector3(510, 80));
            graph.defaultState = idle;
            walk.speedParameter = "WalkRate";
            walk.speedParameterActive = true;
            AddTransition(idle, walk, AnimatorConditionMode.Greater, .08f, .16f);
            AddTransition(walk, idle, AnimatorConditionMode.Less, .04f, .20f);

            var root = new GameObject("CivilianHumanoid");
            try
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
                var animator = instance.GetComponent<Animator>();
                if (!animator || !animator.avatar || !animator.avatar.isValid || !animator.avatar.isHuman)
                    throw new InvalidOperationException("Male_Adult_01 did not import a valid Humanoid Avatar.");
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var serialized = new SerializedObject(root.AddComponent<CivilianVisual>());
                serialized.FindProperty("animator").objectReferenceValue = animator;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, Module + "/CivilianHumanoid.prefab");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }

            AssetDatabase.SaveAssets();
            var output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../test-results/civilian/authoring"));
            Directory.CreateDirectory(output);
            var paths = Directory.GetFiles(Path.GetFullPath(Module + "/Model"), "*.mat*")
                .Concat(new[] { Module + "/CivilianHumanoid.prefab", Module + "/CivilianHumanoid.prefab.meta",
                    Module + "/CivilianLocomotion.controller", Module + "/CivilianLocomotion.controller.meta",
                    importer.assetPath + ".meta" }).Concat(Directory.GetFiles(Path.GetFullPath(Module + "/Model"), "*.jpg.meta"));
            foreach (var path in paths) File.Copy(path, Path.Combine(output, Path.GetFileName(path)), true);
        }

        static AnimatorState AddState(AnimatorStateMachine graph, AnimationClip[] clips, string name, Vector3 position)
        {
            var state = graph.AddState(name, position);
            state.motion = clips.Single(clip => clip.name == name);
            state.iKOnFeet = true;
            state.writeDefaultValues = false;
            return state;
        }

        static void AddTransition(AnimatorState from, AnimatorState to,
            AnimatorConditionMode mode, float threshold, float duration)
        {
            var transition = from.AddTransition(to);
            transition.hasExitTime = false;
            transition.hasFixedDuration = true;
            transition.duration = duration;
            transition.AddCondition(mode, threshold, "GroundSpeed");
        }

        static Material MakeMaterial(string surface)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            bool cutout = surface == "opacity";
            material.SetFloat("_Smoothness", surface == "head" ? .38f : .18f);
            string colour = Model + "m002_" + surface + "_color" + (cutout ? ".png" : ".jpg");
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(colour));
            if (cutout)
            {
                material.EnableKeyword("_ALPHATEST_ON");
                material.SetFloat("_AlphaClip", 1);
                material.SetFloat("_Cutoff", .45f);
                material.SetFloat("_Cull", 0);
                material.doubleSidedGI = true;
                material.renderQueue = 2450;
                material.SetOverrideTag("RenderType", "TransparentCutout");
            }
            else
            {
                string normal = Model + "m002_" + surface + "_normal.jpg";
                var textureImporter = (TextureImporter)AssetImporter.GetAtPath(normal);
                textureImporter.textureType = TextureImporterType.NormalMap;
                textureImporter.SaveAndReimport();
                material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normal));
                material.SetFloat("_BumpScale", .8f);
                material.EnableKeyword("_NORMALMAP");
            }
            AssetDatabase.CreateAsset(material, Model + "m002_" + surface + ".mat");
            return material;
        }
    }
}
#endif
