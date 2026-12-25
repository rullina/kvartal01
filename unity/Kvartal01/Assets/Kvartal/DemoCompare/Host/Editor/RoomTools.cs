using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Kvartal.DemoCompare.Host.Editor
{
    public static class RoomTools
    {
        [MenuItem("Kvartal/DemoCompare/Открыть комнату")]
        public static void Open()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(DemoCompareRoom.ScenePath);
        }

        [MenuItem("Kvartal/DemoCompare/Собрать отдельный Win64")]
        public static void BuildWin64()
        {
            // Do not modify EditorBuildSettings or replace the game's standard first scene.
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path)
                .Where(p => p != DemoCompareRoom.ScenePath).ToList();
            if (scenes.Count == 0)
                throw new BuildFailedException("Не задана обычная стартовая сцена.");
            scenes.Add(DemoCompareRoom.ScenePath);
            const string path = "Build/DemoCompare/Win64/Kvartal01.exe";
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var result = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes.ToArray(), locationPathName = path,
                target = BuildTarget.StandaloneWindows64, options = BuildOptions.StrictMode
            });
            if (result.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"DemoCompare Win64: {result.summary.result}, {result.summary.totalErrors} errors");
            Debug.Log("DemoCompare Win64: " + path);
        }
    }
}
