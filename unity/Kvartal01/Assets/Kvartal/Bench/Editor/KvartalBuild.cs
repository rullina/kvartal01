// Сборка Windows 64 из командной строки (First-Run.ps1, замер конвейеров):
//   Unity -batchmode -nographics -quit -projectPath <проект> -buildTarget Win64 -executeMethod Kvartal.BenchTools.KvartalBuild.BuildWin64 -kvOut <каталог> [-kvName Kvartal01] [-kvDev]
// Сцены берутся из Build Settings. Итог пишется в <kvOut>/build.txt, код выхода 0 при успехе.
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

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

        // Только для локальной копии. В плеере нет зависимости от имени EXE, файла-маркера
        // или порядка вызова sceneLoaded. Без сборки RayFire не выпускаем пустую Boot.
        static string CarScene()
        {
            const string path = "Assets/Kvartal/Scenes/RayFireCar.unity";
            const string component = "Kvartal.School.Fracture.SpikeRayFire.RayFireCar, Kvartal.School.Fracture.SpikeRayFire";
            Type type = Type.GetType(component, true);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var car = new GameObject("Car");
            if (car.AddComponent(type) == null || !EditorSceneManager.SaveScene(scene, path))
                throw new InvalidOperationException("Не удалось сохранить сцену заезда с RayFireCar.");
            Debug.Log("KVARTAL-CAR: scene=" + path);
            return path;
        }

        static bool Build(string outDir, string name, bool development)
        {
            // The direct EXE must use the same graphics API as the CMD and auto-check.
            // Only the isolated RayFire copy is affected; the normal game stays unchanged.
            if (name == "RayFireCar")
            {
                PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
                PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11 });
            }
            string[] scenes = name == "RayFireCar"
                ? new[] { CarScene() }
                : EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0) throw new InvalidOperationException("В Build Settings нет включённых сцен.");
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
                Application.unityVersion + " Win64 " + s.result + ", " + s.totalErrors + " ошибок, " + s.totalWarnings + " предупреждений, " +
                (s.totalSize / 1048576) + " МБ, " + scenes.Length + " сцен(ы)\n");
            Debug.Log("KVARTAL-BUILD: " + s.result + ", " + (s.totalSize / 1048576) + " МБ");
            return s.result == BuildResult.Succeeded;
        }

        static string Arg(string[] args, string key)
        {
            int i = Array.IndexOf(args, key);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}
