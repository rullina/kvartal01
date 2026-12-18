using System.Collections;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.DemoReactions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine.Rendering.Universal;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace Kvartal.DemoPistol.Editor.Tests
{
    // Only on the verification branch. No D2 assembly reference in the standalone D1 PR.
    public sealed class D1D2GameplayTests
    {
        [UnityTest]
        public IEnumerator TwoPassesWithSharedSession()
        {
            Assert.IsTrue(D1BenchMenu.EnsureNamedHostScenes());
            D1BenchMenu.PrepareArt();
            yield return new EnterPlayMode();
            yield return Exercise();
            yield return new ExitPlayMode();
        }

        [UnityTearDown]
        public IEnumerator LeavePlayMode()
        {
            if (Application.isPlaying) yield return new ExitPlayMode();
        }

        static IEnumerator Exercise()
        {
            var root = new GameObject("D1+D2 disposable fixture").transform;
            root.position = new Vector3(-52, 3, 47);
            Transform At(string name, Vector3 local, int layer = 0)
            {
                var t = new GameObject(name) { layer = layer }.transform;
                t.SetParent(root, false);
                t.localPosition = local;
                return t;
            }
            BoxCollider Box(string name, Vector3 center, Vector3 size, int layer)
            {
                var box = At(name, center, layer).gameObject.AddComponent<BoxCollider>();
                box.size = size;
                return box;
            }

            var pipeline = root.gameObject.AddComponent<D1RangePipeline>();
            pipeline.enabled = false;
            pipeline.fallback = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(
                "Assets/Kvartal/DemoPistol/Generated/RangePipeline.asset");
            pipeline.enabled = true;
            var sun = At("Range lighting", Vector3.zero).gameObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 2.1f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(46, -147, 0);
            var fill = At("Fill", Vector3.zero).gameObject.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.intensity = .65f;
            fill.transform.rotation = Quaternion.Euler(25, 32, 0);
            void Show(BoxCollider box, Color colour)
            {
                var surface = new GameObject("Surface");
                surface.transform.SetParent(box.transform, false);
                surface.transform.localScale = box.size;
                surface.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = colour };
                material.SetFloat("_Smoothness", .1f);
                surface.AddComponent<MeshRenderer>().sharedMaterial = material;
            }
            At("SwatStart", Vector3.zero);
            At("Cover", Vector3.zero);
            At("Pane", new Vector3(3, .9f, 6)).localRotation = Quaternion.Euler(0, -90, 0);
            var floor = Box("Floor", new Vector3(0, -.1f, 3), new Vector3(24, .2f, 20), 8);
            Show(floor, new Color(.36f, .39f, .41f));
            var wall = Box("Wall", new Vector3(0, 1.5f, 2), new Vector3(4, 3, .25f), 8).gameObject;
            var plate = Box("Plate", new Vector3(-5, 1.6f, 6), new Vector3(.15f, 1, 1), 0)
                .gameObject.AddComponent<D1Target>();
            var behind = Box("Behind glass", new Vector3(6, 2, 6), new Vector3(.15f, 1, 1), 0)
                .gameObject.AddComponent<D1Target>();
            Show(plate.GetComponent<BoxCollider>(), new Color(.93f, .64f, .19f));
            Show(behind.GetComponent<BoxCollider>(), new Color(.93f, .64f, .19f));
            Show(wall.GetComponent<BoxCollider>(), new Color(.56f, .60f, .64f));
            var player = Box("Player", 6 * Vector3.forward, new Vector3(.65f, 1.7f, .45f), 11);
            player.center = .8f * Vector3.up;
            var camera = At("Eye", Vector3.zero).gameObject.AddComponent<Camera>();
            camera.enabled = false;
            camera.nearClipPlane = .025f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.64f, .76f, .84f);
            camera.aspect = 16f / 9;
            var view = root.gameObject.AddComponent<D1View>();
            view.artPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Kvartal/DemoPistol/LocalArt/D1ViewArt.prefab");
            Assert.NotNull(view.artPrefab);
            camera.transform.SetParent(player.transform, false);
            camera.transform.localPosition = 1.6f * Vector3.up;
            var health = new PlayerHealth { Position = UnityAxes.ToCore(player.transform.position) };
            var receiver = player.gameObject.AddComponent<D2HealthReceiver>();
            receiver.Health = health;
            var session = root.gameObject.AddComponent<D1Session>();
            var audio = root.gameObject.AddComponent<D1BenchAudio>();
            var sim = session.BindGameplay(camera, player.transform, D2Encounter.BulletMask, health);
            var encounter = D2Encounter.Install(root, camera.transform, sim, health);
            var actor = encounter.Officer;
            var pane = encounter.Window;

            void Frame(string name, float fov = 60)
            {
                float saved = camera.fieldOfView;
                try
                {
                    camera.fieldOfView = fov;
                    D1ReviewFrames.Capture(camera, name, session, pane.Broken, actor.Hp);
                }
                finally { camera.fieldOfView = saved; }
            }

            int fired = 0, replies = 0, damaged = 0, alerts = 0, actorHits = 0, breaks = 0, bus = 0, surfaces = 0;
            BulletHitInfo last = null, reaction = null;
            using var shotBus = GameEvents.Subscribe<ShotFired>(_ => bus++);
            using var glass = GameEvents.Subscribe<GlassShattered>(_ => breaks++);
            using var alert = GameEvents.Subscribe<SwatSound>(s => { if (s.Cue == SwatCue.Alert) ++alerts; });
            using var hit = GameEvents.Subscribe<ActorHit>(e => { ++actorHits; reaction = e.Info; });
            int idleListeners = GameEvents.Bus.SubscriberCount<ShotFired>();
            sim.Discharged += (p, source) => {
                if (source == "rifle") ++fired;
                else if (source == "police") ++replies;
                else Assert.Fail(source);
            };
            sim.SurfaceImpact += (_, __) => ++surfaces;
            health.Damaged += _ => ++damaged;
            session.HitLanded += info => last = info;

            var previous = InputSystem.settings;
            var settings = Object.Instantiate(previous);
            settings.hideFlags = HideFlags.HideAndDontSave;
            settings.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            float capture = Time.captureDeltaTime;
            bool background = Application.runInBackground;
            Mouse mouse = null;
            try
            {
                Application.runInBackground = true;
                Time.captureDeltaTime = Time.fixedDeltaTime;
                InputSystem.settings = settings;
                mouse = InputSystem.AddDevice<Mouse>();
                void Input(bool press)
                {
                    var state = new MouseState();
                    InputSystem.QueueStateEvent(mouse, press ? state.WithButton(MouseButton.Left) : state);
                    InputSystem.Update();
                    mouse.MakeCurrent();
                    session.TickAfterView(true);
                }
                IEnumerator Wait(int frames)
                {
                    for (int i = 0; i < frames; ++i) { Input(false); yield return null; }
                }
                IEnumerator Shoot(Vector3 point)
                {
                    camera.transform.LookAt(point);
                    Physics.SyncTransforms();
                    int prior = session.HitLandedCount, shots = session.Shots, signals = fired;
                    last = null;
                    Input(true);
                    Assert.AreEqual(shots + 1, session.Shots);
                    Assert.AreEqual(signals + 1, fired);
                    Assert.AreEqual(fired, audio.Shots);
                    Assert.Zero(bus, "Discharged must not be forwarded to the same listener via ShotFired");
                    yield return null;
                    for (int i = 0; i < 40 && session.ActiveBullets != 0; i++) yield return Wait(1);
                    Assert.Zero(session.ActiveBullets, "expected a real collider");
                    Assert.AreEqual(prior + 1, session.HitLandedCount);
                    Assert.AreEqual("rifle", last.Source);
                    Assert.AreEqual(D1Loop.TargetDamage, last.Damage);
                    Assert.IsInstanceOf<UnityBulletCollider>(last.Collider);
                }

                yield return null;
                bool captured = false;
                for (int pass = 1; pass <= 2; ++pass)
                {
                    player.transform.localPosition = 6 * Vector3.forward;
                    health.Position = UnityAxes.ToCore(player.transform.position);
                    Physics.SyncTransforms();
                    encounter.AfterExit();
                    encounter.AfterExit();
                    Assert.AreEqual(idleListeners + 1, GameEvents.Bus.SubscriberCount<ShotFired>());
                    yield return Wait(35);
                    Assert.IsFalse(actor.Alert, "wall blocks sight before the first discharge");
                    yield return Shoot(plate.transform.position);
                    if (pass == 1) Frame("plate");
                    Assert.AreSame(plate, last.Collider.Target);
                    Assert.AreEqual(1, plate.Hits);
                    Assert.AreEqual(75, plate.Health);
                    Assert.IsTrue(actor.Alert, "heard the PM through the wall");
                    Assert.AreEqual(pass, alerts);
                    yield return Wait(15);
                    camera.transform.LookAt(pane.Center);
                    if (pass == 1) Frame("pane");
                    yield return Shoot(pane.Center);
                    Assert.AreSame(pane.Glass, last.Collider.Target);
                    Assert.IsTrue(pane.Broken && !pane.Glass.paneCollider.enabled);
                    Assert.AreEqual(pass, breaks);
                    Assert.Zero(behind.Hits);
                    if (pass == 1) Frame("break");
                    yield return Wait(6);
                    if (pass == 1) Frame("shards");
                    yield return Wait(9);
                    yield return Shoot(pane.Center);
                    Assert.AreSame(behind, last.Collider.Target);
                    Assert.AreEqual(1, behind.Hits);
                    Assert.AreEqual(pass, breaks);
                    yield return Wait(15);
                    yield return Shoot(wall.transform.position);
                    Assert.IsNull(last.Collider.Target);
                    Assert.AreSame(wall, ((UnityBulletCollider)last.Collider).Collider.gameObject);
                    Assert.AreEqual(pass, surfaces);
                    yield return Wait(210);
                    Assert.Zero(actor.Replies + actor.Body.HitCount);
                    Assert.AreEqual(100, health.Hp);
                    Assert.AreEqual(300, actor.Hp);
                    Debug.Log($"KV-D1D2 pass={pass} plate={plate.Hits} hp={plate.Health} glass={breaks} through={behind.Hits} blocked={actor.Replies}");

                    wall.SetActive(false);
                    Physics.SyncTransforms();
                    camera.transform.LookAt(actor.Rig.Bone("Bip01 Spine2").position);
                    if (pass == 1) Frame("cover", 38);
                    for (int i = 0; i < 300 && health.Hp == 100; ++i)
                    {
                        yield return Wait(1);
                        if (pass == 1 && actor.Replies > 0 && health.Hp == 100 && session.ActiveBullets > 0 && !captured)
                        {
                            captured = true;
                            camera.transform.LookAt(actor.Rig.Bone("Bip01 Spine2").position);
                            Frame("reply", 36);
                            Frame("reply-wide");
                        }
                    }
                    wall.SetActive(true);
                    Physics.SyncTransforms();
                    Assert.AreSame(receiver, last.Collider.Target);
                    Assert.AreEqual("police", last.Source);
                    Assert.AreEqual(88, health.Hp);
                    yield return Wait(180);
                    Assert.AreEqual(1, actor.Replies);
                    Assert.AreEqual(pass, replies);
                    Assert.AreEqual(pass, damaged);
                    Assert.AreEqual(88, health.Hp);
                    Assert.Zero(session.ActiveBullets);

                    // Approach from behind the officer, on the officer's side of the wall.
                    player.transform.localPosition = -2.5f * Vector3.forward;
                    health.Position = UnityAxes.ToCore(player.transform.position);
                    yield return Shoot(actor.Rig.Bone("Bip01 Spine1").position);
                    Assert.IsInstanceOf<SwatSegment>(last.Collider.Target);
                    Assert.AreSame(reaction, last);
                    Assert.AreEqual(pass, actorHits);
                    Assert.AreEqual(1, actor.Body.HitCount);
                    Assert.IsTrue(actor.Body.Staggered);
                    if (pass == 1) Frame("reaction");
                    double scale = last.Zone switch { "torso" => .75, "arm" => .45, "leg" => .6, "head" => 4, _ => 1 };
                    Assert.AreEqual(300 - D1Loop.TargetDamage * scale, actor.Hp, .001);
                    yield return Wait(8);
                    Assert.AreEqual(pass * 5, fired);
                    Assert.AreEqual(6, session.HitLandedCount);
                    Assert.AreEqual(pass, surfaces, "only the wall needs a surface fallback");
                    Debug.Log($"KV-D1D2 pass={pass} open={actor.Replies} player={health.Hp} blockedAgain=0 zone={last.Zone} officer={actor.Hp} body={actor.Body.HitCount} landed={session.HitLandedCount} pm={session.Shots} bus={bus}");
                    session.ResetSession();
                    plate.ClearMarks();
                    behind.ClearMarks();
                    health.Revive();
                    encounter.ResetEncounter();
                    yield return null;
                    Assert.AreEqual(100, health.Hp);
                    Assert.AreEqual(300, actor.Hp);
                    Assert.IsFalse(actor.gameObject.activeSelf || actor.Alert || pane.Broken);
                    Assert.IsTrue(pane.Glass.paneCollider.enabled);
                    Assert.Zero(actor.Body.HitCount + actor.Body.MarkCount + pane.ActiveShards);
                    Assert.Zero(session.ActiveBullets + session.HitLandedCount + session.Shots + plate.Hits + behind.Hits);
                    Assert.AreEqual(8, session.Magazine);
                    Assert.AreEqual(idleListeners, GameEvents.Bus.SubscriberCount<ShotFired>());
                }
                Debug.Log($"KV-D1D2 PASS cycles=2 pm={fired} replies={replies} damageEvents={damaged} actorHits={actorHits} alerts={alerts} glass={breaks} extraShotFired={bus}");
            }
            finally
            {
                if (mouse != null && mouse.added) InputSystem.RemoveDevice(mouse);
                InputSystem.settings = previous;
                Object.Destroy(settings);
                Time.captureDeltaTime = capture;
                Application.runInBackground = background;
                Object.Destroy(root.gameObject);
            }
        }
    }
}
