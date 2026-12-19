#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Kvartal.DemoAudio
{
    internal static partial class WinPlayerAudio05E
    {
        static void RunSmokeChecks(string folder, DemoAudioProfile preview)
        {
            if (folder != null)
            {
                Debug.Log("KV-AUDIO 05E_COMPARE old=" + LegacyFolderStage() + " current=accepted");
                if (cached && Array.TrueForAll(OwnedClips, clip => clip)) CheckPartialCopy(folder, preview);
            }
            CombatRecordings.Probe();
        }

        // Evaluate the original #158 predicate on the same, already approved local folder.
        // Only the stage and exception type leave the process, never the drive or user's path.
        static string LegacyFolderStage()
        {
            string stage = "path";
            try
            {
                var streaming = Application.streamingAssetsPath;
                if (string.IsNullOrEmpty(streaming) || !Path.IsPathRooted(streaming)) return stage;
                stage = "root";
                var folder = new DirectoryInfo(Path.Combine(streaming, "Kvartal05E"));
                string root = folder.Root.FullName;
                if (root.Length != 3 || root[1] != ':' || root[2] != '\\') return stage;
                stage = "DriveInfo";
                var type = new DriveInfo(root).DriveType;
                if (!PackagedAudio05E.IsLocalDrive(type)) return stage + "." + type;
                int depth = 0;
                for (var dir = folder; dir != null; dir = dir.Parent)
                {
                    stage = "attributes." + depth++;
                    const FileAttributes flags = FileAttributes.Directory | FileAttributes.ReparsePoint;
                    var attributes = dir.Attributes;
                    if ((attributes & flags) != FileAttributes.Directory)
                        return stage + (dir.Parent == null ? ".root." : ".child.") + (int)attributes;
                }
                return "accepted";
            }
            catch (Exception e) { return stage + "." + e.GetType().Name; }
        }

        // Only the existing route smoke test requests this second, detached profile.
        // Nothing is removed from StreamingAssets or attached to a scene.
        static void CheckPartialCopy(string folder, DemoAudioProfile preview)
        {
            const string marker = "KV-AUDIO 05E_COPY";
            var clips = new AudioClip[Files.Length];
            var written = new List<string>();
            DemoAudioProfile probe = null;
            string scratch = null;
            try
            {
                string temp = PackagedAudio05E.CheckedFolder(Path.GetTempPath(), "", out var failure);
                if (temp == null) { Debug.LogWarning(marker + " stage=temp." + failure); return; }
                string name = "Kvartal05E-" + Guid.NewGuid().ToString("N");
                string child = Path.Combine(temp, name);
                if (Directory.Exists(child)) throw new IOException();
                Directory.CreateDirectory(child);
                scratch = PackagedAudio05E.CheckedFolder(temp, name, out failure);
                if (scratch == null) { Debug.LogWarning(marker + " stage=copy." + failure); return; }

                void Copy(string file, int limit)
                {
                    string source = Path.Combine(folder, file);
                    if ((File.GetAttributes(source) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0)
                        throw new IOException();
                    using var input = File.OpenRead(source);
                    if (input.Length <= 0 || input.Length > limit) throw new IOException();
                    using var output = new FileStream(Path.Combine(scratch, file), FileMode.CreateNew, FileAccess.Write);
                    written.Add(file);
                    input.CopyTo(output);
                }
                Copy("NOTICE.txt", 16 * 1024);
                foreach (string file in Files)
                    if (file != "pads.wav") Copy(file, PackagedAudio05E.MaxFileBytes);

                probe = LoadProfile(scratch, preview, clips, out var summary, true);
                bool matches = probe && clips[0] && clips[1] && clips[2] && !clips[3] && clips[4] && clips[5] &&
                    probe.engine == clips[0] && probe.pavedRoad == clips[1] && probe.looseRoad == clips[2] &&
                    probe.brake == preview.brake && probe.grassStep == clips[4] && probe.gravelStep == clips[5];
                if (matches) Debug.Log(marker + summary);
                else Debug.LogWarning(marker + " stage=assignment" + summary);
            }
            catch (Exception e) when (PackagedAudio05E.ExternalFailure(e))
            {
                Debug.LogWarning(marker + " stage=copy." + e.GetType().Name);
            }
            finally
            {
                Release(probe, clips);
                if (scratch != null && PackagedAudio05E.CheckedFolder(scratch, "", out _) != null)
                {
                    try
                    {
                        foreach (string file in written) File.Delete(Path.Combine(scratch, file));
                        Directory.Delete(scratch, false);
                    }
                    catch (Exception e) when (PackagedAudio05E.ExternalFailure(e))
                    {
                        Debug.LogWarning(marker + " stage=cleanup." + e.GetType().Name);
                    }
                }
            }
        }
    }
}
#endif
