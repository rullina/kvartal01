using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kvartal.Game.Tests
{
    public class FrameTimeToggleTests
    {
        [TestCase(800, 600)]
        [TestCase(1280, 720)]
        [TestCase(1920, 1080)]
        [TestCase(2560, 1440)]
        [TestCase(3840, 2160)]
        public void PanelClearsCompanionCommandsSpeedAndCrosshair(int width, int height)
        {
            int fontSize = Mathf.Clamp(height / 60, 13, 24);
            Rect panel = FrameTimeOverlay.Bounds(width, height, fontSize);
            Assert.Greater(panel.yMin, 96f, "Three command rows and padding");
            Assert.Greater(panel.yMin, 50f * Mathf.Clamp(height / 720f, .7f, 3f), "Niva speed");
            Assert.Less(panel.yMax, height / 2f - 2f, "Crosshair");
            Assert.Greater(panel.xMin, 0f);
            Assert.Less(panel.xMax, width);
        }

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
