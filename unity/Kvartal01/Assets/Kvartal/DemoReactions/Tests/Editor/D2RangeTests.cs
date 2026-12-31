using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Kvartal.Actors.Civilian;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.DemoPistol;
using Kvartal.DemoPistol.Editor;
using Kvartal.DemoRange;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Kvartal.DemoReactions.Tests
{
    // EditMode is the suite run by GameCI. Exercise the real session in Play Mode,
    // including its own FixedUpdate, with no second simulator or synthetic BulletHit.
    public sealed class D2RangeTests
    {
        const string Prefix = "Kvartal.D2.RangeTest.";
        const string TestScenePath = "Assets/Kvartal/DemoPistol/Generated/D2RangeTest.unity";

        [UnityTest]
        public IEnumerator CivilianKeepsItsOwnMeshDuringHitsAndFall()
        {
            const string path = "Assets/Kvartal/Actors/Civilian/CivilianHumanoid.prefab";
            yield return new EnterPlayMode();
            var room = new GameObject("Courtyard school test").transform;
            var visitor = new GameObject("Visitor outside the school").transform;
            try
            {
                room.position = new Vector3(100, 5, -100);
                visitor.position = room.position + Vector3.forward * 10;
                Transform Marker(Transform parent, string name, Vector3 localPosition)
                {
                    var marker = new GameObject(name).transform;
                    marker.SetParent(parent, false);
                    marker.localPosition = localPosition;
                    return marker;
                }
                var floor = Marker(room, "Floor", Vector3.down * .1f);
                floor.gameObject.layer = 8;
                floor.gameObject.AddComponent<BoxCollider>().size = new Vector3(8, .2f, 6);
                var markers = Marker(room, "Test characters", Vector3.zero);
                Marker(markers, "In passage", Vector3.left * 2);
                Marker(markers, "By the desk", Vector3.right);
                Marker(room, "End of passage", Vector3.forward * 2);

                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<CivilianVisual>();
                SchoolParticipants.Install(room, visitor, prefab);
                var actor = room.Find("By the desk").GetComponent<SwatActor>();
                var civilian = actor.GetComponentInChildren<CivilianVisual>();
                var renderer = civilian.GetComponentInChildren<SkinnedMeshRenderer>();
                var mesh = prefab.GetComponentInChildren<SkinnedMeshRenderer>().sharedMesh;
                var animator = civilian.GetComponentInChildren<Animator>();
                var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                var body = actor.Body;
                Assert.IsFalse(body.Armored);
                Assert.IsNotNull(body.CanStandAt);
                var simulation = new BulletSimulator();
                var world = new UnityBulletWorld { mask = 1 << actor.gameObject.layer };
                BulletHitInfo last = null;
                simulation.HitLanded += hit => last = hit;
                void AssertCivilianSkin()
                {
                    Assert.IsTrue(renderer.enabled && renderer.gameObject.activeInHierarchy);
                    Assert.AreSame(mesh, renderer.sharedMesh);
                    Assert.IsTrue(actor.Rig.Skins.All(skin => !skin.enabled));
                }
                AssertCivilianSkin();

                // Use the real bullet world, simulator and civilian's borrowed hitboxes.
                for (int i = 1; i <= 3; ++i)
                {
                    Physics.SyncTransforms();
                    var chest = actor.Rig.Bone("Bip01 Spine1").position;
                    last = null;
                    simulation.Fire(UnityAxes.ToCore(chest - Vector3.forward), UnityAxes.ToCore(Vector3.forward * 60),
                        0, 0, D1Loop.TargetDamage, "yarik");
                    simulation.Step(.04, world);
                    Assert.IsNotNull(last);
                    Assert.IsInstanceOf<SwatSegment>(last.Collider.Target);
                    Assert.AreEqual(i, body.HitCount);
                    yield return null;
                    yield return null;
                    Assert.IsTrue(i < 3 ? body.Reacting : body.Down);
                    AssertCivilianSkin();
                    Assert.IsFalse(animator.enabled);
                    Assert.That(Vector3.Distance(hips.position, actor.Rig.Bone("Bip01 Pelvis").position),
                        Is.LessThan(.12f), "The civilian pelvis follows the physics pose.");
                }
                float deadline = Time.time + 5;
                while (Time.time < deadline && !animator.enabled)
                {
                    AssertCivilianSkin();
                    yield return null;
                }
                Assert.IsTrue(animator.enabled, "The civilian Animator resumes after the physical pose.");
                Assert.IsFalse(body.Down || body.Rising);
                AssertCivilianSkin();
            }
            finally
            {
                Object.Destroy(room.gameObject);
                Object.Destroy(visitor.gameObject);
            }
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator TwoExitsThroughD1Session()
        {
            for (int i = 0; i < SceneManager.sceneCount; ++i)
                if (SceneManager.GetSceneAt(i).isDirty)
                {
                    if (Application.isBatchMode) Assert.Fail("Batch must start with clean scenes before testing D2.");
                    Assert.Ignore("Save open scenes before testing D2.");
                }
            SessionState.SetString(Prefix + "OriginalStartScene",
                AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene) ?? "");
            SessionState.SetBool(Prefix + "OwnOverride", true);

            D1BenchMenu.PrepareAcceptanceScene();
            string acceptancePath = AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene);
            D1BenchMenu.RestoreAcceptanceStartScene();
            Assert.IsNotEmpty(acceptancePath, "D1 acceptance scene path is empty.");

            Scene active = SceneManager.GetActiveScene();
            Scene staging = EditorSceneManager.OpenScene(acceptancePath, OpenSceneMode.Additive);
            try
            {
                // Keep the generated camera, plate, pipeline and session. Only this test owns the input.
                var bench = staging.GetRootGameObjects()
                    .SelectMany(r => r.GetComponentsInChildren<D1Bench>(true))
                    .Single();
                bench.enabled = false;
                Assert.IsTrue(EditorSceneManager.SaveScene(staging, TestScenePath));
            }
            finally
            {
                if (staging.IsValid() && staging.isLoaded) EditorSceneManager.CloseScene(staging, true);
                if (active.IsValid() && active.isLoaded) SceneManager.SetActiveScene(active);
            }

            var d2Scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(TestScenePath);
            Assert.IsNotNull(d2Scene);
            EditorSceneManager.playModeStartScene = d2Scene;

            yield return new EnterPlayMode();
            // Propagate failures through the test iterator before teardown reloads the domain.
            // A suspended parent can otherwise leave its resume point for the next UnityTest.
            foreach (var step in Exercise()) yield return step;
            yield return new ExitPlayMode();
        }

        [UnityTearDown]
        public IEnumerator RestoreRange()
        {
            if (Application.isPlaying) yield return new ExitPlayMode();
            D1BenchMenu.RestoreAcceptanceStartScene();
            if (SessionState.GetBool(Prefix + "OwnOverride", false))
            {
                string prior = SessionState.GetString(Prefix + "OriginalStartScene", "");
                EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(prior) ? null :
                    AssetDatabase.LoadAssetAtPath<SceneAsset>(prior);
                AssetDatabase.DeleteAsset(TestScenePath);
                SessionState.EraseBool(Prefix + "OwnOverride");
                SessionState.EraseString(Prefix + "OriginalStartScene");
            }
        }

        static IEnumerable Exercise()
        {
            var bench = Object.FindFirstObjectByType<D1Bench>();
            Assert.IsFalse(bench.enabled);
            var camera = bench.rangeCamera;
            var session = bench.session;
            var health = new PlayerHealth { Position = UnityAxes.ToCore(bench.observer.position) };
            session.BindGameplay(camera, bench.observer, D2Encounter.BulletMask, health);
            var view = session.GetComponent<D1View>();
            var yard = new GameObject("D2 test yard").transform;
            Transform Marker(string name, Vector3 position, float yaw)
            {
                var t = new GameObject(name).transform;
                t.SetParent(yard, false);
                t.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
                return t;
            }
            var start = Marker("SwatStart", new Vector3(6.90f, 0, 10.15f), -97);
            Marker("Cover", new Vector3(6.78f, 0, 6.86f), -76);
            Marker("Pane", new Vector3(7.55f, .9f, 4), -90);
            int before = GameEvents.Bus.SubscriberCount<ShotFired>();
            var encounter = D2Encounter.Install(yard, camera.transform);
            Assert.AreSame(encounter, D2Encounter.Install(yard, camera.transform));
            var actor = encounter.Officer;
            var body = actor.Body;
            var pane = encounter.Window;
            int breaks = 0, impacts = 0, falls = 0, rises = 0;
            using var glass = GameEvents.Subscribe<GlassShattered>(_ => breaks++);
            using var sounds = GameEvents.Subscribe<SwatSound>(e =>
            {
                if (e.Cue == SwatCue.Hit) impacts++;
                if (e.Cue == SwatCue.Fall) falls++;
                if (e.Cue == SwatCue.Rise) rises++;
            });
            BulletHitInfo last = null;
            void Landed(BulletHitInfo h)
            {
                last = h;
                Debug.Log($"KV-D2 CONTACT shot={session.Shots} zone={h.Zone} point={UnityAxes.ToUnity(h.Position)} " +
                    $"normal={UnityAxes.ToUnity(h.Normal)} count={body.HitCount} surface={body.LastSurface} damage={h.Damage}");
            }

            var previous = InputSystem.settings;
            var settings = Object.Instantiate(previous);
            settings.hideFlags = HideFlags.HideAndDontSave;
            settings.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            float capture = Time.captureDeltaTime;
            bool background = Application.runInBackground;
            var folder = Path.Combine(Application.isBatchMode ? Application.temporaryCachePath :
                Path.GetFullPath(Path.Combine(Application.dataPath, "../BenchOut")), "D2-" + System.Guid.NewGuid().ToString("N"));
            Mouse mouse = null;
            Keyboard keyboard = null;
            MethodInfo selectDevices = null;
            try
            {
                session.HitLanded += Landed;
                Application.runInBackground = true;
                Time.captureDeltaTime = 1f / 30;
                InputSystem.settings = settings;
                mouse = InputSystem.AddDevice<Mouse>();
                keyboard = InputSystem.AddDevice<Keyboard>();
                selectDevices = typeof(D1Session).GetMethod("SelectFixtureDevices", BindingFlags.NonPublic | BindingFlags.Instance);
                Assert.IsNotNull(selectDevices, "D1Session.SelectFixtureDevices missing.");
                selectDevices.Invoke(session, new object[] { mouse, keyboard });

                void Tick(bool press = false, bool reload = false)
                {
                    InputSystem.QueueStateEvent(keyboard, reload ? new KeyboardState(Key.R) : new KeyboardState());
                    var state = new MouseState();
                    InputSystem.QueueStateEvent(mouse, press ? state.WithButton(MouseButton.Left) : state);
                    InputSystem.Update();
                    mouse.MakeCurrent();
                    session.TickAfterView(true);
                }
                IEnumerator WaitFrames(int frames)
                {
                    for (int i = 0; i < frames; i++) { Tick(); yield return null; }
                }
                IEnumerator Fire(Vector3 point)
                {
                    int prior = session.Shots;
                    last = null;
                    camera.transform.LookAt(point);
                    Physics.SyncTransforms();
                    Tick(true);
                    Assert.AreEqual(prior + 1, session.Shots, "one press, one D1 token");
                    yield return null;
                    // Release and wait for the nearest contact or a full miss.
                    for (int i = 0; i < 140 && (i == 0 || session.ActiveBullets > 0); i++)
                    {
                        Tick();
                        yield return null;
                    }
                    Assert.Zero(session.ActiveBullets);
                }
                void Frame(string name, bool measure = false)
                {
                    string stem = Path.Combine(folder, name);
                    var result = D1FrameProbe.Capture(camera, view, stem, false);
                    Debug.Log($"KV-D2 FRAME {name} frame={Time.frameCount} shots={session.Shots} hits={body.HitCount} " +
                        $"marks={body.MarkCount} shards={pane.ActiveShards} dynamic={body.DynamicCount} " +
                        $"pipeline={result.Pipeline} sha256={result.Sha256}");
                    if (measure) MeasureVisibleParts(camera, view, actor.Rig, stem);
                }
                void Clean()
                {
                    Assert.IsFalse(actor.gameObject.activeSelf || pane.Broken);
                    Assert.IsTrue(pane.Glass.paneCollider.enabled && pane.Glass.paneVisual.activeSelf);
                    Assert.Zero(body.HitCount + body.MarkCount + body.GroundCount + body.DynamicCount + pane.ActiveShards);
                    Assert.Zero(session.Shots + session.ActiveBullets + bench.target.Hits);
                    Assert.AreEqual(before, GameEvents.Bus.SubscriberCount<ShotFired>());
                    Assert.AreEqual(1, yard.GetComponentsInChildren<SwatActor>(true).Length);
                    Assert.AreEqual(1, yard.GetComponentsInChildren<DemoPane>(true).Length);
                    Assert.AreEqual(14, yard.GetComponentsInChildren<Rigidbody>(true).Length);
                    Assert.Less(Vector3.Distance(actor.transform.position, start.position), .001f);
                    Assert.IsFalse(actor.Alert || body.Down || body.Rising);
                }

                Debug.Log("KV-D2 LOCAL EVIDENCE " + folder);
                yield return null;
                Clean();
                yield return WaitFrames(22);
                yield return Fire(camera.transform.position + Vector3.forward + Vector3.up);
                Assert.IsNull(last);
                Assert.Zero(session.HitLandedCount);
                yield return Fire(bench.target.transform.position);
                Assert.AreSame(bench.target, last.Collider.Target);
                Assert.AreEqual(1, bench.target.Hits);
                Frame("01-target");
                yield return WaitFrames(8);

                for (int pass = 1; pass <= 2; pass++)
                {
                    bench.observer.position = new Vector3(5.15f, 1.6f, 4);
                    health.Position = UnityAxes.ToCore(bench.observer.position);
                    camera.transform.LookAt(pane.Center);
                    yield return WaitFrames(18);
                    Frame(pass + "-pane");
                    yield return Fire(pane.Center);
                    Assert.AreSame(pane.Glass, last.Collider.Target);
                    Assert.AreEqual(pass, breaks);
                    Assert.AreEqual(24, pane.ActiveShards);
                    Frame(pass + "-break");
                    yield return WaitFrames(8);
                    int count = session.HitLandedCount;
                    yield return Fire(pane.Center);
                    Assert.IsNull(last, "empty frame must pass the D1 token");
                    Assert.AreEqual(count, session.HitLandedCount);
                    Assert.AreEqual(pass, breaks);
                    Assert.Zero(pane.ActiveShards);

                    // The miss, target and pane consume four of the eight rounds on pass one.
                    Tick(reload: true);
                    Assert.IsTrue(session.IsReloading);
                    yield return null;
                    yield return WaitFrames(60);
                    Assert.AreEqual(Kvartal.Weapons.PmWeapon.MagSize, session.Magazine);
                    bench.observer.position = new Vector3(6.78f, 1.50f, 6.45f);
                    health.Position = UnityAxes.ToCore(bench.observer.position);
                    encounter.AfterExit();
                    encounter.AfterExit();
                    Assert.AreEqual(before + 1, GameEvents.Bus.SubscriberCount<ShotFired>());
                    Assert.AreEqual(14, body.SegmentCount);
                    Assert.AreEqual(300, actor.Hp);
                    camera.transform.LookAt(actor.Rig.Bone("Bip01 Spine2").position);
                    Frame(pass + "-exit");
                    if (pass == 1)
                    {
                        float fov = camera.fieldOfView;
                        try
                        {
                            camera.fieldOfView = 25;
                            Frame("1-profile", true);
                        }
                        finally { camera.fieldOfView = fov; }
                    }
                    // The accepted D1Session does not expose Discharged. Exercise 05's bus separately.
                    GameEvents.Publish(new ShotFired(UnityAxes.ToCore(camera.transform.position), "rifle"));
                    yield return WaitFrames(14);
                    Assert.IsTrue(actor.Alert && actor.GoingToCover);
                    Assert.Greater(actor.Speed, 0);
                    int priorImpacts = impacts;
                    for (int i = 0; i < 7 && !body.Down; ++i)
                    {
                        var chest = actor.Rig.Bone("Bip01 Spine1");
                        camera.transform.LookAt(chest.position);
                        if (i == 0) Frame(pass + "-moving", pass == 1);
                        int previousHits = session.HitLandedCount;
                        double previousHp = actor.Hp;
                        yield return Fire(chest.position);
                        Assert.AreEqual(previousHits + 1, session.HitLandedCount);
                        Assert.IsInstanceOf<SwatSegment>(last.Collider.Target);
                        var collider = ((UnityBulletCollider)last.Collider).Collider;
                        Assert.AreSame(collider.GetComponent<SwatSegment>(), last.Collider.Target);
                        Assert.AreEqual(9, collider.gameObject.layer);
                        Assert.Less(Vector3.Dot(UnityAxes.ToUnity(last.Normal), camera.transform.forward), 0);
                        Assert.AreEqual(D1Loop.TargetDamage, last.Damage);
                        double zoneScale = last.Zone switch
                        {
                            "torso" => 0.75,
                            "arm" => 0.45,
                            "leg" => 0.6,
                            "head" => 4.0,
                            _ => 1.0
                        };
                        Assert.AreEqual(System.Math.Max(0.0, previousHp - last.Damage * zoneScale), actor.Hp, 1e-6);
                        Assert.IsTrue(actor.IsAlive);
                        Assert.AreEqual(i + 1, body.HitCount);
                        Assert.AreEqual(priorImpacts + i + 1, impacts);
                        Assert.AreEqual(body.HitCount, body.MarkCount);
                        Assert.Less(body.LastProjectionError, .16f);
                        Assert.Less(body.MarkDrift(i), .002f);
                        Frame($"{pass}-hit-{i + 1}");
                        // Fire yields at least two frames. Seven total at 30 Hz clear the 170 ms cooldown.
                        if (!body.Down) yield return WaitFrames(5);
                    }
                    Assert.IsTrue(body.Down);
                    Assert.AreEqual(14, body.DynamicCount);
                    Assert.GreaterOrEqual(body.HitCount, 4, "Three plate rounds must not drop the officer.");
                    Assert.AreEqual(body.HitCount, body.GroundCount);
                    yield return WaitFrames(12);
                    Assert.AreEqual(pass, falls);
                    camera.transform.LookAt(actor.Rig.Bone("Bip01 Pelvis").position);
                    Frame(pass + "-fall");
                    if (pass == 1)
                    {
                        yield return WaitFrames(48);
                        var pelvis = actor.Rig.Bone("Bip01 Pelvis");
                        float height = pelvis.position.y - start.position.y;
                        Assert.IsTrue(body.Down);
                        Assert.That(height, Is.InRange(.04f, .65f), "pelvis must reach the floor without tunnelling");
                        camera.transform.LookAt(pelvis.position);
                        Frame("1-ground");

                        // Give this regression a known ground displacement even on a runner
                        // whose PhysX settle leaves the body close to its original location.
                        Vector3 beforeRise = actor.transform.position;
                        var floorOffset = (pelvis.position.x >= beforeRise.x ? 1f : -1f) * Vector3.right * .8f;
                        foreach (var segment in actor.GetComponentsInChildren<SwatSegment>())
                            segment.GetComponent<Rigidbody>().position += floorOffset;
                        Physics.SyncTransforms();

                        yield return WaitFrames(22);
                        Assert.IsTrue(body.Rising);
                        Assert.Greater(Vector3.Dot(actor.transform.position - beforeRise, floorOffset.normalized), .45f,
                            "recovery must follow the body to its resting place");
                        camera.transform.LookAt(actor.Rig.Bone("Bip01 Spine1").position);
                        Frame("1-rise");
                        yield return WaitFrames(38);
                        Assert.IsFalse(body.Down || body.Rising);
                        Assert.Zero(body.DynamicCount);
                        Assert.AreEqual(1, rises);
                        Assert.Less(body.MarkDrift(0), .002f);
                        Assert.Greater(pelvis.position.y - start.position.y, height + .18f);
                        Debug.Log($"KV-D2 HEIGHT PASS floor={height:F3}m recovered={pelvis.position.y - start.position.y:F3}m");
                        camera.transform.LookAt(actor.Rig.Bone("Bip01 Spine2").position);
                        Frame("1-recovered");
                    }
                    else Assert.IsTrue(body.Down, "second reset must interrupt an active fall");

                    session.ResetSession();
                    bench.target.ClearMarks();
                    encounter.ResetEncounter();
                    yield return null; // deferred shard destruction
                    Clean();
                    camera.transform.LookAt(start.position + Vector3.up);
                    Frame(pass + "-reset");
                }
                Debug.Log($"KV-D2 RANGE PASS miss=1 target=1 exits=2 hits={impacts} falls={falls} rises={rises} " +
                    $"glass={breaks} shards=0 marks=0 staleListeners=0");
            }
            finally
            {
                session.HitLanded -= Landed;
                selectDevices?.Invoke(session, new object[] { null, null });
                if (mouse != null && mouse.added) InputSystem.RemoveDevice(mouse);
                if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
                InputSystem.settings = previous;
                Object.Destroy(settings);
                Time.captureDeltaTime = capture;
                Application.runInBackground = background;
                Object.Destroy(yard.gameObject);
            }
        }

        // Same camera and same frame. Ignore pixels that also changed in a control render.
        // No diagnostic views are kept with the local reference PNGs.
        static void MeasureVisibleParts(Camera camera, D1View view, SwatRig rig, string stem)
        {
            string probe = stem + "-probe";
            var buffer = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            Color32[] Read(string path)
            {
                Assert.IsTrue(buffer.LoadImage(File.ReadAllBytes(path + ".png")));
                return buffer.GetPixels32();
            }
            Color32[] Render()
            {
                D1FrameProbe.Capture(camera, view, probe, false);
                return Read(probe);
            }
            static bool Changed(Color32 a, Color32 b) => Mathf.Abs(a.r - b.r) >= 12 ||
                Mathf.Abs(a.g - b.g) >= 12 || Mathf.Abs(a.b - b.b) >= 12;
            try
            {
                var original = Read(stem);
                var control = Render();
                int Difference(Renderer part)
                {
                    Assert.IsTrue(part.enabled);
                    part.enabled = false;
                    Color32[] without;
                    try { without = Render(); }
                    finally { part.enabled = true; }
                    int count = 0;
                    for (int i = 0; i < original.Length; ++i)
                        if (!Changed(original[i], control[i]) && Changed(original[i], without[i])) count++;
                    return count;
                }
                int body = Difference(rig.Skins[0]);
                int rifle = Difference(rig.Rifle.GetComponent<MeshRenderer>());
                Debug.Log($"KV-D2 PIXELS {Path.GetFileName(stem)} size={buffer.width}x{buffer.height} body={body} rifle={rifle}");
                Assert.Greater(body, 0);
                Assert.Greater(rifle, 0);
            }
            finally
            {
                Object.Destroy(buffer);
                File.Delete(probe + ".png");
            }
        }
    }
}
