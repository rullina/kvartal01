using System.IO;
using Kvartal.BenchTools;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Kvartal.OfficerImpactLab.Editor
{
    public static class OfficerLabBuild
    {
        const string Output = "Build/OfficerImpactLab/Win64/OfficerImpactLab.exe";

        [MenuItem("Kvartal/Стенды/I-13 · Открыть")]
        public static void Open()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(OfficerLab.ScenePath);
        }

        [MenuItem("Kvartal/Стенды/I-13 · Собрать Win64")]
        public static void BuildWin64()
        {
            ProjectBootstrap.Apply("urp", false);
            var target = BuildTarget.StandaloneWindows64;
            PlayerSettings.SetGraphicsAPIs(target, new[] { GraphicsDeviceType.Direct3D11 });
            Directory.CreateDirectory(Path.GetDirectoryName(Output));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { OfficerLab.ScenePath },
                locationPathName = Output,
                target = target,
                options = BuildOptions.StrictMode
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"I-13 Win64: {report.summary.result}, errors={report.summary.totalErrors}");
            string credits = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../credits/demo-reactions.md"));
            File.Copy(credits, Path.Combine(Path.GetDirectoryName(Output), "demo-reactions.md"), true);
            Debug.Log("KV-I13 WIN64 " + Output);
        }
    }
}
