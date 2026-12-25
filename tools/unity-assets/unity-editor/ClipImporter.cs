// U-02 builds AnimationClip objects from godot/export_clips.gd output (clips_*.json, skeleton.json).
// Untested in Unity because the cloud environment lacks it. Verify these assumptions on a PC.
//  - Godot and Unity use opposite handedness. The default mirrors X, mapping
//    position (x,y,z) -> (-x,y,z) and rotation (x,y,z,w) -> (x,-y,-z,w). The «Проверить покой скелета» check
//    compares the Godot rest pose with the actual model bone in Unity and prints the maximum error.
//    If the error is large, adjust MirrorX / PositionScale.
//  - Clips are Generic with curves keyed by bone name. U-30 handles Humanoid retargeting across 21 models.
//    Either bake muscle curves with HumanPoseHandler or import the original FBX/glTF animations as Humanoid.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Kvartal.Assets.Editor
{
    [Serializable]
    public class TrackJson
    {
        public string path, bone, type;
        public int stride, interp;
        public float[] times, values;
    }

    [Serializable]
    public class ClipJson
    {
        public string name;
        public float length, speed;
        public int loop_mode;
        public TrackJson[] tracks;
    }

    [Serializable] public class ClipLibraryJson { public string library, source; public ClipJson[] clips; }

    [Serializable]
    public class BoneJson
    {
        public string name, parent;
        public float[] rest_position, rest_rotation, rest_scale;
    }

    [Serializable] public class SkeletonJson { public string model; public BoneJson[] bones; }

    public static class ClipImporter
    {
        public static bool MirrorX = true;
        public static float PositionScale = 1f;

        static Vector3 Pos(float[] v, int i) => new Vector3((MirrorX ? -v[i] : v[i]) * PositionScale, v[i + 1] * PositionScale, v[i + 2] * PositionScale);

        static Quaternion Rot(float[] v, int i) => MirrorX ? new Quaternion(v[i], -v[i + 1], -v[i + 2], v[i + 3]) : new Quaternion(v[i], v[i + 1], v[i + 2], v[i + 3]);

        // Bone paths such as "Bip01/Bip01 Pelvis/Bip01 Spine/..." start at the model root, the object with the Animator.
        public static Dictionary<string, string> BonePaths(SkeletonJson sk)
        {
            var parent = new Dictionary<string, string>();
            foreach (var b in sk.bones) parent[b.name] = b.parent;
            var paths = new Dictionary<string, string>();
            foreach (var b in sk.bones)
            {
                var path = b.name;
                var p = b.parent;
                while (!string.IsNullOrEmpty(p)) { path = p + "/" + path; p = parent[p]; }
                paths[b.name] = path;
            }
            return paths;
        }

        public static AnimationClip Build(ClipJson src, Dictionary<string, string> paths)
        {
            var clip = new AnimationClip { name = src.name, frameRate = 30f };
            foreach (var t in src.tracks)
            {
                if (t.times == null || t.times.Length == 0) continue;
                string path;
                if (!paths.TryGetValue(t.bone, out path)) { Debug.LogWarning("[Clips] missing skeleton bone " + t.bone + " in clip " + src.name); continue; }
                int n = t.times.Length;
                if (t.type == "rotation")
                {
                    var c = new AnimationCurve[4];
                    for (int k = 0; k < 4; k++) c[k] = new AnimationCurve();
                    Quaternion prev = Quaternion.identity;
                    for (int i = 0; i < n; i++)
                    {
                        var q = Rot(t.values, i * 4);
                        if (i > 0 && Quaternion.Dot(prev, q) < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w); // Stay in one hemisphere to prevent twisting.
                        prev = q;
                        c[0].AddKey(t.times[i], q.x); c[1].AddKey(t.times[i], q.y); c[2].AddKey(t.times[i], q.z); c[3].AddKey(t.times[i], q.w);
                    }
                    string[] props = { "localRotation.x", "localRotation.y", "localRotation.z", "localRotation.w" };
                    for (int k = 0; k < 4; k++) clip.SetCurve(path, typeof(Transform), props[k], c[k]);
                }
                else if (t.type == "position" || t.type == "scale")
                {
                    var c = new AnimationCurve[3];
                    for (int k = 0; k < 3; k++) c[k] = new AnimationCurve();
                    for (int i = 0; i < n; i++)
                    {
                        var v = t.type == "position" ? Pos(t.values, i * 3) : new Vector3(t.values[i * 3], t.values[i * 3 + 1], t.values[i * 3 + 2]);
                        c[0].AddKey(t.times[i], v.x); c[1].AddKey(t.times[i], v.y); c[2].AddKey(t.times[i], v.z);
                    }
                    string pre = t.type == "position" ? "localPosition." : "localScale.";
                    clip.SetCurve(path, typeof(Transform), pre + "x", c[0]);
                    clip.SetCurve(path, typeof(Transform), pre + "y", c[1]);
                    clip.SetCurve(path, typeof(Transform), pre + "z", c[2]);
                }
            }
            // Godot loop_mode uses 0 for no loop, 1 for linear and 2 for ping-pong.
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = src.loop_mode == 1;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            return clip;
        }

        // Command line — -executeMethod Kvartal.Assets.Editor.ClipImporter.BatchImport -clipsDir <JSON-directory> -outDir Assets/Kvartal/Assets/Characters/Clips
        public static void BatchImport()
        {
            var dir = RocketboxTools.CommandLineArg("-clipsDir");
            var outDir = RocketboxTools.CommandLineArg("-outDir") ?? "Assets/Kvartal/Assets/Characters/Clips";
            int code = Import(dir, outDir);
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        [MenuItem("Kvartal/Assets/Импортировать клипы из JSON")]
        public static void MenuImport()
        {
            var dir = EditorUtility.OpenFolderPanel("Folder containing clips_*.json and skeleton.json", "", "");
            if (!string.IsNullOrEmpty(dir)) Import(dir, "Assets/Kvartal/Assets/Characters/Clips");
        }

        public static int Import(string dir, string outDir)
        {
            var sk = JsonUtility.FromJson<SkeletonJson>(File.ReadAllText(Path.Combine(dir, "skeleton.json")));
            var paths = BonePaths(sk);
            Directory.CreateDirectory(outDir);
            int made = 0;
            foreach (var file in Directory.GetFiles(dir, "clips_*.json"))
            {
                var lib = JsonUtility.FromJson<ClipLibraryJson>(File.ReadAllText(file));
                foreach (var c in lib.clips)
                {
                    var clip = Build(c, paths);
                    AssetDatabase.CreateAsset(clip, outDir + "/" + lib.library + "_" + c.name + ".anim");
                    made++;
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Clips] clips created: " + made);
            return made > 0 ? 0 : 1;
        }

        [MenuItem("Kvartal/Assets/Проверить покой скелета (Godot против Unity)")]
        public static void CheckRest()
        {
            var jsonPath = EditorUtility.OpenFilePanel("skeleton.json", "", "json");
            var modelPath = EditorUtility.OpenFilePanel("FBX file for the same model", "Assets", "fbx");
            if (string.IsNullOrEmpty(jsonPath) || string.IsNullOrEmpty(modelPath)) return;
            var sk = JsonUtility.FromJson<SkeletonJson>(File.ReadAllText(jsonPath));
            var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets" + modelPath.Substring(Application.dataPath.Length));
            var paths = BonePaths(sk);
            float maxPos = 0f, maxAng = 0f;
            int missing = 0;
            foreach (var b in sk.bones)
            {
                var t = model.transform.Find(paths[b.name]);
                if (t == null) { missing++; continue; }
                maxPos = Mathf.Max(maxPos, Vector3.Distance(t.localPosition, Pos(b.rest_position, 0)));
                maxAng = Mathf.Max(maxAng, Quaternion.Angle(t.localRotation, Rot(b.rest_rotation, 0)));
            }
            Debug.Log("[Clips] unmatched bones: " + missing + ", max position error (m): " + maxPos + ", rotation (deg): " + maxAng);
        }
    }
}
