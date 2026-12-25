// Windows 64-bit command-line build for pipeline benchmarks (First-Run.ps1).
//   Unity -batchmode -nographics -quit -projectPath <project> -buildTarget Win64 -executeMethod Kvartal.BenchTools.KvartalBuild.BuildWin64 -kvOut <directory> [-kvName Kvartal01] [-kvDev]
// Use scenes from Build Settings. Write results to <kvOut>/build.txt and exit with code 0 on success.
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Kvartal.BenchTools
{
    public static class KvartalBuild
    {
        [MenuItem("Kvartal/Собрать Win64 в Build/Win64")]
        public static void BuildFromMenu()
        {
            Build("Build/Win64", "Kvartal01", false);
        }

        public static void BuildWin64()
        {
            int code = 1;
            try
            {
                string[] args = Environment.GetCommandLineArgs();
                string outDir = Arg(args, "-kvOut") ?? "Build/Win64";
                string name = Arg(args, "-kvName") ?? "Kvartal01";
                code = Build(outDir, name, Array.IndexOf(args, "-kvDev") >= 0) ? 0 : 1;
            }
            catch (Exception e) { Debug.LogException(e); }
            EditorApplication.Exit(code);
        }

        static bool Build(string outDir, string name, bool development)
        {
            string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0) throw new InvalidOperationException("No scenes enabled in Build Settings.");
            Directory.CreateDirectory(outDir);
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = Path.Combine(outDir, name + ".exe"),
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = development ? BuildOptions.Development : BuildOptions.None,
            });
            BuildSummary s = report.summary;
            File.WriteAllText(Path.Combine(outDir, "build.txt"),
                Application.unityVersion + " Win64 " + s.result + ", " + s.totalErrors + " errors, " + s.totalWarnings + " warnings, " +
                (s.totalSize / 1048576) + " MB, " + scenes.Length + " scene(s)\n");
            Debug.Log("KVARTAL-BUILD: " + s.result + ", " + (s.totalSize / 1048576) + " MB");
            return s.result == BuildResult.Succeeded;
        }

        static string Arg(string[] args, string key)
        {
            int i = Array.IndexOf(args, key);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}
