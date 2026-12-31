using System.IO;
using System.Linq;
using Kvartal.DemoPistol.Editor;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kvartal.DemoRange.Editor
{
    // Only the local build calls this. Never change the vendor importer or include the other LODs.
    public static class LocalArrowBuilder
    {
        const string Root = "Assets/PolymindGames/STP";
        const string Folder = Root + "/Art/Models/Wieldables/Projectiles/Arrows/";
        const string Model = Folder + "Arrows.fbx";
        const string Output = Root + "/Resources/Kvartal/LocalArrow.prefab";
        const string Guid = "d48dd6cd9c4bd224899ae5b1075cfef7";
        const long WoodenLod0 = 8216945100838204255L;

        public static void Build()
        {
            var mesh = AssetDatabase.LoadAllAssetsAtPath(Model).OfType<Mesh>().SingleOrDefault(m =>
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(m, out string guid, out long id) &&
                guid == Guid && id == WoodenLod0);
            if (!mesh || mesh.subMeshCount != 1)
                throw new InvalidDataException($"Missing WoodenArrow_LOD0 {Guid}/{WoodenLod0} in {Model}.");

            const string path = Folder + "Materials/Arrows.mat";
            var finish = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!finish || AssetDatabase.AssetPathToGUID(path) != "1a9a9040d543b3243bc1fd97a443df4d" ||
                !finish.shader || finish.shader.name != "Universal Render Pipeline/Lit" ||
                !finish.GetTexture("_BaseMap") || !finish.GetTexture("_BumpMap"))
                throw new InvalidDataException($"Stage the world arrow material and both maps at {path}.");

            var root = new GameObject("LocalArrow");
            try
            {
                var child = new GameObject("WoodenArrow_LOD0");
                child.transform.SetParent(root.transform, false);
                child.AddComponent<MeshFilter>().sharedMesh = mesh;
                child.AddComponent<MeshRenderer>().sharedMaterial = finish;
                var vertices = ArrowAlignment.Read(mesh);
                ArrowAlignment.Fit(vertices, out var tip, out var axis, out float scale);
                var rotation = Quaternion.FromToRotation(axis, Vector3.forward);
                child.transform.localRotation = rotation;
                child.transform.localScale = Vector3.one * scale;
                child.transform.localPosition = rotation * (-tip * scale);

                if (!AssetDatabase.IsValidFolder(Root + "/Resources"))
                    AssetDatabase.CreateFolder(Root, "Resources");
                if (!AssetDatabase.IsValidFolder(Root + "/Resources/Kvartal"))
                    AssetDatabase.CreateFolder(Root + "/Resources", "Kvartal");
                var saved = PrefabUtility.SaveAsPrefabAsset(root, Output);
                if (!saved || saved.transform.childCount != 1 ||
                    saved.GetComponentInChildren<MeshFilter>().sharedMesh != mesh ||
                    saved.GetComponentInChildren<MeshRenderer>().sharedMaterial != finish)
                    throw new IOException($"Failed to save {Output}.");
                ArrowAlignment.Verify(saved.transform.GetChild(0), vertices, tip);
                Debug.Log($"LocalArrow ready. Mesh {mesh.name} ID {WoodenLod0}, source axis {axis}, " +
                          $"tip {tip:F6}, scale {scale:F6}, flight +Z, tip at zero, length 0.770 m.");
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
