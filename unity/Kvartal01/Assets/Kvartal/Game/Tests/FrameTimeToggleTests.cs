using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kvartal.Game.Tests
{
    public class FrameTimeToggleTests
    {
        [Test]
        public void InstallsOnceOnlyInGameScenesAndStartsWithoutAnOverlay()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                FrameTimeToggle.Install(scene, LoadSceneMode.Additive);
                Assert.AreEqual(0, scene.rootCount);
                var root = new GameObject("Game");
                SceneManager.MoveGameObjectToScene(root, scene);
                root.AddComponent<KvartalGame>();
                FrameTimeToggle.Install(scene, LoadSceneMode.Additive);
                FrameTimeToggle.Install(scene, LoadSceneMode.Additive);
                var host = scene.GetRootGameObjects().Single(go => go.GetComponent<FrameTimeToggle>());
                Assert.AreNotSame(root, host);
                Assert.IsNull(host.GetComponent<FrameTimeOverlay>());
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
