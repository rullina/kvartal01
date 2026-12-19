using System;
using System.Collections;
using System.IO;
using Kvartal.Core.State;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Kvartal.CheckpointPreview.Tests
{
    public sealed class CheckpointPreviewPanelTests
    {
        const string ProbeRootKey = "Kvartal.CheckpointPreview.Tests.ProbeRoot";
        const string GeneratedScene = "Assets/Generated/CheckpointPreview/CheckpointPreview.unity";

        [UnityTest]
        public IEnumerator MenuSceneRestoresStationBAfterRestartingPlay()
        {
            if (!Application.isBatchMode) Assert.Ignore("The menu replaces open scenes. Run in a batch editor.");
            SessionState.SetString(ProbeRootKey + ".StartScene",
                AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene) ?? "");
            SessionState.SetString(ProbeRootKey, Path.Combine(Application.temporaryCachePath,
                "kvartal-i24-" + Guid.NewGuid().ToString("N")));

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Assert.That(EditorApplication.ExecuteMenuItem("Kvartal/Проверки/Открыть полигон контрольной точки"), Is.True);
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(GeneratedScene));
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(GeneratedScene);

            yield return new EnterPlayMode();
            yield return null;
            SaveStationBFromMenuScene();
            yield return new ExitPlayMode();

            yield return new EnterPlayMode();
            yield return null;
            RestoreStationBFromMenuScene();
            yield return new ExitPlayMode();
        }

        static CheckpointPreviewPanel StationA()
        {
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(GeneratedScene));
            var panel = UnityEngine.Object.FindFirstObjectByType<CheckpointPreviewPanel>();
            Assert.That(panel, Is.Not.Null);
            AssertPose(panel, new Vector3(0f, 1.6f, 0f), Quaternion.identity);
            return panel;
        }

        static void SaveStationBFromMenuScene()
        {
            var panel = StationA();
            string root = SessionState.GetString(ProbeRootKey, "");
            Assert.That(root, Is.Not.Empty);
            Assert.That(panel.Restore(root), Is.EqualTo(PreviewReadResult.Missing));
            panel.GoToStationB();
            AssertPose(panel, new Vector3(6f, 1.6f, 3f), Quaternion.Euler(10f, 90f, 0f));
            Assert.That(panel.Save(root), Is.EqualTo(StoreResult.Ok));
        }

        static void RestoreStationBFromMenuScene()
        {
            var panel = StationA();
            string root = SessionState.GetString(ProbeRootKey, "");
            Assert.That(root, Is.Not.Empty);
            Assert.That(panel.Restore(root), Is.EqualTo(PreviewReadResult.Ok));
            AssertPose(panel, new Vector3(6f, 1.6f, 3f), Quaternion.Euler(10f, 90f, 0f));
            Assert.That(File.Exists(Path.Combine(root, CheckpointStore.DefaultFile)), Is.False);
        }

        [UnityTearDown]
        public IEnumerator RestoreEditorState()
        {
            string root = SessionState.GetString(ProbeRootKey, "");
            if (string.IsNullOrEmpty(root)) yield break;
            if (Application.isPlaying) yield return new ExitPlayMode();

            string prior = SessionState.GetString(ProbeRootKey + ".StartScene", "");
            EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(prior)
                ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(prior);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (Directory.Exists(root)) Directory.Delete(root, true);
            SessionState.EraseString(ProbeRootKey);
            SessionState.EraseString(ProbeRootKey + ".StartScene");
        }

        [Test]
        public void RestoreMovesFreshCameraOnlyForAValidPreviewSlot()
        {
            string root = Path.Combine(Path.GetTempPath(), "kvartal-i24-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var scene = default(Scene);
            try
            {
                scene = EditorSceneManager.NewPreviewScene();
                var expectedPosition = new Vector3(6f, 1.6f, 3f);
                var expectedRotation = Quaternion.Euler(10f, 90f, 0f);
                var source = CreatePanel(scene);
                source.transform.SetPositionAndRotation(expectedPosition, expectedRotation);
                Assert.That(source.Save(root), Is.EqualTo(StoreResult.Ok));
                Assert.That(CheckpointPreviewSlot.Read(root, out var saved), Is.EqualTo(PreviewReadResult.Ok));
                Assert.That(saved.Position.X, Is.EqualTo(6).Within(.001));
                Assert.That(saved.Position.Y, Is.EqualTo(1.6).Within(.001));
                Assert.That(saved.Position.Z, Is.EqualTo(-3).Within(.001));
                Assert.That(saved.Yaw, Is.EqualTo(-Math.PI / 2).Within(.001));
                Assert.That(saved.Pitch, Is.EqualTo(-Math.PI / 18).Within(.001));
                UnityEngine.Object.DestroyImmediate(source.gameObject);

                var restored = CreatePanel(scene);
                var initialPosition = restored.transform.position;
                var initialRotation = restored.transform.rotation;
                var missingRoot = Path.Combine(root, "missing");
                Assert.That(restored.Restore(missingRoot), Is.EqualTo(PreviewReadResult.Missing));
                Assert.That(Directory.Exists(missingRoot), Is.False);
                AssertPose(restored, initialPosition, initialRotation);

                Assert.That(restored.Restore(root), Is.EqualTo(PreviewReadResult.Ok));
                AssertPose(restored, expectedPosition, expectedRotation);

                restored.transform.SetPositionAndRotation(initialPosition, initialRotation);
                File.WriteAllBytes(CheckpointPreviewSlot.PathUnder(root), new byte[] { 1, 2, 3 });
                Assert.That(restored.Restore(root), Is.EqualTo(PreviewReadResult.Unreadable));
                AssertPose(restored, initialPosition, initialRotation);
                Assert.That(File.Exists(Path.Combine(root, CheckpointStore.DefaultFile)), Is.False);
            }
            finally
            {
                if (scene.IsValid())
                    EditorSceneManager.ClosePreviewScene(scene);
                Directory.Delete(root, true);
            }
        }

        static CheckpointPreviewPanel CreatePanel(Scene scene)
        {
            var camera = EditorUtility.CreateGameObjectWithHideFlags("I-24 test camera",
                HideFlags.HideAndDontSave, typeof(Camera), typeof(CheckpointPreviewPanel));
            try
            {
                SceneManager.MoveGameObjectToScene(camera, scene);
                return camera.GetComponent<CheckpointPreviewPanel>();
            }
            catch
            {
                UnityEngine.Object.DestroyImmediate(camera);
                throw;
            }
        }

        static void AssertPose(CheckpointPreviewPanel panel, Vector3 position, Quaternion rotation)
        {
            Assert.That(Vector3.Distance(panel.transform.position, position), Is.LessThan(.001f));
            Assert.That(Quaternion.Angle(panel.transform.rotation, rotation), Is.LessThan(.1f));
        }
    }
}
