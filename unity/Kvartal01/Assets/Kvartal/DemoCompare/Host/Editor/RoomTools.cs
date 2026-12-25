using System;
using System.IO;
using System.Linq;
using Kvartal.DemoPistol;
using Kvartal.FpsViewmodelLab;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Kvartal.DemoCompare.Host.Editor
{
    public static class RoomTools
    {
        [MenuItem("Kvartal/DemoCompare/Open Room")]
        public static void Open()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("DemoCompare: Exit Play Mode before opening the room.");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            PrepareFirstPerson();
            EditorSceneManager.OpenScene(DemoCompareRoom.ScenePath);
        }

        [MenuItem("Kvartal/DemoCompare/Prepare Arms and Weapons")]
        public static void PrepareFirstPerson()
        {
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new BuildFailedException("DemoCompare: Prepare weapons before entering Play Mode.");
            PrepareWeapons();
            const string prefab = "Assets/Kvartal/DemoCompare/Host/Resources/DemoCompareFirstPerson/Pistol.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefab) != null) return;

            var previous = SceneManager.GetActiveScene();
            var scratch = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try { D1ModelSetup.Prepare(scratch, prefab); }
            finally
            {
                EditorSceneManager.CloseScene(scratch, true);
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            }
        }

        // M1911, AKX200 and knife need the licensed packages staged by tools/fps-viewmodel-lab/stage.py.
        // Without them the room keeps the PM pistol.
        static void PrepareWeapons()
        {
            if (!AssetDatabase.IsValidFolder("Assets/FpsViewmodelLabLocal"))
            {
                Debug.LogWarning("DemoCompare: FPS packages are not staged, the room keeps the PM pistol.");
                return;
            }
            FpsViewmodelLabScene.SaveRoomRig(
                "Assets/Kvartal/DemoCompare/Host/Resources/DemoCompareFirstPerson/Weapons.prefab");
        }

        [MenuItem("Kvartal/DemoCompare/Build Standalone Win64")]
        public static void BuildWin64()
        {
            PrepareFirstPerson();
            // Do not modify EditorBuildSettings or replace the game's standard first scene.
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path)
                .Where(p => p != DemoCompareRoom.ScenePath).ToList();
            if (scenes.Count == 0)
                throw new BuildFailedException("No default startup scene is configured.");
            scenes.Add(DemoCompareRoom.ScenePath);
            BuildWindows(scenes.ToArray(), "Build/DemoCompare/Win64/Kvartal01.exe");
        }

        public static void BuildRoomOnlyWin64()
        {
            // Batch mode starts on an untitled scene, which forbids the additive scratch scenes below.
            EditorSceneManager.OpenScene(DemoCompareRoom.ScenePath);
            PrepareFirstPerson();
            const string pluginPath = "Assets/Plugins/x86_64/kv_dc_arsa.dll";
            if (!(AssetImporter.GetAtPath(pluginPath) is PluginImporter importer))
                throw new BuildFailedException("DemoCompare: ARSA Windows bridge missing at " + pluginPath);
            importer.SetCompatibleWithAnyPlatform(false);
            importer.SetCompatibleWithEditor(true);
            importer.SetEditorData("OS", "Windows");
            importer.SetEditorData("CPU", "x86_64");
            importer.SetCompatibleWithPlatform(BuildTarget.StandaloneWindows64, true);
            importer.SetPlatformData(BuildTarget.StandaloneWindows64, "CPU", "x86_64");
            importer.SaveAndReimport();

            var output = Environment.GetEnvironmentVariable("KV_DEMOCOMPARE_WIN64_EXE");
            if (string.IsNullOrEmpty(output))
                output = "Build/DemoCompare/Standalone/DemoCompare.exe";
            BuildWindows(new[] { DemoCompareRoom.ScenePath }, output);
        }

        static void BuildWindows(string[] scenes, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var result = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes, locationPathName = path,
                target = BuildTarget.StandaloneWindows64, options = BuildOptions.StrictMode
            });
            if (result.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"DemoCompare Win64: {result.summary.result}, {result.summary.totalErrors} errors");
            Debug.Log("DemoCompare Win64: " + path);
        }
    }
}
