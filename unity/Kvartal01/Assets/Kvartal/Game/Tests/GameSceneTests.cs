using System.Linq;
using Kvartal.Game.Editor;
using Kvartal.Vehicles.Pilot;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kvartal.Game.Tests
{
    public class GameSceneTests
    {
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
