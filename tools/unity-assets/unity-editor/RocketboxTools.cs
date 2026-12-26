// U-02 configures Rocketbox imports in Unity and checks Humanoid avatars.
// Place in Assets/Kvartal/**/Editor/ (U-00 creates Editor). Untested because Unity was unavailable in the cloud.
//
// Import and validation steps
//  1. AssetPostprocessor sets every .fbx under .../characters/... to Humanoid with an Avatar from that model.
//     It skips animation import (ClipImporter reads clips from JSON) and automatic materials
//     (MaterialsFromTable builds them from rocketbox.json).
//  2. Kvartal/Assets/Проверить аватары Rocketbox checks that Unity built a valid Humanoid and that the bones
//     match the map in rocketbox.json from tools/unity-assets/rocketbox.py.
//  3. If Unity maps bones incorrectly, apply the explicit Humanoid mapping with Kvartal/Assets/Применить явную карту Humanoid.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Kvartal.Assets.Editor
{
    [Serializable] public class HumanEntry { public string human; public string bone; }

    [Serializable]
    public class MaterialEntry
    {
        public string name, albedo, normal;
        public float roughness, smoothness, normal_scale, alpha_cutoff;
        public bool cutout, double_sided;
    }

    [Serializable] public class ModelEntry { public string model, fbx; public MaterialEntry[] materials; public string[] problems; }

    [Serializable] public class RocketboxTable { public HumanEntry[] humanoid_list; public ModelEntry[] models; }

    public class RocketboxImportSettings : AssetPostprocessor
    {
        public static bool IsRocketbox(string path)
        {
            path = path.Replace('\\', '/');
            return path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)
                && path.IndexOf("/characters/", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        void OnPreprocessModel()
        {
            if (!IsRocketbox(assetPath)) return;
            var importer = (ModelImporter)assetImporter;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
        }
    }

    public static class RocketboxTools
    {
        // Place rocketbox.json from tools/unity-assets/rocketbox.py in the project or pass -rocketbox <path>.
        public static string TablePath = "Assets/Kvartal/Assets/rocketbox.json";

        public static RocketboxTable LoadTable()
        {
            var path = TablePath;
            var arg = CommandLineArg("-rocketbox");
            if (!string.IsNullOrEmpty(arg)) path = arg;
            return JsonUtility.FromJson<RocketboxTable>(File.ReadAllText(path));
        }

        public static string CommandLineArg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }

        static IEnumerable<string> CharacterFbx()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Model"))
            {
                var p = AssetDatabase.GUIDToAssetPath(guid);
                if (RocketboxImportSettings.IsRocketbox(p)) yield return p;
            }
        }

        [MenuItem("Kvartal/Assets/Проверить аватары Rocketbox")]
        public static void CheckAvatars()
        {
            var table = LoadTable();
            int bad = 0, total = 0;
            foreach (var path in CharacterFbx())
            {
                total++;
                Avatar avatar = null;
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path)) if (o is Avatar a) avatar = a;
                if (avatar == null || !avatar.isValid || !avatar.isHuman)
                {
                    Debug.LogError("[Rocketbox] avatar is not Humanoid: " + path);
                    bad++;
                    continue;
                }
                var mapped = new Dictionary<string, string>();
                foreach (var hb in avatar.humanDescription.human) mapped[hb.humanName] = hb.boneName;
                foreach (var e in table.humanoid_list)
                {
                    // Unity humanDescription names contain spaces ("Left Upper Arm"). Ignore spaces when comparing.
                    string found = null;
                    foreach (var kv in mapped)
                        if (kv.Key.Replace(" ", "") == e.human) { found = kv.Value; break; }
                    if (found != null && found != e.bone)
                    {
                        Debug.LogWarning("[Rocketbox] " + path + ": " + e.human + " -> " + found + ", expected " + e.bone);
                        bad++;
                    }
                }
            }
            Debug.Log("[Rocketbox] models checked: " + total + ", mismatches: " + bad);
            if (Application.isBatchMode) EditorApplication.Exit(bad == 0 && total > 0 ? 0 : 1);
        }

        [MenuItem("Kvartal/Assets/Применить явную карту Humanoid")]
        public static void ApplyExplicitMap()
        {
            var table = LoadTable();
            foreach (var path in CharacterFbx())
            {
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var skeleton = new List<SkeletonBone>();
                foreach (var t in model.GetComponentsInChildren<Transform>(true))
                    skeleton.Add(new SkeletonBone { name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale });
                var human = new List<HumanBone>();
                foreach (var e in table.humanoid_list)
                    human.Add(new HumanBone { humanName = HumanName(e.human), boneName = e.bone, limit = new HumanLimit { useDefaultValues = true } });
                var d = importer.humanDescription;
                d.human = human.ToArray();
                d.skeleton = skeleton.ToArray();
                importer.humanDescription = d;
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.SaveAndReimport();
            }
        }

        // Convert "LeftUpperArm" to "Left Upper Arm" for HumanTrait.BoneName.
        static string HumanName(string pascal)
        {
            foreach (var n in HumanTrait.BoneName)
                if (n.Replace(" ", "") == pascal) return n;
            return pascal;
        }
    }
}
