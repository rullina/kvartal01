using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace Kvartal.Game.Editor
{
    // Build callbacks apply to every player in the project. Scope filtering to GameBuild only.
    public sealed class GameBuildFilter : IFilterBuildAssemblies
    {
        const string Bridge = "Assets/Plugins/x86_64/kv_dc_arsa.dll";
        static bool buildingGame;
        static bool usesWeaponRig;

        static readonly HashSet<string> LabModules = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Kvartal.CharacterReactionDemo", "Kvartal.OfficerImpactLab", "Kvartal.Duel", "Kvartal.Zvezda",
            "Kvartal.Actors.Navigation.Sandbox", "Kvartal.SandboxPhysics", "Kvartal.Bench",
            "Kvartal.CheckpointPreview", "Kvartal.School.FirePreview", "Kvartal.Sound.FootstepPreview",
            "Kvartal.Parity", "Kvartal.VisualDemo", "kv_dc_arsa"
        };

        public static bool IsLabModule(string path)
        {
            string name = Path.GetFileNameWithoutExtension(path);
            return name.StartsWith("Kvartal.DemoCompare.", StringComparison.OrdinalIgnoreCase)
                || (!usesWeaponRig && name == "Kvartal.FpsViewmodelLab")
                || LabModules.Contains(name);
        }

        public int callbackOrder => 0;
        public string[] OnFilterAssemblies(BuildOptions options, string[] assemblies) =>
            buildingGame ? assemblies.Where(path => !IsLabModule(path)).ToArray() : assemblies;

        static readonly string[] LabRoots = { "Assets/Kvartal/DemoCompare/", "Assets/Kvartal/Zvezda/" };

        // Unity records MonoScript metadata even for excluded assemblies. Check executable
        // code in the player DLLs and reject every other kind of packed lab content.
        public static bool IsLabAsset(string path, Type type) =>
            !string.IsNullOrEmpty(path) && LabRoots.Any(root => path.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            && !(type == typeof(MonoScript) && path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase));

        internal static BuildReport Build(BuildPlayerOptions options)
        {
            // Unity includes Resources even when no scene or script references them. Rename just
            // those folders for the synchronous build, preserving GUIDs and restoring on failure.
            var moved = new Stack<string>();
            var bridge = AssetImporter.GetAtPath(Bridge) as PluginImporter;
            try
            {
                foreach (string root in LabRoots)
                foreach (string folder in Directory.GetDirectories(root, "Resources", SearchOption.AllDirectories))
                {
                    string path = folder.Replace('\\', '/');
                    Move(path, path + ".LabOnly");
                    moved.Push(path);
                }
                bridge?.SetIncludeInBuildDelegate(_ => false);
                // The shared FPS animator belongs in the player only when the courtyard uses it.
                usesWeaponRig = AssetDatabase.GetDependencies(options.scenes)
                    .Contains("Assets/Kvartal/FpsViewmodelLab/FpsViewmodelLab.cs");
                buildingGame = true;
                var report = BuildPipeline.BuildPlayer(options);
                if (report.summary.result == BuildResult.Succeeded)
                {
                    string directory = Path.GetDirectoryName(options.locationPathName);
                    foreach (string file in Directory.EnumerateFiles(directory, "*.dll", SearchOption.AllDirectories))
                        if (IsLabModule(file)) throw new BuildFailedException($"Lab library in game: {file}");
                    foreach (var pack in report.packedAssets)
                    foreach (var asset in pack.contents)
                        if (IsLabAsset(asset.sourceAssetPath, asset.type))
                            throw new BuildFailedException($"Lab asset in game: {asset.sourceAssetPath}");
                }
                return report;
            }
            finally
            {
                buildingGame = false;
                usesWeaponRig = false;
                bridge?.SetIncludeInBuildDelegate(null);
                foreach (string path in moved) Move(path + ".LabOnly", path);
            }
        }

        static void Move(string from, string to)
        {
            string error = AssetDatabase.MoveAsset(from, to);
            if (!string.IsNullOrEmpty(error)) throw new BuildFailedException($"{from} -> {to}: {error}");
        }
    }
}
