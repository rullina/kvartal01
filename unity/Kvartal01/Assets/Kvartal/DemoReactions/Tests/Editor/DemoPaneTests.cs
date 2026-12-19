using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.School.Destruction.UnityAdapters;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kvartal.DemoReactions.Tests
{
    public sealed class DemoPaneTests
    {
        [Test]
        public void PaneContactFloorBudgetAndReset()
        {
            // Simulate advances the entire default physics scene. Use a disposable batch editor.
            if (!Application.isBatchMode) Assert.Ignore("Run in a batch EditMode editor.");
            var previous = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            var priorMode = Physics.simulationMode;
            var priorSfx = Services.Sfx;
            var sfx = new RecordingSfx();
            int events = 0, stages = 0, callbacks = 0, resting = 0;
            Vector3 announced = default;
            using var subscription = GameEvents.Subscribe<GlassShattered>(e =>
            {
                events++;
                announced = UnityAxes.ToUnity(e.Position);
            });
            try
            {
                SceneManager.SetActiveScene(scene);
                Services.Install(sfx);
                Physics.simulationMode = SimulationMode.Script;
                var prefab = Resources.Load<GameObject>("D2Window");
                Assert.IsNotNull(prefab);
                var rotation = Quaternion.Euler(0, -90, 0);
                var basePoint = new Vector3(107.55f, .9f, 104);
                var floor = new GameObject("Ground") { layer = DestructionAxes.WorldLayer };
                floor.transform.position = basePoint - Vector3.up;
                floor.AddComponent<BoxCollider>().size = new Vector3(24, .2f, 24);
                var pane = Object.Instantiate(prefab, basePoint, rotation).GetComponent<DemoPane>();
                pane.Initialize();
                pane.Initialize();
                Assert.AreEqual(1, pane.GetComponentsInChildren<UnityGlassPaneBehaviour>().Length);
                Assert.That(Vector3.Distance(basePoint + .9f * Vector3.up, pane.Center), Is.LessThan(.001f));
                var glass = pane.Glass;
                var material = glass.paneVisual.GetComponent<Renderer>().sharedMaterial;
                Assert.AreEqual("Universal Render Pipeline/Lit", material.shader.name);
                Assert.AreEqual(1, material.GetFloat("_Surface"));
                Assert.AreEqual(0, material.GetFloat("_ZWrite"));
                Assert.That(material.GetColor("_BaseColor").a, Is.InRange(.1f, .5f));
                Assert.Greater(material.GetFloat("_Smoothness"), .9f);
                glass.StageChanged += stage => { if (stage == "shattered") stages++; };
                pane.Shattered += _ => callbacks++;
                var world = new UnityBulletWorld { mask = 1 << DestructionAxes.WorldLayer };
                bool Through(Vector3 at, out RayHit hit) =>
                    world.Raycast(UnityAxes.ToCore(at + pane.transform.forward), UnityAxes.ToCore(at - pane.transform.forward), false, out hit);

                for (int pass = 1; pass <= 3; pass++)
                {
                    Physics.SyncTransforms();
                    Assert.IsFalse(pane.Broken);
                    Assert.IsTrue(glass.paneCollider.enabled && glass.paneVisual.activeSelf);
                    Assert.IsTrue(Through(pane.Center + pane.transform.right * .78f, out var frame));
                    Assert.AreEqual(SurfaceKinds.Metal, frame.Collider.SurfaceMeta);
                    Assert.IsNull(frame.Collider.Target);
                    var point = pane.Center + pane.transform.right * .4f + Vector3.up * .2f;
                    Assert.IsTrue(Through(point, out var hit));
                    Assert.AreSame(glass, hit.Collider.Target);
                    Assert.AreEqual(SurfaceKinds.Glass, hit.Collider.SurfaceMeta);
                    var info = new BulletHitInfo
                    {
                        Position = hit.Position, Normal = hit.Normal, Collider = hit.Collider,
                        Velocity = UnityAxes.ToCore(-pane.transform.forward * 20), Source = "D1", Damage = 0
                    };
                    Assert.IsTrue(hit.Collider.Target.BulletHit(info));
                    Assert.IsTrue(pane.Broken);
                    Assert.IsFalse(glass.paneCollider.enabled || glass.paneVisual.activeSelf);
                    Assert.IsFalse(Through(point, out _), "A second ray must cross the opening");
                    Assert.IsTrue(glass.BulletHit(info), "An already queued callback is harmless");
                    Assert.AreEqual(pass, events);
                    Assert.AreEqual(pass, callbacks);
                    Assert.AreEqual(pass, stages);
                    Assert.AreEqual(pass, sfx.Calls);
                    Assert.AreEqual("glass_break", sfx.Name);
                    Assert.That(Vector3.Distance(pane.Center, announced), Is.LessThan(.001f));
                    Assert.That(Vector3.Distance(pane.Center, UnityAxes.ToUnity(sfx.At)), Is.LessThan(.001f));
                    Assert.AreEqual(24, pane.ActiveShards);
                    var bodies = pane.GetComponentsInChildren<Rigidbody>();
                    Assert.AreEqual(24, bodies.Length);
                    if (pass == 1)
                    {
                        Physics.SyncTransforms();
                        for (int step = 0; step < 100; ++step) Physics.Simulate(.016f);
                        foreach (var body in bodies)
                        {
                            Assert.AreEqual(DestructionAxes.DebrisLayer, body.gameObject.layer);
                            Assert.Greater(body.position.y, -.02f, "Shard fell through the floor");
                            if (body.position.y < .12f && Mathf.Abs(body.linearVelocity.y) < .3f) resting++;
                        }
                        Assert.Greater(resting, 0);
                        pane.Step(1.6f);
                        Assert.AreEqual(24, pane.ActiveShards);
                        pane.Step(1.5f);
                        Assert.AreEqual(0, pane.ActiveShards);
                        Assert.IsTrue(pane.Broken);
                    }
                    pane.ResetPane();
                    Assert.IsFalse(pane.Broken);
                    Assert.IsTrue(glass.paneCollider.enabled && glass.paneVisual.activeSelf);
                    Assert.AreEqual(0, pane.ActiveShards);
                    Assert.IsEmpty(pane.GetComponentsInChildren<Rigidbody>(true));
                }
                var other = Object.Instantiate(prefab, basePoint + Vector3.forward * 4, rotation).GetComponent<DemoPane>();
                other.Initialize();
                pane.Glass.BulletHit(new BulletHitInfo { Source = "D1" });
                other.Glass.BulletHit(new BulletHitInfo { Source = "D1" });
                Assert.AreEqual(32, pane.ActiveShards + other.ActiveShards);
                pane.ResetPane();
                other.ResetPane();
                Debug.Log($"KV-D2 PANE PASS cycles=3 resting={resting}/24 twoPanes=32 reset=0");
            }
            finally
            {
                Physics.simulationMode = priorMode;
                Services.Install(priorSfx);
                SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        sealed class RecordingSfx : ISfxService
        {
            public int Calls;
            public Vec3 At;
            public string Name;
            public ISoundHandle PlayAt(string clip, Vec3 position, float volumeDb = 0)
            {
                Calls++;
                Name = clip;
                At = position;
                return null;
            }
            public int VoiceCount => 0;
            public bool HasClip(string clip) => true;
            public ISoundHandle Play(string clip, float volumeDb, bool loop) => null;
            public ISoundHandle PlayUi(string clip, float volumeDb) => null;
            public ISoundHandle Voice(string clip) => null;
            public ISoundHandle Attach(string clip, IPositionSource source, float volumeDb, Vec3 offset) => null;
            public void HitConfirm(string kind) { }
            public void Hurt(float amount) { }
            public void Shot(Vec3 position, string kind, float volumeDb) { }
            public void Explosion(Vec3 position, float power) { }
            public void Concussion(float strength) { }
            public void Impact(Vec3 position, string surface, float volumeDb) { }
            public void Whiz(Vec3 position) { }
            public void EchoTail(Vec3 source, float volumeDb, float pitch, string tailName) { }
            public ISoundHandle ScreamAt(Vec3 position, float volumeDb) => null;
            public void CrowdPanic(Vec3 center, float radius, float intensity) { }
            public object Vehicle(IPositionSource body, string kind) => null;
            public object Heli(IPositionSource body, string kind) => null;
            public void SetRain(float k) { }
            public void SetWind(float k) { }
            public void ResetScene() { }
            public void Calm() { }
        }
    }
}
