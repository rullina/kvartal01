using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Kvartal.DemoPistol.Editor.Tests
{
    // GameCI runs EditMode: enter the generated scene to use actual Unity input and PhysX.
    public sealed class D1RangeTest
    {
        const string Prefix = "Kvartal.D1.Tests.";
        const string TestOverride = "Assets/Kvartal/DemoPistol/Generated/PreviousOverrideTest.unity";
        const string OldResourcesPrefab = "Assets/Kvartal/DemoPistol/LocalArt/Resources/D1ViewArt.prefab";

        const string DirtyAdditive = "Assets/Kvartal/DemoPistol/Generated/DirtyTest.unity";

        [SetUp]
        public void SetUp()
        {
            if (Application.isBatchMode) Assert.IsTrue(D1BenchMenu.EnsureNamedHostScenes());
            else
                for (int i = 0; i < SceneManager.sceneCount; i++)
                    if (SceneManager.GetSceneAt(i).isLoaded && string.IsNullOrEmpty(SceneManager.GetSceneAt(i).path))
                        Assert.Ignore("Save the untitled scene before running D1 tests interactively.");
        }

        [TearDown]
        public void TearDown()
        {
            D1BenchMenu.RestoreAcceptanceStartScene();
            if (SessionState.GetBool(Prefix + "OwnOverride", false))
            {
                string prior = SessionState.GetString(Prefix + "OriginalStartScene", "");
                EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(prior) ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(prior);
                AssetDatabase.DeleteAsset(TestOverride);
                SessionState.EraseBool(Prefix + "OwnOverride");
                SessionState.EraseString(Prefix + "OriginalStartScene");
            }
        }

        static SceneAsset CreatePreviousOverride()
        {
            const string root = "Assets/Kvartal/DemoPistol";
            if (!AssetDatabase.IsValidFolder(root + "/Generated")) AssetDatabase.CreateFolder(root, "Generated");
            Assert.IsFalse(File.Exists(TestOverride), "Temporary test override already exists.");
            Scene active = SceneManager.GetActiveScene();
            Scene staging = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try { Assert.IsTrue(EditorSceneManager.SaveScene(staging, TestOverride)); }
            finally
            {
                EditorSceneManager.CloseScene(staging, true);
                if (active.IsValid() && active.isLoaded) SceneManager.SetActiveScene(active);
            }
            SessionState.SetString(Prefix + "OriginalStartScene", AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene) ?? "");
            SessionState.SetBool(Prefix + "OwnOverride", true);
            var prior = AssetDatabase.LoadAssetAtPath<SceneAsset>(TestOverride);
            Assert.IsNotNull(prior);
            EditorSceneManager.playModeStartScene = prior;
            return prior;
        }

        static string[] OpenSceneSetup() => EditorSceneManager.GetSceneManagerSetup()
            .Select(s => $"{s.path}|{s.isLoaded}|{s.isActive}").ToArray();

        [Test]
        public void PreparationPreservesDirtyAdditiveContentAndRestoresOverride()
        {
            var prior = CreatePreviousOverride();
            Scene active = SceneManager.GetActiveScene();
            Assert.IsFalse(File.Exists(DirtyAdditive), "Temporary test scene already exists.");
            Scene dirty = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                Assert.IsTrue(EditorSceneManager.SaveScene(dirty, DirtyAdditive));
                var sentinel = ObjectFactory.CreateGameObject(dirty, HideFlags.None, "D1 test: unsaved sentinel");
                EditorSceneManager.MarkSceneDirty(dirty);
                Assert.IsTrue(dirty.isDirty);
                string[] before = OpenSceneSetup();

                D1BenchMenu.PrepareAcceptanceScene();

                CollectionAssert.AreEqual(before, OpenSceneSetup());
                Assert.IsTrue(sentinel != null && sentinel.scene == dirty && dirty.isDirty);
                var acceptance = EditorSceneManager.playModeStartScene;
                Assert.IsNotNull(acceptance);
                Assert.AreNotSame(prior, acceptance);
                StringAssert.EndsWith("/Acceptance.unity", AssetDatabase.GetAssetPath(acceptance));

                D1BenchMenu.RestoreAcceptanceStartScene();
                Assert.AreEqual(prior, EditorSceneManager.playModeStartScene);
                D1BenchMenu.RestoreAcceptanceStartScene();
                Assert.AreEqual(prior, EditorSceneManager.playModeStartScene, "Restore must be idempotent.");
            }
            finally
            {
                if (dirty.IsValid() && dirty.isLoaded) EditorSceneManager.CloseScene(dirty, true);
                AssetDatabase.DeleteAsset(DirtyAdditive);
                if (active.IsValid() && active.isLoaded) SceneManager.SetActiveScene(active);
            }
        }

        [Test]
        public void AcceptanceSceneSerializesLocalViewPrefabOutsideResources()
        {
            D1BenchMenu.PrepareAcceptanceScene();
            SceneAsset acceptance = EditorSceneManager.playModeStartScene;
            Assert.IsNotNull(acceptance);
            string path = AssetDatabase.GetAssetPath(acceptance);
            Scene active = SceneManager.GetActiveScene();
            Scene staging = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var view = staging.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<D1View>(true)).Single();
                var prefabProperty = new SerializedObject(view).FindProperty("artPrefab");
                Assert.IsNotNull(prefabProperty);
                var prefab = prefabProperty.objectReferenceValue as GameObject;
                Assert.IsNotNull(prefab, "Generated scene must persist an explicit art prefab reference.");
                string prefabPath = AssetDatabase.GetAssetPath(prefab);
                StringAssert.StartsWith("Assets/Kvartal/DemoPistol/LocalArt/", prefabPath);
                StringAssert.EndsWith(".prefab", prefabPath);
                StringAssert.DoesNotContain("/Resources/", prefabPath);
                var dependencies = AssetDatabase.GetDependencies(path, true);
                CollectionAssert.Contains(dependencies, prefabPath);
                CollectionAssert.DoesNotContain(dependencies, OldResourcesPrefab);
                Assert.IsNull(AssetDatabase.LoadAssetAtPath<GameObject>(OldResourcesPrefab));
            }
            finally
            {
                EditorSceneManager.CloseScene(staging, true);
                if (active.IsValid() && active.isLoaded) SceneManager.SetActiveScene(active);
            }
        }

        static void RequireCleanScenes()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                if (!SceneManager.GetSceneAt(i).isDirty) continue;
                if (Application.isBatchMode) Assert.Fail("Batch must start with clean scenes; refusing a false-green skip.");
                Assert.Ignore("Save open scenes before exercising D1 Play Mode.");
            }
        }

        [Test]
        public void GameplayKeepsOneSimulatorAndTheOriginalColliderAcrossReset()
        {
            var previous = SceneManager.GetActiveScene();
            var scratch = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                Assert.IsTrue(SceneManager.SetActiveScene(scratch));
                var player = new GameObject("D1 test observer").transform;
                player.position = new Vector3(-110, 50, 40);
                var camera = player.gameObject.AddComponent<Camera>();
                var box = new GameObject("D1 test obstacle").AddComponent<BoxCollider>();
                box.transform.position = player.position + 2 * Vector3.forward;
                Physics.SyncTransforms();
                IBulletCollider Query(IBulletWorld world)
                {
                    Assert.IsTrue(world.Raycast(UnityAxes.ToCore(player.position),
                        UnityAxes.ToCore(player.position + 3 * Vector3.forward), true, out var hit));
                    return hit.Collider;
                }
                var range = new GameObject("D1 isolated").AddComponent<D1Session>();
                var game = new GameObject("D1 gameplay").AddComponent<D1Session>();
                var health = new PlayerHealth();
                range.Bind(camera, player, 1);
                Assert.IsNull(Query(range).Target);
                Assert.IsNotInstanceOf<UnityBulletCollider>(Query(range));
                Assert.Throws<System.ArgumentNullException>(() => game.BindGameplay(camera, player, 1, null));
                var simulation = game.BindGameplay(camera, player, 1, health);
                Assert.AreSame(box, ((UnityBulletCollider)Query(game)).Collider);
                simulation.Fire(Vec3.Zero, new Vec3(0, 0, 1), 0, 0, 12, "police");
                Assert.AreEqual(1, game.ActiveBullets);
                game.ResetSession();
                Assert.Zero(simulation.Shots.Count);
                Assert.AreSame(simulation, game.BindGameplay(camera, player, 1, health));
                Assert.Throws<System.InvalidOperationException>(() => game.Bind(camera, player, 1));
                Assert.Throws<System.InvalidOperationException>(() => range.BindGameplay(camera, player, 1, health));
            }
            finally
            {
                SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scratch, true);
            }
        }

        [UnityTest]
        public IEnumerator InputThroughCollider()
        {
            RequireCleanScenes();
            CreatePreviousOverride();
            D1BenchMenu.PrepareAcceptanceScene();
            yield return new EnterPlayMode();
            float limit = Time.realtimeSinceStartup + 75f;
            while (D1Bench.AcceptanceResult == 0 && Time.realtimeSinceStartup < limit) yield return null;
            // ExitPlayMode reloads the domain: don't rely on locals crossing it.
            SessionState.SetInt(Prefix + "Result", D1Bench.AcceptanceResult);
            SessionState.SetString(Prefix + "Folder", D1Bench.LastEvidenceDirectory ?? "");
            yield return new ExitPlayMode();
            D1BenchMenu.RestoreAcceptanceStartScene();
            Assert.AreEqual(TestOverride, AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
            Assert.AreEqual(1, SessionState.GetInt(Prefix + "Result", -1), "Inspect KV-D1 log for the first failed condition.");
            if (Application.isBatchMode)
            {
                string folder = SessionState.GetString(Prefix + "Folder", "");
                D1LocalVideo.Encode(folder, "shot");
                D1LocalVideo.Encode(folder, "reload");
            }
        }

        static T FixtureField<T>(D1Bench bench, string name) where T : class =>
            typeof(D1Bench).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(bench) as T;

        [UnityTest]
        public IEnumerator DisablingFixtureRestoresSettingsAndRemovesItsOwnDevices()
        {
            RequireCleanScenes();
            D1BenchMenu.PrepareAcceptanceScene();
            yield return new EnterPlayMode();
            D1Bench bench = null;
            Mouse fixtureMouse = null;
            Keyboard fixtureKeyboard = null;
            InputSettings original = null;
            // Capture the exact devices the fixture created; physical devices are irrelevant.
            for (int i = 0; i < 10 && fixtureKeyboard == null; i++)
            {
                bench = Object.FindFirstObjectByType<D1Bench>();
                if (bench != null)
                {
                    fixtureMouse = FixtureField<Mouse>(bench, "probeMouse");
                    fixtureKeyboard = FixtureField<Keyboard>(bench, "probeKeyboard");
                    original = FixtureField<InputSettings>(bench, "previousSettings");
                }
                if (fixtureKeyboard == null) yield return null;
            }
            bool running = bench != null && fixtureMouse != null && fixtureMouse.added &&
                fixtureKeyboard != null && fixtureKeyboard.added && original != null &&
                !ReferenceEquals(InputSystem.settings, original) && D1Bench.AcceptanceResult == 0;
            if (bench != null) bench.enabled = false;
            bool settingsRestored = original != null && ReferenceEquals(InputSystem.settings, original);
            bool devicesRemoved = fixtureMouse != null && !fixtureMouse.added &&
                fixtureKeyboard != null && !fixtureKeyboard.added;
            bool aborted = D1Bench.AcceptanceResult == -1;
            // Check before exiting Play Mode so domain reload cannot mask a leak.
            SessionState.SetBool(Prefix + "AbortWasRunning", running && aborted);
            SessionState.SetBool(Prefix + "AbortSettingsRestored", settingsRestored);
            SessionState.SetBool(Prefix + "AbortDevicesRemoved", devicesRemoved);
            yield return new ExitPlayMode();
            Assert.IsTrue(SessionState.GetBool(Prefix + "AbortWasRunning", false), "Acceptance fixture did not acquire its resources or did not record the abort.");
            Assert.IsTrue(SessionState.GetBool(Prefix + "AbortSettingsRestored", false), "OnDisable must immediately restore original input settings.");
            Assert.IsTrue(SessionState.GetBool(Prefix + "AbortDevicesRemoved", false), "OnDisable must immediately remove both fixture devices.");
        }
    }
}
