using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Kvartal.BenchTools;
using Kvartal.DemoRange;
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

        [MenuItem("Kvartal/Build game (Win64)")]
        public static void BuildWin64()
        {
            string revision = ReadSourceRevision();
            string scene = PrepareCourtyard(revision);
            var options = new BuildPlayerOptions
            {
                scenes = new[] { scene },
                locationPathName = Output,
                target = BuildTarget.StandaloneWindows64,
                extraScriptingDefines = new[] { "KVARTAL_GAME" },
                options = BuildOptions.StrictMode | BuildOptions.DetailedBuildReport
            };
            Directory.CreateDirectory(Path.GetDirectoryName(Output));
            var report = GameBuildFilter.Build(options);
            WriteNotices(Output, revision, scene, report);
        }

        internal static string PrepareCourtyard(string revision)
        {
            ProjectBootstrap.Apply("urp", false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11 });
            return ComposeScene(revision);
        }

        internal static void WriteNotices(string output, string revision, string scene, BuildReport report)
        {
            string directory = Path.GetDirectoryName(output);
            var result = report.summary;
            if (result.result != BuildResult.Succeeded)
                throw new BuildFailedException($"KV-GAME BUILD {result.result}, errors={result.totalErrors}");

            File.Copy(RepositoryFile("credits/niva-pilot.txt"), Path.Combine(directory, "niva-pilot.txt"), true);
            File.Copy(RepositoryFile("credits/visual-demo.md"), Path.Combine(directory, "courtyard-credits.md"), true);
            DemoRangeBuilder.CopyNotices(directory);
            File.WriteAllText(Path.Combine(directory, "build.txt"), $"Win64 Succeeded — {scene} sha={revision}\n");
            Debug.Log($"KV-GAME BUILD PASS {result.totalSize} bytes: {output}");
        }

        /// <summary>Generate the courtyard, add the game root, save. Returns the scene path.</summary>
        public static string ComposeScene(string revision)
        {
            string path = NivaPilotBuild.CreateCourtyard(revision);
            Scene scene = SceneManager.GetActiveScene();
            var ranges = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<CourtyardRange>(true)).ToArray();
            if (ranges.Length != 1 || !ranges[0].enabled || !ranges[0].gameObject.activeInHierarchy ||
                !ranges[0].Pilot || !ranges[0].View || !ranges[0].Feet || !ranges[0].Yard)
                throw new BuildFailedException("The game requires one active range, pilot, camera, player and yard.");
            new GameObject("Game").AddComponent<KvartalGame>().Configure(revision, ranges[0]);
            if (!EditorSceneManager.SaveScene(scene, path)) throw new BuildFailedException($"Failed to save {path}.");
            return path;
        }

        static string RepositoryFile(string relativePath) =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "../../..", relativePath));

        internal static string ReadSourceRevision()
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
