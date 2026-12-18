using System;
using System.IO;
using System.Text;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR
using System.Security;
using UnityEngine;
using Object = UnityEngine.Object;
#endif
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System.Collections.Generic;
using System.Runtime.InteropServices;
#endif

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Kvartal.DemoAudio.EditMode")]

namespace Kvartal.DemoAudio
{
    // Pure decoder, also available in EditMode without a Unity audio device.
    internal static class PackagedAudio05E
    {
        internal const int MaxFileBytes = 1024 * 1024;

        internal static bool TryDecode(Stream stream, out int rate, out float[] samples)
        {
            rate = 0;
            samples = null;
            if (stream == null || !stream.CanRead || !stream.CanSeek) return false;

            try
            {
                long length = stream.Length - stream.Position;
                if (length < 44 || length > MaxFileBytes) return false;
                long end = stream.Length;
                using (var reader = new BinaryReader(stream, Encoding.UTF8, true))
                {
                    const uint Riff = 0x46464952, Wave = 0x45564157;
                    const uint Format = 0x20746D66, Data = 0x61746164;
                    if (reader.ReadUInt32() != Riff || reader.ReadUInt32() != length - 8 ||
                        reader.ReadUInt32() != Wave) return false;

                    uint sampleRate = 0;
                    long dataStart = -1;
                    int dataLength = 0;
                    while (stream.Position < end)
                    {
                        if (end - stream.Position < 8) return false;
                        uint tag = reader.ReadUInt32();
                        uint size = reader.ReadUInt32();
                        long start = stream.Position;
                        long padded = (long)size + (size & 1u);
                        if (padded > end - start) return false;

                        if (tag == Format)
                        {
                            if (sampleRate != 0 || size < 16) return false;
                            ushort kind = reader.ReadUInt16(), channels = reader.ReadUInt16();
                            sampleRate = reader.ReadUInt32();
                            uint byteRate = reader.ReadUInt32();
                            ushort alignment = reader.ReadUInt16(), bits = reader.ReadUInt16();
                            if (kind != 1 || channels != 1 || bits != 16 || alignment != 2 ||
                                sampleRate < 8000 || sampleRate > 96000 || byteRate != 2u * sampleRate)
                                return false;
                        }
                        else if (tag == Data)
                        {
                            if (dataStart >= 0 || size == 0 || (size & 1u) != 0) return false;
                            dataStart = start;
                            dataLength = (int)size;
                        }

                        stream.Position = start + padded;
                    }

                    if (sampleRate == 0 || dataStart < 0) return false;
                    stream.Position = dataStart;
                    byte[] pcm = reader.ReadBytes(dataLength);
                    if (pcm.Length != dataLength) return false;

                    var decoded = new float[dataLength / 2];
                    for (int i = 0, j = 0; i < decoded.Length; i++, j += 2)
                    {
                        var value = unchecked((short)(pcm[j] | (pcm[j + 1] << 8)));
                        decoded[i] = value / 32768f;
                    }
                    rate = (int)sampleRate;
                    samples = decoded;
                    return true;
                }
            }
            catch (IOException) { return false; }
            catch (NotSupportedException) { return false; }
        }

        // Unity paths may use forward slashes on Windows. Do not let GetFullPath
        // implicitly resolve drive-relative paths, rooted paths without a drive or UNC.
        internal static bool IsLocalPath(string path) =>
            path != null && path.Length >= 3 &&
            ((path[0] >= 'A' && path[0] <= 'Z') || (path[0] >= 'a' && path[0] <= 'z')) &&
            path[1] == ':' && (path[2] == '/' || path[2] == '\\') && path.IndexOf(':', 2) < 0;

        internal static bool IsLocalDrive(DriveType type) =>
            type == DriveType.Fixed || type == DriveType.Removable ||
            type == DriveType.CDRom || type == DriveType.Ram;

        // A Wine drive mapping can itself be a reparse point. This exception never
        // applies to a path component below the volume root, or to a native Windows junction.
        internal static bool AllowedDirectory(FileAttributes attributes, bool volumeRoot, bool wine)
        {
            if ((attributes & FileAttributes.Directory) == 0) return false;
            return (attributes & FileAttributes.ReparsePoint) == 0 || (volumeRoot && wine);
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        // Mono's DriveInfo constructor enumerates volumes and reads their formats.
        // Only the type of this drive is needed, even on hosts with restricted volume access.
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        static extern DriveType GetDriveTypeW(string root);

        [DllImport("ntdll.dll", EntryPoint = "wine_get_version", CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true)]
        static extern IntPtr WineVersion();

        static bool IsWine()
        {
            try { return WineVersion() != IntPtr.Zero; }
            catch (EntryPointNotFoundException) { return false; }
            catch (DllNotFoundException) { return false; }
        }

        internal static string LocalFolder(string packageName, out string failure)
        {
            if (string.IsNullOrEmpty(packageName))
            {
                failure = "folder.name";
                return null;
            }
            try { return CheckedFolder(Application.streamingAssetsPath, packageName, out failure); }
            catch (Exception e) when (ExternalFailure(e))
            {
                failure = "folder.streamingAssets." + e.GetType().Name;
                return null;
            }
        }

        internal static string CheckedFolder(string parent, string child, out string failure)
        {
            failure = "folder.path";
            try
            {
                if (!IsLocalPath(parent) || child == null || child == "." || child == ".." ||
                    child.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return null;
                string full = Path.GetFullPath(Path.Combine(parent.Replace('/', '\\'), child));
                if (!IsLocalPath(full)) return null;
                failure = "folder.drive";
                string root = full.Substring(0, 3);
                var drive = GetDriveTypeW(root);
                if (!IsLocalDrive(drive))
                {
                    failure += "." + drive;
                    return null;
                }
                int depth = 0;
                for (var dir = new DirectoryInfo(full); dir != null; dir = dir.Parent)
                {
                    failure = "folder.attributes." + depth++;
                    var attributes = File.GetAttributes(dir.FullName);
                    bool volumeRoot = dir.Parent == null &&
                        string.Equals(dir.FullName, root, StringComparison.OrdinalIgnoreCase);
                    bool wineMapping = volumeRoot && (attributes & FileAttributes.ReparsePoint) != 0 && IsWine();
                    if (!AllowedDirectory(attributes, volumeRoot, wineMapping))
                    {
                        failure += (volumeRoot ? ".root." : ".child.") + (int)attributes;
                        return null;
                    }
                }
                failure = null;
                return full;
            }
            catch (Exception e) when (ExternalFailure(e) || e is DllNotFoundException ||
                                      e is EntryPointNotFoundException)
            {
                failure += "." + e.GetType().Name;
                return null;
            }
        }
#endif

#if UNITY_STANDALONE_WIN || UNITY_EDITOR
        internal static AudioClip TryCreate(string folder, string label, out string failure)
        {
            failure = "file.path";
            if (string.IsNullOrEmpty(label) || label.IndexOfAny(new[] { '/', '\\', ':' }) >= 0 ||
                !label.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)) return null;
            AudioClip clip = null;
            try
            {
                string path = Path.Combine(folder, label);
                failure = "file.attributes";
                const FileAttributes nonFile = FileAttributes.Directory | FileAttributes.ReparsePoint;
                if ((File.GetAttributes(path) & nonFile) != 0)
                {
                    failure += ".unsafe";
                    return null;
                }
                failure = "file.open";
                int rate;
                float[] samples;
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    failure = "wav.decode";
                    if (!TryDecode(stream, out rate, out samples)) return null;
                }

                failure = "clip.create";
                clip = AudioClip.Create("05E Packaged " + label, samples.Length, 1, rate, false);
                if (!clip) return null;
                failure = "clip.setData";
                if (clip.SetData(samples, 0))
                {
                    failure = "clip.flags";
                    clip.hideFlags = HideFlags.DontSave;
                    failure = null;
                    return clip;
                }
            }
            catch (Exception e) when (ExternalFailure(e)) { failure += "." + e.GetType().Name; }
            if (clip)
            {
#if UNITY_EDITOR
                if (!Application.isPlaying) Object.DestroyImmediate(clip);
                else
#endif
                Object.Destroy(clip);
            }
            return null;
        }

        internal static bool ExternalFailure(Exception e) =>
            e is IOException || e is UnauthorizedAccessException || e is SecurityException ||
            e is ArgumentException || e is NotSupportedException || e is UnityException;
#endif
    }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
    internal static partial class WinPlayerAudio05E
    {
        const string SummaryMarker = "KV-AUDIO 05E_WIN64_PLAYER";

        static readonly string[] Files =
        {
            "idle.wav", "asphalt.wav", "gravel.wav", "pads.wav",
            "step_grass0.wav", "step_gravel0.wav"
        };

        static readonly AudioClip[] OwnedClips = new AudioClip[Files.Length];
        static DemoAudioProfile cached;
        static bool tried;

        internal static DemoAudioProfile Select(DemoAudioProfile preview)
        {
            if (!preview || IntPtr.Size != 8 || Application.platform != RuntimePlatform.WindowsPlayer)
                return preview;
            if (tried) return cached ? cached : preview;
            tried = true;

            string folder = PackagedAudio05E.LocalFolder("Kvartal05E", out string reason);
            if (folder == null) Debug.LogWarning("KV-AUDIO 05E_LOAD stage=" + reason);
            cached = LoadProfile(folder, preview, OwnedClips, out string summary);
            Debug.Log(SummaryMarker + summary);
            if (cached) Application.quitting += Cleanup;
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-nivaCheck") >= 0)
            {
                RunSmokeChecks(folder, preview);
            }
            return cached ? cached : preview;
        }

        static DemoAudioProfile LoadProfile(string folder, DemoAudioProfile preview, AudioClip[] clips,
                                            out string summary, bool probe = false)
        {
            var loaded = new List<string>();
            var fallback = new List<string>();
            for (int i = 0; i < Files.Length; i++)
            {
                if (folder != null)
                {
                    clips[i] = PackagedAudio05E.TryCreate(folder, Files[i], out string reason);
                    if (!clips[i] && !(probe && Files[i] == "pads.wav"))
                        Debug.LogWarning("KV-AUDIO 05E_LOAD stage=" + reason + " file=" + Files[i]);
                }
                (clips[i] ? loaded : fallback).Add(Files[i]);
            }

            summary = " loaded=[" + string.Join(",", loaded) + "] fallback=[" + string.Join(",", fallback) + "]";
            if (loaded.Count == 0) return null;
            DemoAudioProfile profile = null;
            try
            {
                profile = Object.Instantiate(preview);
                profile.name = "05E Win64 packaged profile";
                profile.hideFlags = HideFlags.DontSave;
                if (clips[0]) profile.engine = clips[0];
                if (clips[1]) profile.pavedRoad = clips[1];
                if (clips[2]) profile.looseRoad = clips[2];
                if (clips[3]) profile.brake = clips[3];
                if (clips[4]) profile.grassStep = clips[4];
                if (clips[5]) profile.gravelStep = clips[5];
                return profile;
            }
            catch (UnityException e)
            {
                Debug.LogWarning("KV-AUDIO 05E_LOAD stage=profile." + e.GetType().Name);
                Release(profile, clips);
                summary = " loaded=[] fallback=[" + string.Join(",", Files) + "]";
                return null;
            }
        }

        static void Cleanup()
        {
            Application.quitting -= Cleanup;
            Release(cached, OwnedClips);
            cached = null;
        }

        static void Release(DemoAudioProfile profile, AudioClip[] clips)
        {
            if (profile) Object.Destroy(profile);
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i]) Object.Destroy(clips[i]);
                clips[i] = null;
            }
        }
    }
#endif
}
