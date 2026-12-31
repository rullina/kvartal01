using System;
using System.IO;
using System.Linq;
using Kvartal.FpsViewmodelLab;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using Take = Kvartal.DemoRange.CrossbowPlayback.Take;

namespace Kvartal.DemoRange.Editor
{
    // Explicit local command only. No import callbacks or changes to source assets.
    public static class LocalCrossbowBuilder
    {
        const string Root = "Assets/HQFPSTemplate/";
        const string Meshes = Root + "Core/Art/Meshes/";
        const string Crossbow = Meshes + "_FP_Equipment/Bows/Crossbow/";
        const string Arms = Meshes + "_FP_Arms/";
        const string WeaponFile = Crossbow + "FP_Crossbow.fbx";
        const string ArmFile = Crossbow + "FP_Arms_Crossbow.fbx";
        const string Output = Root + "Resources/" + LocalCrossbowArt.Key + ".asset";
        const string Baked = Root + "KvartalGenerated";

        [MenuItem("Kvartal/Local art/Build staged crossbow")]
        public static void Build()
        {
            var art = ScriptableObject.CreateInstance<LocalCrossbowArt>();
            try
            {
                art.equipment = Model(WeaponFile, "2e0b6e3ee9fa57c4e8ea37920f722ad4");
                art.sleeves = Model(ArmFile, "2eda25dcfbf3f994792a2a6ff18bc55f");
                const string avatar = Arms + "FP_Arms_Unarmed.fbx";
                var importer = (ModelImporter)AssetImporter.GetAtPath(ArmFile);
                if (AssetDatabase.AssetPathToGUID(avatar) != "81dcb03d49282f446b0aaf2b603ea7e8" ||
                    !importer.sourceAvatar || !importer.sourceAvatar.isValid ||
                    AssetDatabase.GetAssetPath(importer.sourceAvatar) != avatar)
                    throw new InvalidDataException("Stage the original unarmed avatar before the arm clips.");
                art.finish = Surface(Crossbow + "Materials/Crossbow_01.mat");
                art.fabric = Surface(Arms + "Materials/Arm_Standard.mat");
                var gear = Clips(WeaponFile);
                var arms = Clips(ArmFile);
                art.clips = new LocalCrossbowArt.Pair[(int)Take.Reload + 1];
                foreach (Take take in Enum.GetValues(typeof(Take)))
                {
                    art.clips[(int)take] = new LocalCrossbowArt.Pair
                    {
                        weapon = Find(gear, take, false),
                        arms = Find(arms, take, true)
                    };
                }
                // Convert the authored 1.75 s visibility cue into D1Loop reload progress.
                art.reveal = 1.75f / art.clips[(int)Take.Reload].Seconds;
                var bolt = art.equipment.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                    .Single(r => r.name == "Crossbow_Arrow");
                art.boltPath = AnimationUtility.CalculateTransformPath(bolt.transform, art.equipment.transform);
                if (!art.Valid()) throw new InvalidDataException("Invalid crossbow components, clip pair or reveal time.");
                Calibrate(art);
                Save(art);
                Debug.Log($"Local crossbow ready at {Output}. Bolt reveal {art.reveal:P1}, anchor {art.anchor}.");
            }
            finally
            {
                if (!AssetDatabase.Contains(art)) Object.DestroyImmediate(art);
            }
        }

        static GameObject Model(string path, string guid)
        {
            if (AssetDatabase.AssetPathToGUID(path) != guid ||
                !(AssetImporter.GetAtPath(path) is ModelImporter m) ||
                !m.importAnimation || m.animationType != ModelImporterAnimationType.Generic)
                throw new InvalidDataException($"Missing or incompatible staged model or importer at {path}");
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        static Material Surface(string path)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat || !mat.shader || mat.shader.name != "Universal Render Pipeline/Lit" ||
                !mat.GetTexture("_BaseMap") || !mat.GetTexture("_BumpMap"))
                throw new InvalidDataException($"Stage the URP/Lit replacement and maps at {path}");
            return mat;
        }

        static AnimationClip[] Clips(string path) =>
            AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().ToArray();

        static AnimationClip Find(AnimationClip[] clips, Take take, bool hands)
        {
            string name = LocalCrossbowArt.ClipName(take, hands);
            var clip = clips.SingleOrDefault(c => c.name == name);
            if (!clip || clip.length <= 0 || clip.humanMotion || clip.legacy ||
                AnimationUtility.GetCurveBindings(clip).Length == 0)
                throw new InvalidDataException($"Missing or incompatible generic clip {name}");
            if (!AssetDatabase.IsValidFolder(Baked))
                AssetDatabase.CreateFolder(Root.TrimEnd('/'), "KvartalGenerated");
            string path = Baked + "/" + name + ".anim";
            var copy = FpsViewmodelLabScene.BakeTransformClip(clip);
            try
            {
                var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                if (existing && existing.legacy && existing.name == name)
                {
                    EditorUtility.CopySerialized(copy, existing);
                    EditorUtility.SetDirty(existing);
                    AssetDatabase.SaveAssetIfDirty(existing);
                }
                else
                {
                    if (File.Exists(path)) throw new IOException($"Refusing to replace {path}");
                    AssetDatabase.CreateAsset(copy, path);
                }
                var saved = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                if (!saved || !saved.legacy || saved.name != name ||
                    Mathf.Abs(saved.length - clip.length) > 1f / clip.frameRate)
                    throw new InvalidDataException($"Check baked crossbow motion {name}.");
                return saved;
            }
            finally
            {
                if (!AssetDatabase.Contains(copy)) Object.DestroyImmediate(copy);
            }
        }

        // Keep the original FBX importer untouched. Reuse the held bolt in the local game.
        static void Calibrate(LocalCrossbowArt art)
        {
            var root = new GameObject("Local crossbow calibration") { hideFlags = HideFlags.HideAndDontSave };
            var mesh = new Mesh();
            try
            {
                var gear = Object.Instantiate(art.equipment, root.transform, false);
                var hands = Object.Instantiate(art.sleeves, root.transform, false);
                foreach (var a in root.GetComponentsInChildren<Animator>(true)) a.enabled = false;
                art.clips[(int)Take.Hold].Sample(gear, hands, 0);
                var bolt = gear.transform.Find(art.boltPath).GetComponent<SkinnedMeshRenderer>();
                bolt.BakeMesh(mesh);
                Vector3 Point(Vector3 p) => root.transform.InverseTransformPoint(bolt.transform.TransformPoint(p));
                var vertices = mesh.vertices.Select(Point).ToArray();
                var bounds = new Bounds(vertices[0], Vector3.zero);
                foreach (var p in vertices) bounds.Encapsulate(p);
                if (!(bounds.size.z > .15f && bounds.size.z < 1.2f))
                    throw new InvalidDataException($"Check crossbow scale and hold pose. Bolt bounds {bounds}");
                Vector3 End(float z)
                {
                    var end = new Bounds();
                    bool first = true;
                    foreach (var p in vertices)
                    {
                        if (Mathf.Abs(p.z - z) >= .02f) continue;
                        if (first) end = new Bounds(p, Vector3.zero);
                        else end.Encapsulate(p);
                        first = false;
                    }
                    return end.center;
                }
                var tail = End(bounds.min.z);
                var tip = End(bounds.max.z);
                art.anchor = (tip + tail) * .5f;
                art.alignment = Quaternion.Inverse(Quaternion.LookRotation(tip - tail, Vector3.up));
                SaveBolt(art, mesh, vertices);
                // A non-empty clip can still be imported against incompatible paths.
                var bones = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                var wrist = bones.First(r => r.name.StartsWith("Arm_Standard", StringComparison.Ordinal));
                Vector3 Centre(SkinnedMeshRenderer skin)
                {
                    skin.BakeMesh(mesh);
                    mesh.RecalculateBounds();
                    return skin.transform.TransformPoint(mesh.bounds.center);
                }
                var initial = Centre(wrist);
                var reload = art.clips[(int)Take.Reload];
                float travel = 0;
                for (int i = 1; i <= 4; i++)
                {
                    reload.Sample(gear, hands, i * .2f);
                    travel = Mathf.Max(travel, Vector3.Distance(initial, Centre(wrist)));
                }
                if (!(travel > .001f)) throw new InvalidDataException("Reload did not move the staged arm mesh.");
            }
            finally
            {
                Object.DestroyImmediate(mesh);
                Object.DestroyImmediate(root);
            }
        }

        static void SaveBolt(LocalCrossbowArt art, Mesh baked, Vector3[] vertices)
        {
            const string path = Baked + "/WorldBolt.asset";
            var points = vertices.Select(v => art.alignment * (v - art.anchor)).ToArray();
            float tip = points.Max(v => v.z);
            float scale = .49f / (tip - points.Min(v => v.z));
            for (int i = 0; i < points.Length; ++i)
                points[i] = (points[i] - Vector3.forward * tip) * scale;

            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!mesh)
            {
                if (File.Exists(path)) throw new IOException($"Refusing to replace {path}");
                mesh = new Mesh { name = "WorldBolt" };
                AssetDatabase.CreateAsset(mesh, path);
            }
            mesh.Clear();
            mesh.vertices = points;
            mesh.uv = baked.uv;
            mesh.triangles = baked.triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            AssetDatabase.SaveAssetIfDirty(mesh);
            EnsureResources();
            var item = new GameObject("LocalBolt");
            try
            {
                var child = new GameObject("Crossbow_Arrow");
                child.transform.SetParent(item.transform, false);
                child.AddComponent<MeshFilter>().sharedMesh = mesh;
                child.AddComponent<MeshRenderer>().sharedMaterial = art.finish;
                var saved = PrefabUtility.SaveAsPrefabAsset(item, Root + "Resources/Kvartal/LocalBolt.prefab");
                if (!saved || saved.GetComponentInChildren<MeshFilter>().sharedMesh != mesh ||
                    Mathf.Abs(mesh.bounds.size.z - .49f) > .0001f)
                    throw new InvalidDataException("Could not align the local bolt.");
            }
            finally { Object.DestroyImmediate(item); }
        }

        static void EnsureResources()
        {
            if (!AssetDatabase.IsValidFolder(Root + "Resources"))
                AssetDatabase.CreateFolder(Root.TrimEnd('/'), "Resources");
            if (!AssetDatabase.IsValidFolder(Root + "Resources/Kvartal"))
                AssetDatabase.CreateFolder(Root + "Resources", "Kvartal");
        }

        static void Save(LocalCrossbowArt art)
        {
            EnsureResources();
            var previous = AssetDatabase.LoadAssetAtPath<LocalCrossbowArt>(Output);
            if (previous)
            {
                EditorUtility.CopySerialized(art, previous);
                EditorUtility.SetDirty(previous);
                AssetDatabase.SaveAssetIfDirty(previous);
            }
            else
            {
                if (File.Exists(Output)) throw new IOException($"Refusing to replace {Output}");
                AssetDatabase.CreateAsset(art, Output);
            }
            var saved = AssetDatabase.LoadAssetAtPath<LocalCrossbowArt>(Output);
            if (!saved || !saved.Valid()) throw new IOException($"Failed to save {Output}");
        }
    }
}
