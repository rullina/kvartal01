using System;
using System.IO;
using System.Linq;
using Kvartal.DemoPistol;
using Kvartal.FpsViewmodelLab;
using Kvartal.Contracts;
using Kvartal.Vehicles.Pilot;
using Kvartal.Vehicles.Pilot.Editor;
using System.Reflection;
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
            PrepareCar();
            EditorSceneManager.OpenScene(DemoCompareRoom.ScenePath);
        }

        // The arena's car: the courtyard's Niva (assets/vehicles/niva, credits/niva-pilot.txt) as a prefab.
        [MenuItem("Kvartal/DemoCompare/Prepare Car")]
        public static void PrepareCar()
        {
            const string prefab = "Assets/Kvartal/DemoCompare/Host/Resources/DemoCompareArena/Niva.prefab";
            const string generated = "Assets/Kvartal/Vehicles/NivaPilot/Generated";
            const string glb = generated + "/niva_v2.glb";
            var source = RepositoryFile("assets/vehicles/niva/niva_v2.glb");
            if (!File.Exists(source)) throw new BuildFailedException("DemoCompare: Missing file " + source);
            Directory.CreateDirectory(generated);
            File.Copy(source, glb, true);
            AssetDatabase.ImportAsset(glb, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            AssetDatabase.Refresh();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(glb);
            if (!model) throw new BuildFailedException("niva_v2.glb: glTFast failed to create the model.");

            var car = new GameObject("Niva") { layer = CollisionLayers.ToUnityLayer(CollisionLayers.Vehicle) };
            try
            {
                var body = car.AddComponent<Rigidbody>();
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                var box = car.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, .86f, 0f);
                box.size = new Vector3(1.58f, 1.18f, 3.53f);
                var pilot = car.AddComponent<NivaPilotCar>();
                var imported = (GameObject)PrefabUtility.InstantiatePrefab(model);
                imported.transform.SetParent(car.transform, false);
                // glTFast mirrors X; turning it round puts the nose towards +Z.
                imported.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                pilot.SetModel(imported.transform);
                // The courtyard build's own material and dial steps, so the car looks the same in both.
                var glass = (Material)Courtyard("SetVehicleMaterials", imported.transform);
                Courtyard("PrepareCabin", imported.transform);
                pilot.EnableDamage(glass, (Material)Courtyard("MakeDamagedGlass", glass, false),
                    (Material)Courtyard("MakeDamagedGlass", glass, true));
                Directory.CreateDirectory(Path.GetDirectoryName(prefab));
                AssetDatabase.Refresh();
                if (!PrefabUtility.SaveAsPrefabAsset(car, prefab))
                    throw new BuildFailedException("DemoCompare: Failed to save the car prefab.");
                AssetDatabase.SaveAssets();
            }
            finally { UnityEngine.Object.DestroyImmediate(car); }
        }

        static object Courtyard(string method, params object[] arguments)
        {
            var target = typeof(NivaPilotBuild).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Static)
                ?? throw new BuildFailedException("DemoCompare: NivaPilotBuild has no method " + method);
            return target.Invoke(null, arguments);
        }

        static string RepositoryFile(string relativePath) =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "../../..", relativePath));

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
            PrepareCar();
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
            PrepareCar();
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
            File.Copy(RepositoryFile("credits/niva-pilot.txt"), Path.Combine(Path.GetDirectoryName(path), "niva-pilot.txt"), true);
            Debug.Log("DemoCompare Win64: " + path);
        }
    }
}
