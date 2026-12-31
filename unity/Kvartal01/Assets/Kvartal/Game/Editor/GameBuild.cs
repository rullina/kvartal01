using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Kvartal.BenchTools;
using Kvartal.DemoRange;
using Kvartal.DemoRange.Editor;
using Kvartal.Vehicles.Pilot.Editor;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Kvartal.Game.Editor
{
    /// <summary>The one Win64 game build. The first scene opens in the game without flags.</summary>
    public static class GameBuild
    {
        // Standalone local build. The regular game and optional full district keep their entry points.
        public static void BuildSchoolWithLocalArt() => BuildLocal(true);

        public static void BuildSchoolSample()
        {
            const string path="Assets/SchoolSample.asset";
            var arrow=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/PolymindGames/STP/Resources/Kvartal/LocalArrow.prefab");
            if (!arrow || File.Exists(path)) throw new BuildFailedException("Check school sample source");
            var mesh=UnityEngine.Object.Instantiate(arrow.GetComponentInChildren<MeshFilter>().sharedMesh);
            AssetDatabase.CreateAsset(mesh,path);
            try
            {
                Directory.CreateDirectory("Build/Fixtures");
                var pack=new AssetBundleBuild {assetBundleName="sample",assetNames=new[]{path},addressableNames=new[]{"sample"}};
                if (!BuildPipeline.BuildAssetBundles("Build/Fixtures",new[]{pack},BuildAssetBundleOptions.ChunkBasedCompression,BuildTarget.StandaloneWindows64))
                    throw new BuildFailedException("School sample");
            }
            finally { AssetDatabase.DeleteAsset(path); }
        }

        const string Output = "Build/Win64/Kvartal01.exe";

        // Local content is staged outside Git. Fail before packaging if any required import is missing.
        public static void BuildWin64WithLocalArt() => BuildLocal(false);

        public static void BuildOneMapWithLocalArt() => BuildLocal(false, true);

        static void BuildLocal(bool school, bool joined = false)
        {
            LocalCrossbowBuilder.Build();
            LocalArrowBuilder.Build();
            LocalBowBuilder.Build();
            LocalShepherdBuilder.Build();
            foreach (string key in LocalRecordings.Keys)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Resources/" + key + ".wav");
                if (!LocalRecordings.Valid(key, clip))
                    throw new BuildFailedException("Missing or invalid recorded sound: " + key);
            }
            BuildGame(school, joined);
            File.Copy(RepositoryFile("credits/local-game-art.md"),
                Path.Combine(Path.GetDirectoryName(Output), "local-game-art.md"), true);
        }

        [MenuItem("Kvartal/Build game (Win64)")]
        public static void BuildWin64() => BuildGame(false);

        static void BuildGame(bool school, bool joined = false)
        {
            string revision = ReadSourceRevision();
            string scene = PrepareCourtyard(revision);
            if (school || joined)
            {
                var range = UnityEngine.Object.FindFirstObjectByType<CourtyardRange>();
                var course = GameObject.Find("Daytime courtyard");
                if (!course || !RenderSettings.sun || !range.Yard.IsChildOf(course.transform))
                    throw new BuildFailedException("Unexpected course hierarchy");
                RenderSettings.sun.transform.SetParent(null, true);
                range.Yard.SetParent(null, true);
                while (range.Yard.childCount > 0)
                    UnityEngine.Object.DestroyImmediate(range.Yard.GetChild(0).gameObject);
                range.Yard.name = joined ? "Tavda services" : "School fixtures";
                UnityEngine.Object.DestroyImmediate(course);
                if (joined)
                {
                    // Persist a separate scene. No generated course, target, route or terrain survives.
                    scene = Path.GetDirectoryName(scene).Replace('\\','/') + "/Tavda.unity";
                    range.Pilot.gameObject.AddComponent<Kvartal.Vehicles.Pilot.TavdaEntry>();
                    if (GameObject.Find("Daytime courtyard") || range.Yard.childCount != 0 ||
                        UnityEngine.Object.FindFirstObjectByType<CourtyardMission>())
                        throw new BuildFailedException("Unexpected legacy environment");
                }
                else range.Pilot.gameObject.AddComponent<Kvartal.Vehicles.Pilot.SchoolSite>();
                if (!EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), scene))
                    throw new BuildFailedException("Local scene save failed");
            }
            var options = new BuildPlayerOptions
            {
                scenes = new[] { scene },
                locationPathName = Output,
                target = BuildTarget.StandaloneWindows64,
                extraScriptingDefines = joined ? new[] { "KVARTAL_GAME", "KVARTAL_SCHOOL", "KVARTAL_ONE_MAP" } :
                    school ? new[] { "KVARTAL_GAME", "KVARTAL_SCHOOL" } : new[] { "KVARTAL_GAME" },
                options = BuildOptions.StrictMode | BuildOptions.DetailedBuildReport
            };
            Directory.CreateDirectory(Path.GetDirectoryName(Output));
            var report = GameBuildFilter.Build(options);
            WriteNotices(Output, revision, scene, report);
        }

        internal static string PrepareCourtyard(string revision)
        {
            ProjectBootstrap.Apply("urp", false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11 });
            return ComposeScene(revision);
        }

        internal static void WriteNotices(string output, string revision, string scene, BuildReport report)
        {
            string directory = Path.GetDirectoryName(output);
            var result = report.summary;
            if (result.result != BuildResult.Succeeded)
                throw new BuildFailedException($"KV-GAME BUILD {result.result}, errors={result.totalErrors}");

            File.Copy(RepositoryFile("credits/niva-pilot.txt"), Path.Combine(directory, "niva-pilot.txt"), true);
            File.Copy(RepositoryFile("credits/visual-demo.md"), Path.Combine(directory, "courtyard-credits.md"), true);
            DemoRangeBuilder.CopyNotices(directory);
            File.WriteAllText(Path.Combine(directory, "build.txt"), $"Win64 Succeeded — {scene} sha={revision}\n");
            Debug.Log($"KV-GAME BUILD PASS {result.totalSize} bytes: {output}");
        }

        /// <summary>Generate the courtyard, add the game root, save. Returns the scene path.</summary>
        public static string ComposeScene(string revision)
        {
            string path = NivaPilotBuild.CreateCourtyard(revision);
            Scene scene = SceneManager.GetActiveScene();
            var ranges = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<CourtyardRange>(true)).ToArray();
            if (ranges.Length != 1 || !ranges[0].enabled || !ranges[0].gameObject.activeInHierarchy ||
                !ranges[0].Pilot || !ranges[0].View || !ranges[0].Feet || !ranges[0].Yard)
                throw new BuildFailedException("The game requires one active range, pilot, camera, player and yard.");
            new GameObject("Game").AddComponent<KvartalGame>().Configure(revision, ranges[0]);
            if (!EditorSceneManager.SaveScene(scene, path)) throw new BuildFailedException($"Failed to save {path}.");
            return path;
        }

        static string RepositoryFile(string relativePath) =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "../../..", relativePath));

        internal static string ReadSourceRevision()
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-kvRouteSource");
            if (index < 0) return "local";
            if (index + 1 >= args.Length || !Regex.IsMatch(args[index + 1], @"\A[0-9a-f]{40}\z"))
                throw new BuildFailedException("-kvRouteSource requires the full SHA from git rev-parse HEAD.");
            return args[index + 1];
        }
    }
}
