using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kvartal.DemoAudio.Editor
{
    /// <summary>Adds only the verified 05-E recordings to a Windows CourtyardNiva build.</summary>
    public sealed class CourtyardWin64Wavs : BuildPlayerProcessor
    {
        const string Courtyard = "CourtyardNiva";
        const string PackageFolder = "Kvartal05E";
        const string Tag = "05E_WIN64";
        const string Notice = "credits/demo-audio-05-win64-NOTICE.txt";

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
            if (options.target != BuildTarget.StandaloneWindows64 || !IncludesCourtyard(options.scenes)) return;

            // Unity also copies project StreamingAssets itself. A reserved path there cannot be
            // silently skipped: user files could enter the build or collide later in Unity's copy.
            string reserved = Path.Combine(Application.dataPath, "StreamingAssets", PackageFolder);
            if (Directory.Exists(reserved) || File.Exists(reserved))
                throw new BuildFailedException(Tag + ": Assets/StreamingAssets/Kvartal05E зарезервирован. " +
                    "Переместите находящиеся там файлы за пределы StreamingAssets и повторите сборку.");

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
                catch (FileNotFoundException) { Fallback("исходник отсутствует"); }
                catch (DirectoryNotFoundException) { Fallback("исходник отсутствует"); }
                catch (InvalidDataException e) { Fallback(e.Message); }
                catch (UnauthorizedAccessException) { Fallback("нет доступа к исходнику"); }
                catch (IOException) { Fallback("не удалось прочитать исходник"); }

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
                    fallback.Add(item.Name + ": исходник недоступен перед упаковкой");
                }
                catch (ArgumentException)
                {
                    throw new BuildFailedException(Tag + ": конфликт назначения StreamingAssets/" +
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
                var file = new FileInfo(path);
                if (!file.Exists || file.Length == 0 || file.Length > 16 * 1024 ||
                    (file.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidDataException();
                context.AddAdditionalPathToStreamingAssets(path, PackageFolder + "/NOTICE.txt");
            }
            catch (ArgumentException)
            {
                throw new BuildFailedException(Tag + ": конфликт назначения StreamingAssets/" +
                    PackageFolder + "/NOTICE.txt.");
            }
            catch (Exception e) when (e is IOException || e is InvalidDataException || e is UnauthorizedAccessException)
            {
                throw new BuildFailedException(Tag + ": отсутствует или недоступна атрибуция " + Notice +
                    ". Записи без атрибуции не добавлены.");
            }
        }

        static bool IncludesCourtyard(string[] scenes)
        {
            // Per 6000.3 BuildPlayerOptions.scenes, an empty list uses the open scene.
            if (scenes == null || scenes.Length == 0)
                return SceneManager.GetActiveScene().name == Courtyard;
            foreach (var path in scenes)
                if (Path.GetFileNameWithoutExtension(path) == Courtyard) return true;
            return false;
        }

        static void CheckOriginal(string source, string expected)
        {
            var attributes = File.GetAttributes(source);
            if ((attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0)
                throw new InvalidDataException("ожидался обычный локальный WAV-файл");
            using (var wav = File.OpenRead(source))
            {
                LocalWave.RequireMonoPcm16(wav);
                wav.Position = 0;
                using (var sha = SHA256.Create())
                {
                    string actual = BitConverter.ToString(sha.ComputeHash(wav)).Replace("-", "");
                    if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("отличается от проверенной записи (SHA-256)");
                }
            }
        }
    }
}
