using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Kvartal.Parity.Editor
{
    /// <summary>
    /// Сборка плеера для паритетного стенда в batchmode (без -nographics: плееру нужна видеокарта):
    ///   Unity.exe -batchmode -quit -projectPath unity/Kvartal01 -buildTarget Win64
    ///       -executeMethod Kvartal.Parity.Editor.ParityBatch.Build -parity-build ПАПКА [-parity-scene Assets/…/Game.unity]
    /// Дальше плеер запускают ключами из ParityRunner (см. tools/unity-parity/Run-Parity.ps1).
    /// Не проверено: Unity в облаке не запускался.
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
                Debug.LogError("[parity] нужен -parity-build ПАПКА");
                EditorApplication.Exit(2);
                return;
            }
            string scene = Arg("-parity-scene");
            string[] scenes = scene != null
                ? new[] { scene }
                : EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0)
            {
                Debug.LogError("[parity] нет сцены: задать -parity-scene или включить сцену в Build Settings");
                EditorApplication.Exit(2);
                return;
            }
            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = System.IO.Path.Combine(dir, "KvartalParity.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development,   // счётчики отрисовки есть только в Development Build
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            Debug.Log("[parity] сборка: " + report.summary.result);
            EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}
