// CI copies this file to <project>/Assets/Editor for the build (container.sh) and removes it afterward. Keep that copy out of Git.
// Unity -batchmode -quit -buildTarget Win64 -executeMethod Kvartal.Ci.CiBuild.BuildWin64 -kvOut <directory> [-kvName Kvartal01]
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Kvartal.Ci
{
    public static class CiBuild
    {
        // For projects without tests or build scenes, reaching this method proves import and compilation.
        public static void Import()
        {
            Debug.Log("KVARTAL-CI: import OK");
            EditorApplication.Exit(0);
        }

        public static void BuildWin64()
        {
            try
            {
                var args = Environment.GetCommandLineArgs();
                string outDir = Arg(args, "-kvOut") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Build", "Win64"));
                string name = Arg(args, "-kvName") ?? "Kvartal01";
                var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
                if (scenes.Length == 0)
                    throw new InvalidOperationException("В Build Settings нет включённых сцен.");
                Directory.CreateDirectory(outDir);
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = Path.Combine(outDir, name + ".exe"),
                    target = BuildTarget.StandaloneWindows64,
                    targetGroup = BuildTargetGroup.Standalone,
                    options = BuildOptions.None,
                });
                var s = report.summary;
                File.WriteAllText(Path.Combine(outDir, "build.txt"),
                    Application.unityVersion + " Win64 " + s.result + ", " + s.totalErrors + " ошибок, " +
                    s.totalWarnings + " предупреждений, " + (s.totalSize / 1048576) + " МБ, " + scenes.Length + " сцен(ы)\n");
                EditorApplication.Exit(s.result == BuildResult.Succeeded ? 0 : 1);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        static string Arg(string[] args, string key)
        {
            int i = Array.IndexOf(args, key);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}
