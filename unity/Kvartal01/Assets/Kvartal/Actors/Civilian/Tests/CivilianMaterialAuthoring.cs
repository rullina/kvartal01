#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Kvartal.Actors.Civilian.Tests
{
    public sealed class CivilianMaterialAuthoring : IPrebuildSetup
    {
        const string Module = "Assets/Kvartal/Actors/Civilian";
        const string Model = Module + "/Model/";
        const string Prefab = Module + "/CivilianHumanoid.prefab";

        public void Setup()
        {
            var root = PrefabUtility.LoadPrefabContents(Prefab);
            try
            {
                var skin = root.GetComponentInChildren<SkinnedMeshRenderer>();
                Debug.Log("I-21 material references before authoring: " +
                    string.Join(", ", skin.sharedMaterials.Select(AssetDatabase.GetAssetPath)));
                skin.sharedMaterials = skin.sharedMaterials.Select(material => MakeMaterial(material.name)).ToArray();
                PrefabUtility.RecordPrefabInstancePropertyModifications(skin);
                PrefabUtility.SaveAsPrefabAsset(root, Prefab);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            AssetDatabase.SaveAssets();
            var output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../test-results/civilian/authoring"));
            Directory.CreateDirectory(output);
            var project = Path.GetDirectoryName(Application.dataPath);
            File.Copy(Path.Combine(project, Prefab), Path.Combine(output, Path.GetFileName(Prefab)), true);
            foreach (string path in Directory.GetFiles(Path.Combine(project, Model), "*.mat"))
                File.Copy(path, Path.Combine(output, Path.GetFileName(path)), true);
        }

        static Material MakeMaterial(string name)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(Model + name + ".mat");
            bool cutout = name == "m002_opacity";
            string colourPath = Model + name + "_color" + (cutout ? ".png" : ".jpg");
            var colour = AssetDatabase.LoadAssetAtPath<Texture2D>(colourPath);
            if (!colour) throw new FileNotFoundException(colourPath);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(colour, out _, out long textureId);
            Debug.Log($"I-21 {name} texture local ID {textureId}; existing BaseMap {mat.GetTexture("_BaseMap")}");
            mat.SetTexture("_BaseMap", colour);
            mat.SetTexture("_MainTex", colour);
            if (!cutout)
            {
                var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(Model + name + "_normal.jpg");
                if (!normal) throw new FileNotFoundException(name + "_normal.jpg");
                mat.SetTexture("_BumpMap", normal);
                mat.EnableKeyword("_NORMALMAP");
            }
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssetIfDirty(mat);
            return mat;
        }
    }
}
#endif
