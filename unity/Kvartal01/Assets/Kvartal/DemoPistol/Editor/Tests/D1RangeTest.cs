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
using UnityEngine.Rendering;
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
        public void FrameProbeRejectsNullDeviceBeforeRendering()
        {
            var error = Assert.Throws<System.InvalidOperationException>(
                () => D1FrameProbe.RequireGraphicsDevice(GraphicsDeviceType.Null));
            StringAssert.Contains("-nographics", error.Message);
            Assert.DoesNotThrow(() => D1FrameProbe.RequireGraphicsDevice(GraphicsDeviceType.Direct3D11));
        }

        [Test]
        public void GameplayKeepsOneSimulatorAndTheOriginalColliderAcrossReset()
        {
            var scratch = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                GameObject Create(string name) => ObjectFactory.CreateGameObject(scratch, HideFlags.None, name);
                var player = Create("D1 test observer").transform;
                player.position = new Vector3(-110, 50, 40);
                var camera = player.gameObject.AddComponent<Camera>();
                var box = Create("D1 test obstacle").AddComponent<BoxCollider>();
                box.transform.position = player.position + 2 * Vector3.forward;
                Physics.SyncTransforms();
                IBulletCollider Query(IBulletWorld world)
                {
                    Assert.IsTrue(world.Raycast(UnityAxes.ToCore(player.position),
                        UnityAxes.ToCore(player.position + 3 * Vector3.forward), true, out var hit));
                    return hit.Collider;
                }
                var range = Create("D1 isolated").AddComponent<D1Session>();
                var game = Create("D1 gameplay").AddComponent<D1Session>();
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

        [Test]
        public void PreparedMakarovSitsForwardInHandsWithoutFloatingSpareMagazine()
        {
            const string artPath = "Assets/Kvartal/DemoPistol/LocalArt/D1ViewArt.prefab";
            D1BenchMenu.PrepareArt();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(artPath);
            Assert.IsNotNull(prefab, "Prepared prefab must exist at " + artPath);

            Scene active = SceneManager.GetActiveScene();
            Scene scratch = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scratch);
                instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var root = instance.transform;
                var view = instance.GetComponent<D1View>();
                Assert.IsNotNull(view);
                Assert.IsNotNull(view.hands);
                Assert.IsNotNull(view.pistol);
                Assert.IsNotNull(view.idleClip);
                view.idleClip.SampleAnimation(view.hands, 0f);

                Transform FindChild(Transform scope, string name)
                {
                    var match = scope.GetComponentsInChildren<Transform>(true)
                        .FirstOrDefault(t => string.Equals(t.name, name, System.StringComparison.Ordinal));
                    Assert.IsNotNull(match, $"Missing node '{name}' under '{scope.name}'.");
                    return match;
                }

                Vector3 BoundsCenter(Transform node)
                {
                    var renderer = node.GetComponentInChildren<Renderer>(true);
                    Assert.IsNotNull(renderer, $"Missing Renderer under '{node.name}'.");
                    return root.InverseTransformPoint(renderer.bounds.center);
                }

                // 1. Hands face forward along +Z with left arm at -X and right arm at +X.
                Vector3 leftArm = root.InverseTransformPoint(FindChild(view.hands.transform, "UpArm_L_03").position);
                Vector3 rightArm = root.InverseTransformPoint(FindChild(view.hands.transform, "UpArm_R_09").position);
                Vector3 handTrigger = root.InverseTransformPoint(FindChild(view.hands.transform, "Trigger_060").position);
                Assert.Less(leftArm.x, -0.1f, $"Left arm should sit on -X, got {leftArm}.");
                Assert.Greater(rightArm.x, 0.1f, $"Right arm should sit on +X, got {rightArm}.");
                Assert.Less(leftArm.z, -0.2f, $"Left arm should sit behind camera origin (-Z), got {leftArm}.");
                Assert.Less(rightArm.z, -0.2f, $"Right arm should sit behind camera origin (-Z), got {rightArm}.");

                // 2. Pistol mount must be parented to the non-recoiling pistol frame bone PBody_058.
                Transform mount = FindChild(root, "D1ArtMount");
                Assert.AreEqual("PBody_058", mount.parent.name, $"Unexpected D1ArtMount parent: {mount.parent.name}.");

                // 3. Barrel points forward (+Z) and roughly horizontal.
                Vector3 rearSight = BoundsCenter(FindChild(view.pistol.transform, "mark_back_low.002"));
                Vector3 frontSight = BoundsCenter(FindChild(view.pistol.transform, "mark_front_low.002"));
                Vector3 barrelDir = (frontSight - rearSight).normalized;
                Assert.Greater(barrelDir.z, 0.95f, $"Barrel must point forward (+Z), dir={barrelDir}, rear={rearSight}, front={frontSight}.");
                Assert.Less(Mathf.Abs(barrelDir.y), 0.15f, $"Barrel must stay horizontal, dir={barrelDir}, rear={rearSight}, front={frontSight}.");

                // 4. Front sight sits above the frame/grip center.
                Vector3 frameCenter = BoundsCenter(FindChild(view.pistol.transform, "base_low.002"));
                Assert.Greater(frontSight.y, frameCenter.y, $"Front sight {frontSight} must be above frame center {frameCenter}.");

                // 5. Makarov trigger sits inside the hand trigger region.
                Vector3 pmTrigger = BoundsCenter(FindChild(view.pistol.transform, "kurock_low.002"));
                float triggerDist = Vector3.Distance(pmTrigger, handTrigger);
                Assert.Less(triggerDist, 0.045f, $"PM trigger {pmTrigger} too far from hand Trigger_060 {handTrigger} (dist={triggerDist:F4}).");

                // 6. Floating spare magazine is hidden; in-grip magazine is visible and bound.
                Transform spareMag = FindChild(view.pistol.transform, "oboima_low.002");
                Transform inGripMag = FindChild(view.pistol.transform, "oboima_low.003");
                var spareRenderer = spareMag.GetComponentInChildren<Renderer>(true);
                var inGripRenderer = inGripMag.GetComponentInChildren<Renderer>(true);
                Assert.IsNotNull(spareRenderer);
                Assert.IsNotNull(inGripRenderer);
                Assert.IsFalse(spareRenderer.enabled, "Floating spare magazine oboima_low.002 must be hidden.");
                Assert.IsTrue(inGripRenderer.enabled, "In-grip magazine oboima_low.003 must be visible.");
                Assert.AreSame(inGripMag, view.magazine, "D1View.magazine must point to oboima_low.003.");

                // 7. Slide group contains the real slide and recoils backward along -Z.
                Transform slideBody = FindChild(view.pistol.transform, "head_base_low.002");
                Assert.IsNotNull(view.slide);
                Assert.IsTrue(slideBody.IsChildOf(view.slide), "head_base_low.002 must be parented under D1View.slide.");
                Vector3 beforeSlide = root.InverseTransformPoint(slideBody.position);
                view.slide.localPosition += Vector3.back * 0.018f;
                Vector3 afterSlide = root.InverseTransformPoint(slideBody.position);
                Vector3 slideDelta = afterSlide - beforeSlide;
                Assert.Less(slideDelta.z, -0.005f, $"Slide recoil must move backward (-Z), got delta={slideDelta}.");
            }
            finally
            {
                if (scratch.IsValid() && scratch.isLoaded) EditorSceneManager.CloseScene(scratch, true);
                if (active.IsValid() && active.isLoaded) SceneManager.SetActiveScene(active);
            }
        }
    }
}
