using System;
using System.IO;
using System.Text;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System.Collections.Generic;
using System.Security;
using UnityEngine;
using Object = UnityEngine.Object;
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
    }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
    internal static class WinPlayerAudio05E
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

            string folder = LocalFolder();
            var loaded = new List<string>();
            var fallback = new List<string>();
            for (int i = 0; i < Files.Length; i++)
            {
                OwnedClips[i] = folder == null ? null : TryCreate(Path.Combine(folder, Files[i]), Files[i]);
                (OwnedClips[i] ? loaded : fallback).Add(Files[i]);
            }

            if (loaded.Count == 0)
            {
                Debug.Log(SummaryMarker + " loaded=[] fallback=[" + string.Join(",", fallback) + "]");
                return preview;
            }
            try
            {
                cached = Object.Instantiate(preview);
                cached.name = "05E Win64 packaged profile";
                cached.hideFlags = HideFlags.DontSave;
                if (OwnedClips[0]) cached.engine = OwnedClips[0];
                if (OwnedClips[1]) cached.pavedRoad = OwnedClips[1];
                if (OwnedClips[2]) cached.looseRoad = OwnedClips[2];
                if (OwnedClips[3]) cached.brake = OwnedClips[3];
                if (OwnedClips[4]) cached.grassStep = OwnedClips[4];
                if (OwnedClips[5]) cached.gravelStep = OwnedClips[5];
                Application.quitting += Cleanup;
                Debug.Log(SummaryMarker + " loaded=[" + string.Join(",", loaded) + "] fallback=[" +
                    string.Join(",", fallback) + "]");
                return cached;
            }
            catch (UnityException)
            {
                Cleanup();
                Debug.LogWarning(SummaryMarker + " loaded=[] fallback=[" + string.Join(",", Files) + "]");
                return preview;
            }
        }

        static string LocalFolder()
        {
            try
            {
                string streaming = Application.streamingAssetsPath;
                if (string.IsNullOrEmpty(streaming) || !Path.IsPathRooted(streaming)) return null;
                var folder = new DirectoryInfo(Path.Combine(streaming, "Kvartal05E"));
                string root = folder.Root.FullName;
                if (root.Length != 3 || root[1] != ':' || root[2] != '\\') return null;
                var drive = new DriveInfo(root).DriveType;
                if (drive != DriveType.Fixed && drive != DriveType.Removable &&
                    drive != DriveType.CDRom && drive != DriveType.Ram) return null;

                for (DirectoryInfo dir = folder; dir != null; dir = dir.Parent)
                {
                    const FileAttributes flags = FileAttributes.Directory | FileAttributes.ReparsePoint;
                    if ((dir.Attributes & flags) != FileAttributes.Directory) return null;
                }
                return folder.FullName;
            }
            catch (Exception e) when (ExternalFailure(e)) { return null; }
        }

        static AudioClip TryCreate(string path, string label)
        {
            AudioClip clip = null;
            try
            {
                const FileAttributes nonFile = FileAttributes.Directory | FileAttributes.ReparsePoint;
                if ((File.GetAttributes(path) & nonFile) != 0) return null;
                int rate;
                float[] samples;
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                    if (!PackagedAudio05E.TryDecode(stream, out rate, out samples))
                        return null;

                clip = AudioClip.Create("05E Packaged " + label, samples.Length, 1, rate, false);
                if (clip && clip.SetData(samples, 0))
                {
                    clip.hideFlags = HideFlags.DontSave;
                    return clip;
                }
            }
            catch (Exception e) when (ExternalFailure(e)) { }
            if (clip) Object.Destroy(clip);
            return null;
        }

        static bool ExternalFailure(Exception e) =>
            e is IOException || e is UnauthorizedAccessException || e is SecurityException ||
            e is ArgumentException || e is NotSupportedException || e is UnityException;

        static void Cleanup()
        {
            Application.quitting -= Cleanup;
            if (cached) Object.Destroy(cached);
            cached = null;
            for (int i = 0; i < OwnedClips.Length; i++)
            {
                if (OwnedClips[i]) Object.Destroy(OwnedClips[i]);
                OwnedClips[i] = null;
            }
        }
    }
#endif
}
