using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Kvartal.BodyLab.Editor
{
    public static class Player
    {
        [MenuItem("Kvartal/BodyLab/Build Win64")]
        public static void Build()
        {
            const string scene = "Assets/Kvartal/BodyLab/BodyLab.unity";
            var loaded = EditorSceneManager.OpenScene(scene);
            foreach (var name in new[] { "kv_p21_arsa", "delirium_physics" })
            {
                string dll = "Assets/Plugins/x86_64/" + name + ".dll";
                if (!(AssetImporter.GetAtPath(dll) is PluginImporter plugin))
                    throw new BuildFailedException("Missing " + dll);
                plugin.SetCompatibleWithAnyPlatform(false);
                plugin.SetCompatibleWithEditor(false);
                plugin.SetCompatibleWithPlatform(BuildTarget.StandaloneWindows64, true);
                plugin.SetPlatformData(BuildTarget.StandaloneWindows64, "CPU", "x86_64");
                plugin.SaveAndReimport();
            }
            // Stage a model reference only in this build's temporary scene.
            const string dir = "Assets/BodyLabGenerated";
            Directory.CreateDirectory(dir);
            var src = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../assets/vehicles/niva/niva_v2.glb"));
            const string model = dir + "/Niva.glb";
            File.Copy(src, model, true);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var lab = Object.FindFirstObjectByType<BodyLab>();
            lab.niva = AssetDatabase.LoadAssetAtPath<GameObject>(model);
            if (!lab.niva || !Resources.Load<GameObject>("DemoCompareModels/Civilian") ||
                !Resources.Load<GameObject>("DemoCompareModels/Tactical"))
                throw new BuildFailedException("Missing Niva or fighter model");
            const string staged = dir + "/Run.unity";
            if (!EditorSceneManager.SaveScene(loaded, staged, true)) throw new BuildFailedException(staged);
            Directory.CreateDirectory("Build/BodyLab");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = new[] {staged}, locationPathName = "Build/BodyLab/BodyLab.exe",
                target = BuildTarget.StandaloneWindows64, options = BuildOptions.StrictMode
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException(report.summary.result.ToString());
        }
    }
}
