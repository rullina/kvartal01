using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kvartal.DemoAudio.Editor
{
    public sealed class CombatWin64Wavs : BuildPlayerProcessor
    {
        internal const string Notice = "credits/demo-audio-05e2-NOTICE.txt";
        internal const string NoticeSha = "c814917733a6ffe7ca069045a8fecedb016d419960300189a5966eed4ea43b5a";
        const string Folder = CombatRecordingBank.Folder;
        public override int callbackOrder => 1;

        public override void PrepareForBuild(BuildPlayerContext context)
        {
            var options = context.BuildPlayerOptions;
            if (options.target != BuildTarget.StandaloneWindows64) return;
            if (!CourtyardWin64Wavs.IncludesCourtyard(options.scenes, SceneManager.GetActiveScene().path) &&
                Environment.GetEnvironmentVariable("KV_DEMO_COMBAT_AUDIO") != "1") return;

            CourtyardWin64Wavs.RequireFreePackagePath(Path.Combine(Application.dataPath, "StreamingAssets"), Folder);
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ".."));
            var approved = new List<string>();
            foreach (var file in CombatRecordingBank.Sources)
            {
                string source = Path.Combine(root, file.Path);
                try
                {
                    CourtyardWin64Wavs.CheckOriginal(source, file.Sha256);
                    approved.Add(source);
                }
                catch (Exception e) when (e is IOException || e is InvalidDataException ||
                    e is UnauthorizedAccessException || e is System.Security.SecurityException)
                {
                    Debug.LogWarning($"05E2_WIN64 fallback={Path.GetFileName(source)} reason={e.GetType().Name}");
                }
            }

            if (approved.Count > 0)
            {
                try
                {
                    string path = Path.Combine(root, Notice);
                    CourtyardWin64Wavs.CheckApprovedNotice(path, NoticeSha);
                    context.AddAdditionalPathToStreamingAssets(path, Folder + "/NOTICE.txt");
                    foreach (string source in approved)
                        context.AddAdditionalPathToStreamingAssets(source, Folder + "/" + Path.GetFileName(source));
                }
                catch (Exception e) when (e is IOException || e is InvalidDataException ||
                    e is UnauthorizedAccessException || e is System.Security.SecurityException || e is ArgumentException)
                {
                    throw new BuildFailedException($"05E2_WIN64: проверьте {Notice} и StreamingAssets/{Folder} ({e.GetType().Name}).");
                }
            }
            Debug.Log($"05E2_WIN64 packed={approved.Count}/{CombatRecordingBank.Sources.Length}");
        }
    }
}
