using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Kvartal.Parity.Editor
{
    /// <summary>
    /// Build the parity harness Player in batchmode. Omit -nographics because the Player needs a GPU.
    ///   Unity.exe -batchmode -quit -projectPath unity/Kvartal01 -buildTarget Win64
    ///       -executeMethod Kvartal.Parity.Editor.ParityBatch.Build -parity-build FOLDER [-parity-scene Assets/…/Game.unity]
    /// Then run the Player with ParityRunner flags (see tools/unity-parity/Run-Parity.ps1).
    /// Unverified. Unity was not run in the cloud.
    /// </summary>
    public static class ParityBatch
    {
        static string Arg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name)
                    return args[i + 1];
            return null;
        }

        public static void Build()
        {
            string dir = Arg("-parity-build");
            if (string.IsNullOrEmpty(dir))
            {
                Debug.LogError("[parity] -parity-build FOLDER required");
                EditorApplication.Exit(2);
                return;
            }
            string scene = Arg("-parity-scene");
            string[] scenes = scene != null
                ? new[] { scene }
                : EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0)
            {
                Debug.LogError("[parity] no scene. Set -parity-scene or enable a scene in Build Settings");
                EditorApplication.Exit(2);
                return;
            }
            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = System.IO.Path.Combine(dir, "KvartalParity.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development,   // Rendering counters require a Development Build.
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            Debug.Log("[parity] build: " + report.summary.result);
            EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}
