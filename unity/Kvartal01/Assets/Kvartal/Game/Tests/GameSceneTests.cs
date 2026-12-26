using System.Linq;
using Kvartal.Game.Editor;
using Kvartal.Vehicles.Pilot;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kvartal.Game.Tests
{
    public class GameSceneTests
    {
        [Test]
        public void LabBuildKeepsCourtyardAtZeroAndAllManualScenes()
        {
            string[] scenes = LabBuild.Scenes("courtyard");
            Assert.AreEqual("courtyard", scenes[0]);
            CollectionAssert.AreEquivalent(new[] { "CharacterReactionDemo", "OfficerImpactLab", "StandingDuel" },
                scenes.Skip(1).Select(path => AssetDatabase.LoadAssetAtPath<SceneAsset>(path).name));
        }

        [Test]
        public void GameFilterDistinguishesLabModulesFromGameplayAndLeavesOtherBuildsAlone()
        {
            string[] labs = { "Kvartal.CharacterReactionDemo.dll", "Kvartal.OfficerImpactLab.dll",
                "Kvartal.Duel.dll", "Kvartal.Zvezda.dll", "Managed/Kvartal.DemoCompare.RoomRuntime.dll",
                "Plugins/x86_64/kv_dc_arsa.dll", "Kvartal.Bench.dll" };
            string[] game = { "Kvartal.Game.dll", "Kvartal.DemoRange.dll", "Kvartal.DemoReactions.dll",
                "Kvartal.DemoPistol.dll", "Kvartal.Vehicles.NivaPilot.dll", "Kvartal.Bootstrap.dll" };
            Assert.IsTrue(labs.All(GameBuildFilter.IsLabModule));
            Assert.IsFalse(game.Any(GameBuildFilter.IsLabModule));
            Assert.AreSame(labs, new GameBuildFilter().OnFilterAssemblies(BuildOptions.StrictMode, labs));
        }

        [Test]
        public void LabAssetCheckAllowsOnlyScriptMetadataUnderLabRoots()
        {
            const string script = "Assets/Kvartal/DemoCompare/Contracts/DemoSession.cs";
            Assert.IsFalse(GameBuildFilter.IsLabAsset(script, typeof(MonoScript)));
            Assert.IsTrue(GameBuildFilter.IsLabAsset(script, typeof(TextAsset)));
            Assert.IsTrue(GameBuildFilter.IsLabAsset("Assets/Kvartal/Zvezda/Resources/ZvezdaHUD.bytes", typeof(TextAsset)));
            Assert.IsTrue(GameBuildFilter.IsLabAsset("Assets/Kvartal/DemoCompare/ActorView/Resources/model.fbx", typeof(Mesh)));
            Assert.IsFalse(GameBuildFilter.IsLabAsset("Assets/Kvartal/DemoReactions/Resources/D2Officer.prefab", typeof(GameObject)));
        }

        [Test]
        public void GameSceneHasOneGameRootAndThePlayableCourtyard()
        {
            if (!Application.isBatchMode) Assert.Ignore("Run in a disposable batch editor: the builder saves its generated scene.");
            SceneSetup[] previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                string path = GameBuild.ComposeScene("p1.1");
                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var roots = SceneManager.GetActiveScene().GetRootGameObjects();
                var games = roots.SelectMany(root => root.GetComponentsInChildren<KvartalGame>(true)).ToArray();
                Assert.AreEqual(1, games.Length);
                Assert.AreEqual("p1.1", games[0].Revision);
                Assert.AreEqual(1, roots.SelectMany(root => root.GetComponentsInChildren<NivaPilot>(true)).Count());
            }
            finally
            {
                if (previous.Length != 0 && previous.All(scene => !string.IsNullOrEmpty(scene.path)))
                    EditorSceneManager.RestoreSceneManagerSetup(previous);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }
    }
}
