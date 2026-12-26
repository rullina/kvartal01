using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Kvartal.BenchTools;
using Kvartal.DemoRange.Editor;
using Kvartal.Vehicles.Pilot.Editor;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Kvartal.Game.Editor
{
    /// <summary>The one Win64 game build. The first scene opens in the game without flags.</summary>
    public static class GameBuild
    {
        const string Output = "Build/Win64/Kvartal01.exe";
        const string ReactionPath = "Assets/Kvartal/CharacterReactionDemo/CharacterReactionDemo.unity";
        const string OfficerLabPath = "Assets/Kvartal/OfficerImpactLab/OfficerImpactLab.unity";
        const string DuelPath = "Assets/Kvartal/StandingDuel/StandingDuel.unity";

        [MenuItem("Kvartal/Build game (Win64)")]
        public static void BuildWin64()
        {
            string revision = ReadSourceRevision();
            ProjectBootstrap.Apply("urp", false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11 });
            string scene = ComposeScene(revision);

            var scenes = new List<string> { scene };
            // Lab scenes stay until P1.2 moves their checks to a separate job.
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-kvReactionBuild") >= 0) scenes.Add(ReactionPath);
            scenes.Add(OfficerLabPath);
            scenes.Add(DuelPath);

            string directory = Path.GetDirectoryName(Output);
            Directory.CreateDirectory(directory);
            var result = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes.ToArray(),
                locationPathName = Output,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.StrictMode
            }).summary;
            if (result.result != BuildResult.Succeeded)
                throw new BuildFailedException($"KV-GAME BUILD {result.result}, errors={result.totalErrors}");

            File.Copy(RepositoryFile("credits/niva-pilot.txt"), Path.Combine(directory, "niva-pilot.txt"), true);
            File.Copy(RepositoryFile("credits/visual-demo.md"), Path.Combine(directory, "courtyard-credits.md"), true);
            DemoRangeBuilder.CopyNotices(directory);
            File.WriteAllText(Path.Combine(directory, "build.txt"), $"Win64 Succeeded — {scene} sha={revision}\n");
            Debug.Log($"KV-GAME BUILD PASS {result.totalSize} bytes: {Output}");
        }

        /// <summary>Generate the courtyard, add the game root, save. Returns the scene path.</summary>
        public static string ComposeScene(string revision)
        {
            string path = NivaPilotBuild.CreateCourtyard(revision);
            Scene scene = SceneManager.GetActiveScene();
            new GameObject("Game").AddComponent<KvartalGame>().Configure(revision);
            if (!EditorSceneManager.SaveScene(scene, path)) throw new BuildFailedException($"Failed to save {path}.");
            return path;
        }

        static string RepositoryFile(string relativePath) =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "../../..", relativePath));

        static string ReadSourceRevision()
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-kvRouteSource");
            if (index < 0) return "local";
            if (index + 1 >= args.Length || !Regex.IsMatch(args[index + 1], @"\A[0-9a-f]{40}\z"))
                throw new BuildFailedException("-kvRouteSource requires the full SHA from git rev-parse HEAD.");
            return args[index + 1];
        }
    }
}
