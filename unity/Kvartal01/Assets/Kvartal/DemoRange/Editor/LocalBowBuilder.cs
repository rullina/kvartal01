using System;
using System.IO;
using System.Linq;
using Kvartal.FpsViewmodelLab;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using Take = Kvartal.DemoRange.BowPlayback.Take;

namespace Kvartal.DemoRange.Editor
{
    public static class LocalBowBuilder
    {
        const string Stage = "Assets/PolymindGames/STP";
        const string Models = Stage + "/Art/Models/Wieldables/";
        const string Rig = Models + "WoodenBow/FP_Bow.fbx";
        const string Arrows = Models + "Projectiles/Arrows/Arrows.fbx";
        const string Output = Stage + "/Resources/" + LocalBowArt.Key + ".asset";

        [MenuItem("Kvartal/Local art/Build staged bow")]
        public static void Build()
        {
            if (AssetDatabase.AssetPathToGUID(Rig) != "1d509227a8e692f46b5abef7b3d50c4c" ||
                AssetDatabase.AssetPathToGUID(Arrows) != "d48dd6cd9c4bd224899ae5b1075cfef7" ||
                !(AssetImporter.GetAtPath(Rig) is ModelImporter importer) || !importer.importAnimation ||
                importer.animationType != ModelImporterAnimationType.Generic || importer.optimizeGameObjects)
                throw new InvalidDataException("Stage the original Survival bow and arrow FBXs with importer metadata.");

            var art = ScriptableObject.CreateInstance<LocalBowArt>();
            try
            {
                art.model = AssetDatabase.LoadAssetAtPath<GameObject>(Rig);
                art.wood = Surface("WoodenBow/Materials/FP_WoodenBow.mat");
                art.arms = Surface("Arms/Materials/FP_Arm.mat");
                art.shaft = Surface("Projectiles/Arrows/Materials/FP_Arrows.mat");
                art.arrow = ArrowMesh();
                if (!art.SafeModel()) throw new InvalidDataException("Check FP_Bow hierarchy, arms and Arrow socket.");
                Bake(art);
                if (!art.Valid()) throw new InvalidDataException("Incomplete local bow poses.");
                Save(art);
                Debug.Log($"Local bow ready at {Output}. {art.paths.Length} joints, " +
                          $"{art.takes.Sum(t => t.frames)} poses, arrow Y {art.arrowY:F4}.");
            }
            finally
            {
                if (!AssetDatabase.Contains(art)) Object.DestroyImmediate(art);
            }
        }

        static Material Surface(string path)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(Models + path);
            if (!mat || !mat.shader || mat.shader.name != "Universal Render Pipeline/Lit" ||
                !mat.GetTexture("_BaseMap") || !mat.GetTexture("_BumpMap"))
                throw new InvalidDataException($"Missing local URP/Lit maps on {path}");
            return mat;
        }

        static Mesh ArrowMesh()
        {
            var meshes = AssetDatabase.LoadAllAssetsAtPath(Arrows).OfType<Mesh>().ToArray();
            var mesh = meshes.SingleOrDefault(m => AssetDatabase.TryGetGUIDAndLocalFileIdentifier(
                m, out string _, out long id) && id == 8216945100838204255L);
            if (!mesh) mesh = meshes.SingleOrDefault(m => m.name == "WoodenArrow_LOD0" ||
                                                          m.name == "WoodenArrow_LOD0.001");
            if (!mesh || !mesh.name.StartsWith("WoodenArrow", StringComparison.Ordinal))
                throw new InvalidDataException("Missing wooden arrow LOD0 mesh.");
            return mesh;
        }

        static void Bake(LocalBowArt art)
        {
            var source = AssetDatabase.LoadAllAssetsAtPath(Rig).OfType<AnimationClip>().ToArray();
            var root = Object.Instantiate(art.model);
            root.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                foreach (var animator in root.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
                var joints = root.GetComponentsInChildren<Transform>(true).Where(t => t != root.transform).ToArray();
                art.paths = joints.Select(t => AnimationUtility.CalculateTransformPath(t, root.transform)).ToArray();
                var rest = joints.Select(t => new LocalBowArt.Joint(t)).ToArray();
                art.takes = new LocalBowArt.Motion[(int)Take.NoArrow + 1];
                foreach (Take take in Enum.GetValues(typeof(Take)))
                {
                    string name = "Bow_" + take;
                    var clip = source.SingleOrDefault(c => c.name == name);
                    if (!clip || clip.humanMotion || clip.legacy || clip.length <= 0)
                        throw new InvalidDataException($"Missing generic Survival clip {name}");
                    var copy = FpsViewmodelLabScene.BakeTransformClip(clip);
                    try
                    {
                        if (!copy.legacy) throw new InvalidDataException($"Expected Legacy copy of {name}");
                        int frames = Mathf.RoundToInt(clip.length * 30) + 1;
                        if (frames < 2 || frames > 180 || take == Take.PullString && frames != 27)
                            throw new InvalidDataException($"Check source trim for {name}, {frames} frames.");
                        var values = new LocalBowArt.Joint[frames * joints.Length];
                        for (int j = 0; j < joints.Length; j++) rest[j].Apply(joints[j]);
                        for (int f = 0; f < frames; f++)
                        {
                            copy.SampleAnimation(root, f * clip.length / (frames - 1));
                            for (int j = 0; j < joints.Length; j++)
                                values[f * joints.Length + j] = new LocalBowArt.Joint(joints[j]);
                        }
                        art.takes[(int)take] = new LocalBowArt.Motion { frames = frames, values = values };
                    }
                    finally { Object.DestroyImmediate(copy); }
                }
                CheckDraw(art, root, joints);
            }
            finally { Object.DestroyImmediate(root); }
        }

        static void CheckDraw(LocalBowArt art, GameObject root, Transform[] joints)
        {
            var socket = root.transform.Find(LocalBowArt.Socket);
            var bow = socket.parent;
            var cord = joints.Single(t => t.name == "String");
            var hand = joints.Single(t => t.name == "Hand.R");
            var proxy = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(r => r.name == "ArrowProxy");
            var mesh = new Mesh();
            try
            {
                float Travel(int frame)
                {
                    var pull = art.takes[(int)Take.PullString].values;
                    for (int i = 0; i < joints.Length; i++) pull[frame * joints.Length + i].Apply(joints[i]);
                    return Vector3.Distance(cord.position, bow.position);
                }

                float ProxyTail()
                {
                    proxy.BakeMesh(mesh);
                    return mesh.vertices.Min(p => socket.InverseTransformPoint(proxy.transform.TransformPoint(p)).y);
                }

                float start = Travel(0);
                float tail = ProxyTail();
                var wrist = hand.position;
                float full = Travel(14);
                float movement = Vector3.Distance(wrist, hand.position);
                float end = Travel(26);
                if (!(start > .12f && start < .18f && full - start > .16f &&
                      Mathf.Abs(end - full) < .02f && movement > .01f && Mathf.Abs(ProxyTail() - tail) < .01f))
                    throw new InvalidDataException($"Bow pose check failed. String {start:F3}/{full:F3}/{end:F3}, wrist {movement:F3}.");

                // The source socket uses +.25 Y. Align once to the measured proxy tail if the LOD extends farther.
                var rear = LocalBowArt.ArrowRotation * (Vector3.forward * art.arrow.bounds.min.z * LocalBowArt.ArrowScale);
                art.arrowY = Mathf.Abs(.25f + rear.y - tail) > .01f ? tail - rear.y : .25f;
                Debug.Log($"Bow travel {start:F3} to {full:F3} m, wrist {movement:F3} m, nock delta {art.arrowY - .25f:F4} m.");
            }
            finally { Object.DestroyImmediate(mesh); }
        }

        static void Save(LocalBowArt art)
        {
            if (!AssetDatabase.IsValidFolder(Stage + "/Resources"))
                AssetDatabase.CreateFolder(Stage, "Resources");
            if (!AssetDatabase.IsValidFolder(Stage + "/Resources/Kvartal"))
                AssetDatabase.CreateFolder(Stage + "/Resources", "Kvartal");
            var previous = AssetDatabase.LoadAssetAtPath<LocalBowArt>(Output);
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
            var saved = AssetDatabase.LoadAssetAtPath<LocalBowArt>(Output);
            if (!saved || !saved.Valid()) throw new IOException($"Failed to save {Output}");
        }
    }
}
