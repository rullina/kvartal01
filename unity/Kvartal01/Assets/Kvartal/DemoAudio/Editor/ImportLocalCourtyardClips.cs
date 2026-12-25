using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Kvartal.DemoAudio.Editor
{
    static class ImportLocalCourtyardClips
    {
        const string Menu = "Kvartal/Звук 05-E/Подключить локальные WAV";
        const string Local = "Assets/Kvartal05ELocal";
        const string ClipsDir = Local + "/Clips";
        const string ProfilePath = DemoAudioProfile.LocalEditorPath;

        readonly struct Slot
        {
            internal readonly string Source, Target;
            internal readonly Func<DemoAudioProfile, AudioClip> Read;
            internal readonly Action<DemoAudioProfile, AudioClip> Set;

            internal Slot(string source, Func<DemoAudioProfile, AudioClip> read, Action<DemoAudioProfile, AudioClip> set)
            {
                Source = source;
                Target = ClipsDir + "/" + Path.GetFileName(source);
                Read = read;
                Set = set;
            }
        }

        // Path + profile field live together: no browsing, download, LFS fetch or broad file scan.
        static readonly Slot[] Slots =
        {
            new Slot("audio/cars/idle.wav", p => p.engine, (p, c) => p.engine = c),
            new Slot("audio/cars/asphalt.wav", p => p.pavedRoad, (p, c) => p.pavedRoad = c),
            new Slot("audio/cars/gravel.wav", p => p.looseRoad, (p, c) => p.looseRoad = c),
            new Slot("audio/cars/pads.wav", p => p.brake, (p, c) => p.brake = c),
            new Slot("audio/sfx/step_grass0.wav", p => p.grassStep, (p, c) => p.grassStep = c),
            new Slot("audio/sfx/step_gravel0.wav", p => p.gravelStep, (p, c) => p.gravelStep = c)
        };

        [MenuItem(Menu, true)]
        static bool CanImport() => !EditorApplication.isPlayingOrWillChangePlaymode;

        [MenuItem(Menu)]
        static void Import()
        {
            try
            {
                var profile = Install(out var summary, out var notices);
                Selection.activeObject = profile;
                EditorGUIUtility.PingObject(profile);
                string message = "05-E: " + summary + " Standard builds use the default profile.";
                if (notices.Count == 0) Debug.Log(message, profile);
                else Debug.LogWarning(message + "\n" + string.Join("\n", notices), profile);
            }
            catch (Exception e)
            {
                EditorUtility.DisplayDialog("05-E audio update failed", e.Message +
                    "\n\nThe shared profile is unchanged. Assets/Kvartal05ELocal stays local.", "OK");
            }
        }

        static DemoAudioProfile Install(out string summary, out List<string> notices)
        {
            notices = new List<string>();
            string project = Path.GetDirectoryName(Application.dataPath);
            string repo = Path.GetFullPath(Path.Combine(project, "..", ".."));
            string Absolute(string assetPath) => Path.Combine(project, assetPath);
            string fullProfile = Absolute(ProfilePath);

            string[] ownedDirs = { Local, ClipsDir };
            foreach (string path in ownedDirs) RequireNotLink(Absolute(path));
            RequireNotLink(fullProfile); RequireNotLink(fullProfile + ".meta");
            var existing = AssetDatabase.LoadAssetAtPath<DemoAudioProfile>(ProfilePath);
            bool repair = existing;
            if (!repair && (File.Exists(fullProfile) || File.Exists(fullProfile + ".meta")))
                throw new IOException("Cannot load the local profile. Move " + ProfilePath +
                    " and its .meta file outside Assets, then import again.");

            var required = new List<Slot>();
            foreach (Slot slot in Slots)
            {
                var clip = existing ? slot.Read(existing) : null;
                if (!clip)
                {
                    required.Add(slot);
                    continue;
                }
                if (clip.samples <= 0)
                {
                    notices.Add("Empty audio clip at " + AssetDatabase.GetAssetPath(clip) +
                        ". Replace it manually or clear this slot before restoring " + slot.Source + ".");
                    continue;
                }
                if (AssetDatabase.GetAssetPath(clip) != slot.Target) continue; // User-assigned clip stays untouched.
                string source = Path.Combine(repo, slot.Source);
                string target = Absolute(slot.Target);
                RequireNotLink(source); RequireNotLink(target);
                if (!File.Exists(target))
                {
                    required.Add(slot);
                    continue;
                }
                if (!File.Exists(source))
                    notices.Add("Missing source file " + slot.Source + ". Kept the existing local copy.");
                else if (!SameBytes(source, target))
                    notices.Add("The local copy differs from the source file " + slot.Source + ". " + Recovery(slot));
            }

            if (repair && required.Count == 0)
            {
                summary = "The local profile is unchanged.";
                return existing;
            }
            if (repair)
            {
                var names = new List<string>();
                foreach (var slot in required) names.Add(slot.Source);
                if (!EditorUtility.DisplayDialog("Incomplete local 05-E audio profile",
                        "Missing clips\n" + string.Join("\n", names) +
                        "\n\nFill only these slots? Existing assignments and files will remain unchanged.",
                        "Restore", "Keep as is"))
                {
                    summary = "The local profile is unchanged.";
                    foreach (string name in names) notices.Add("No clip assigned for " + name + ".");
                    return existing;
                }
            }
            else if (!Resources.Load<DemoAudioProfile>(DemoAudioProfile.PreviewResourceKey))
                throw new InvalidOperationException("Default CourtyardPreview profile not found.");

            // Preflight all requested inputs before copying any of them.
            foreach (Slot slot in required)
            {
                string source = Path.Combine(repo, slot.Source);
                string target = Absolute(slot.Target);
                if (!File.Exists(source)) throw new FileNotFoundException("Missing local file " + slot.Source);
                RequireNotLink(source);
                try { using (var wav = File.OpenRead(source)) LocalWave.RequireMonoPcm16(wav); }
                catch (InvalidDataException ex) { throw new InvalidDataException(slot.Source + ": " + ex.Message, ex); }
                RequireNotLink(target); RequireNotLink(target + ".meta");
                if (File.Exists(target) && !SameBytes(source, target))
                    throw new IOException("The local copy changed. Import will not overwrite " + slot.Target + ". " + Recovery(slot));
            }

            foreach (string dir in ownedDirs) Directory.CreateDirectory(Absolute(dir));
            foreach (Slot slot in required)
            {
                string target = Absolute(slot.Target);
                if (!File.Exists(target)) File.Copy(Path.Combine(repo, slot.Source), target, false);
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var clips = new AudioClip[required.Count];
            for (int i = 0; i < required.Count; ++i)
            {
                string target = required[i].Target;
                clips[i] = AssetDatabase.LoadAssetAtPath<AudioClip>(target);
                if (!clips[i] || clips[i].samples <= 0 || clips[i].channels != 1)
                    throw new InvalidDataException("Unity failed to import a valid mono clip from " + target);
            }

            if (repair)
            {
                // Refresh may reload assets. Re-resolve the profile and preserve any assigned clips.
                var current = AssetDatabase.LoadAssetAtPath<DemoAudioProfile>(ProfilePath);
                if (!current) throw new IOException("The local profile became unavailable during repair at " + ProfilePath);
                int assigned = 0;
                for (int i = 0; i < required.Count; ++i)
                {
                    if (required[i].Read(current)) continue;
                    required[i].Set(current, clips[i]);
                    assigned++;
                }
                if (assigned > 0)
                {
                    EditorUtility.SetDirty(current);
                    AssetDatabase.SaveAssetIfDirty(current);
                }
                summary = $"Repair checked {required.Count} entries and filled {assigned} empty slots.";
                return current;
            }

            var preview = Resources.Load<DemoAudioProfile>(DemoAudioProfile.PreviewResourceKey);
            if (!preview) throw new InvalidOperationException("The default CourtyardPreview profile became unavailable during import.");
            if (File.Exists(fullProfile) || File.Exists(fullProfile + ".meta"))
                throw new IOException("A local profile appeared during import. Import will not overwrite " + ProfilePath);
            var profile = UnityEngine.Object.Instantiate(preview);
            profile.name = "CourtyardLocal";
            for (int i = 0; i < required.Count; ++i) required[i].Set(profile, clips[i]);
            AssetDatabase.CreateAsset(profile, ProfilePath);
            AssetDatabase.SaveAssetIfDirty(profile);
            summary = $"Created a local profile for Unity Editor Play Mode with {clips.Length} clips. " +
                "Ambience and asphalt footsteps still use the default settings.";
            return profile;
        }

        static string Recovery(Slot slot) => "To use the current source, back up " + slot.Target +
            " and its .meta file outside Assets. Remove both from Unity, clear the clip reference in the local profile and import again.";

        static void RequireNotLink(string path)
        {
            try
            {
                if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Cannot import through a redirected path at " + path);
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
        }

        static bool SameBytes(string a, string b)
        {
            var first = new FileInfo(a);
            if (first.Length != new FileInfo(b).Length) return false;
            using (var x = File.OpenRead(a))
            using (var y = File.OpenRead(b))
            {
                var left = new byte[8192]; var right = new byte[left.Length];
                while (true)
                {
                    int n = x.Read(left, 0, left.Length), m = y.Read(right, 0, right.Length);
                    if (n != m) return false;
                    if (n == 0) return true;
                    for (int j = 0; j < n; ++j) if (left[j] != right[j]) return false;
                }
            }
        }
    }
}
