using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.SceneManagement;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Kvartal.DemoAudio.EditMode")]

namespace Kvartal.DemoAudio.Editor
{
    /// <summary>Adds only the verified 05-E recordings to a Windows CourtyardNiva build.</summary>
    public sealed class CourtyardWin64Wavs : BuildPlayerProcessor
    {
        const string TavdaPath = "Assets/Kvartal/Vehicles/NivaPilot/Generated/Tavda.unity";
        const string CourtyardScenePath = "Assets/Kvartal/Vehicles/NivaPilot/Generated/CourtyardNiva.unity";
        const string PackageFolder = "Kvartal05E";
        const string Tag = "05E_WIN64";
        const string Notice = "credits/demo-audio-05-win64-NOTICE.txt";
        // SHA-256 of the reviewed credits file at ce2e06b7 after replacing CRLF with LF.
        const string ApprovedNoticeSha = "cd069882f656bb4ad04c137444413efad6bc3523909ad4535327fa47e16e3476";

        // Exact Git originals from docs/unity/reports/05-e-audio/local-wav-sources.tsv.
        // Never use edited Editor-profile copies or follow a local manifest.
        static readonly (string Path, string Sha256)[] Verified =
        {
            ("audio/cars/idle.wav", "ed2f945bbe2dba48fa494d38e0a912bfa7a099022e5b21d1fd1e63dd909a92cc"),
            ("audio/cars/asphalt.wav", "6776d9492ca6ac630159728fcf295fb3944802459041796eea5888855b8700bf"),
            ("audio/cars/gravel.wav", "7d4c275b32cfcc0a93bb45c62cbcac97153ac789d7ca95a9d98f4588c8f4d36a"),
            ("audio/cars/pads.wav", "3c319e8055e5b5e703e03eac01337558d6ae91444cc3badc7329bc47766208a9"),
            ("audio/sfx/step_grass0.wav", "e73c6aab02c5233e356d5c58a2a5562a84e6adcc7e0cfb151319ae412b0c3eeb"),
            ("audio/sfx/step_gravel0.wav", "36fb86dc8443750d16ccff669e7497848735b67570619d9cec7bdd84003e960e")
        };

        public override int callbackOrder => 0;

        public override void PrepareForBuild(BuildPlayerContext context)
        {
            var options = context.BuildPlayerOptions;
            if (options.target != BuildTarget.StandaloneWindows64 ||
                !IncludesCourtyard(options.scenes, SceneManager.GetActiveScene().path)) return;

            // Match Windows case rules even when the build host uses a case-sensitive filesystem.
            RequireFreePackagePath(Path.Combine(Application.dataPath, "StreamingAssets"));

            string repository = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ".."));
            var approved = new List<(string Source, string Name)>(Verified.Length);
            var packed = new List<string>(Verified.Length);
            var fallback = new List<string>(Verified.Length);
            foreach (var item in Verified)
            {
                string source = Path.Combine(repository, item.Path);
                string fileName = Path.GetFileName(item.Path);
                try
                {
                    CheckOriginal(source, item.Sha256);
                    approved.Add((source, fileName));
                }
                catch (FileNotFoundException) { Fallback("source missing"); }
                catch (DirectoryNotFoundException) { Fallback("source missing"); }
                catch (InvalidDataException e) { Fallback(e.Message); }
                catch (UnauthorizedAccessException) { Fallback("source access denied"); }
                catch (IOException) { Fallback("could not read source"); }

                void Fallback(string reason) { fallback.Add(fileName + ": " + reason); }
            }

            // Never register CC BY audio in a build unless its attribution is registered first.
            if (approved.Count > 0) RegisterNotice(context, Path.Combine(repository, Notice));
            foreach (var item in approved)
            {
                try
                {
                    context.AddAdditionalPathToStreamingAssets(item.Source, PackageFolder + "/" + item.Name);
                    packed.Add(item.Name);
                }
                catch (IOException)
                {
                    fallback.Add(item.Name + ": source unavailable before packaging");
                }
                catch (ArgumentException)
                {
                    throw new BuildFailedException(Tag + ": destination conflict at StreamingAssets/" +
                        PackageFolder + "/" + item.Name + ".");
                }
            }

            string line = $"{Tag} packed={packed.Count}/{Verified.Length} [{string.Join(", ", packed)}]" +
                $" fallback={fallback.Count} [{string.Join("; ", fallback)}]";
            if (fallback.Count == 0) Debug.Log(line);
            else Debug.LogWarning(line);
        }

        static void RegisterNotice(BuildPlayerContext context, string path)
        {
            try
            {
                CheckApprovedNotice(path);
                context.AddAdditionalPathToStreamingAssets(path, PackageFolder + "/NOTICE.txt");
            }
            catch (ArgumentException)
            {
                throw new BuildFailedException(Tag + ": destination conflict at StreamingAssets/" +
                    PackageFolder + "/NOTICE.txt.");
            }
            catch (InvalidDataException e)
            {
                throw new BuildFailedException(Tag + ": " + e.Message + " Restore " + Notice +
                    " from the repository. Recordings without attribution were excluded.");
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                throw new BuildFailedException(Tag + ": missing or inaccessible attribution file " + Notice +
                    ". Recordings without attribution were excluded.");
            }
        }

        internal static void CheckApprovedNotice(string path, string approvedSha256 = ApprovedNoticeSha)
        {
            // Do not trim, accept a different encoding, or normalize any other text differences.
            var attributes = File.GetAttributes(path);
            if ((attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0)
                throw new InvalidDataException("Attribution must be a regular text file.");

            byte[] bytes;
            using (var stream = File.OpenRead(path))
            {
                long size = stream.Length;
                if (size <= 0 || size > 16 * 1024)
                    throw new InvalidDataException("Invalid attribution file size.");
                bytes = new byte[(int)size];
                int offset = 0;
                while (offset < bytes.Length)
                {
                    int count = stream.Read(bytes, offset, bytes.Length - offset);
                    if (count == 0) throw new InvalidDataException("Attribution file changed during reading.");
                    offset += count;
                }
                if (stream.ReadByte() != -1) throw new InvalidDataException("Attribution file changed during reading.");
            }

            var utf8 = new System.Text.UTF8Encoding(false, true);
            string normalized;
            try { normalized = utf8.GetString(bytes).Replace("\r\n", "\n"); }
            catch (System.Text.DecoderFallbackException e)
            {
                throw new InvalidDataException("Attribution must use UTF-8.", e);
            }
            using (var sha = SHA256.Create())
            {
                string actual = BitConverter.ToString(sha.ComputeHash(utf8.GetBytes(normalized))).Replace("-", "");
                if (!string.Equals(actual, approvedSha256, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Attribution text differs from the approved version (SHA-256).");
            }
        }

        internal static bool IncludesCourtyard(string[] scenes, string activeScenePath)
        {
            if (scenes == null || scenes.Length == 0)
                return activeScenePath == TavdaPath || string.Equals(activeScenePath, CourtyardScenePath, StringComparison.Ordinal);
            foreach (var path in scenes)
                if (path == TavdaPath || string.Equals(path, CourtyardScenePath, StringComparison.Ordinal)) return true;
            return false;
        }

        internal static void RequireFreePackagePath(string streamingAssets, string packageFolder = PackageFolder)
        {
            try
            {
                FileAttributes parent;
                try { parent = File.GetAttributes(streamingAssets); }
                catch (FileNotFoundException) { return; }
                catch (DirectoryNotFoundException) { return; }

                if ((parent & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != FileAttributes.Directory)
                    throw new BuildFailedException(Tag +
                        ": Assets/StreamingAssets must be a regular directory to verify the package path.");

                foreach (var path in Directory.EnumerateFileSystemEntries(streamingAssets))
                {
                    string name = Path.GetFileName(path);
                    if (!string.Equals(name, packageFolder, StringComparison.OrdinalIgnoreCase)) continue;
                    throw new BuildFailedException(Tag + ": Assets/StreamingAssets/" + name +
                        " conflicts with the reserved path " + packageFolder +
                        ". Move this file or directory and rebuild.");
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException ||
                                      e is System.Security.SecurityException)
            {
                throw new BuildFailedException(Tag +
                    ": failed to check Assets/StreamingAssets (" + e.GetType().Name + ").");
            }
        }

        internal static void CheckOriginal(string source, string expected)
        {
            var attributes = File.GetAttributes(source);
            if ((attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0)
                throw new InvalidDataException("expected a regular local WAV file");
            using (var wav = File.OpenRead(source))
            {
                LocalWave.RequireMonoPcm16(wav);
                wav.Position = 0;
                using (var sha = SHA256.Create())
                {
                    string actual = BitConverter.ToString(sha.ComputeHash(wav)).Replace("-", "");
                    if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("differs from the verified recording (SHA-256)");
                }
            }
        }
    }
}
