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
            Component controller = car.AddComponent(type);
            if (controller == null)
                throw new InvalidOperationException("Не удалось добавить RayFireCar в сцену.");
            // Build-time material references are serialized on the scene component.
            // Runtime-created primitives alone do not retain the required URP shaders.
            var lit = CarMaterial("RayFireCarLit", "Universal Render Pipeline/Lit");
            var unlit = CarMaterial("RayFireCarUnlit", "Universal Render Pipeline/Unlit");
            var assign = type.GetMethod("AssignSurfaceMaterials");
            if (assign == null) throw new InvalidOperationException("RayFireCar: missing material assignment method.");
            assign.Invoke(controller, new object[] { lit, unlit });
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene, path))
                throw new InvalidOperationException("Не удалось сохранить сцену заезда с RayFireCar.");
            Debug.Log("KVARTAL-CAR: material references=" + lit.shader.name + ", " + unlit.shader.name);
            Debug.Log("KVARTAL-CAR: scene=" + path);
            return path;
        }

        static Material CarMaterial(string name, string shaderName)
        {
            // Generated only in the isolated spike copy (First-Run.ps1).
            string dir = ProjectBootstrap.RenderingDir;
            Directory.CreateDirectory(dir);
            Shader shader = Shader.Find(shaderName);
            if (!shader || shader.name != shaderName)
                throw new InvalidOperationException("RayFireCar: required shader absent: " + shaderName);
            string assetPath = dir + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (!material)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, assetPath);
            }
            else material.shader = shader;
            material.color = Color.white;
            EditorUtility.SetDirty(material);
            return material;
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
