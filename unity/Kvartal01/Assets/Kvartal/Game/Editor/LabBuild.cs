using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;

namespace Kvartal.Game.Editor
{
    public static class LabBuild
    {
        const string Output = "Build/Labs/Win64/Kvartal01.exe";

        // The duel returns to index zero. The officer entry check also exercises normal startup.
        public static string[] Scenes(string courtyard) => new[]
        {
            courtyard,
            "Assets/Kvartal/CharacterReactionDemo/CharacterReactionDemo.unity",
            "Assets/Kvartal/OfficerImpactLab/OfficerImpactLab.unity",
            "Assets/Kvartal/StandingDuel/StandingDuel.unity",
            "Assets/Kvartal/EnemyBrain/Lab/EnemyBrain.unity"
        };

        [MenuItem("Kvartal/Build labs (Win64)")]
        public static void BuildWin64()
        {
            string revision = GameBuild.ReadSourceRevision();
            string scene = GameBuild.PrepareCourtyard(revision);
            Directory.CreateDirectory(Path.GetDirectoryName(Output));
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = Scenes(scene),
                locationPathName = Output,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.StrictMode
            });
            GameBuild.WriteNotices(Output, revision, string.Join(", ", Scenes(scene)), report);
        }
    }
}
