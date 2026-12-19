using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kvartal.DemoReactions.Tests
{
    public sealed class VisibilityTests
    {
        [Test]
        public void MovingPlayerDoesNotDriveTheOfficersWorldPose()
        {
            const float dt = 1f / 60;
            var yard = new GameObject("D2 world-space yard").transform;
            yard.SetPositionAndRotation(new Vector3(81, 5, -64), Quaternion.Euler(0, 38, 0));
            var player = new GameObject("Moving player").transform;
            int listeners = GameEvents.Bus.SubscriberCount<ShotFired>();
            D2Encounter encounter = null;
            Transform Marker(string name, Vector3 position)
            {
                var marker = new GameObject(name).transform;
                marker.SetParent(yard, false);
                marker.localPosition = position;
                return marker;
            }

            try
            {
                var start = Marker("SwatStart", Vector3.zero);
                var cover = Marker("Cover", 2 * Vector3.forward);
                Marker("Pane", 8 * Vector3.right + Vector3.up);
                player.position = yard.TransformPoint(new Vector3(1, 1.6f, 6));
                encounter = D2Encounter.Install(yard, player);
                var actor = encounter.Officer;
                actor.AlertOnSight = false;
                encounter.AfterExit();
                Assert.AreSame(yard, actor.transform.parent);
                Assert.That(Vector3.Distance(start.position, actor.transform.position), Is.LessThan(.001f));
                actor.HearShot(UnityAxes.ToCore(player.position), "rifle");
                Assert.IsTrue(actor.GoingToCover);

                for (int i = 0; i < 180 && actor.GoingToCover; ++i)
                {
                    player.position = yard.TransformPoint(new Vector3(i % 2 == 0 ? -3 : 3, 1.6f, 6));
                    var before = actor.transform.position;
                    actor.Tick(dt);
                    Assert.That(Vector3.Distance(before, actor.transform.position), Is.LessThan(.06f));
                }

                Assert.IsFalse(actor.GoingToCover, "The officer must reach the world-space marker.");
                Assert.That(Vector3.Distance(cover.position, actor.transform.position), Is.LessThan(.02f));
                var at = actor.transform.position;
                var heading = actor.transform.rotation;
                for (int i = 0; i < 8; ++i)
                {
                    player.position = at + yard.right * (i % 2 == 0 ? 3 : -3) + Vector3.up * 1.6f;
                    actor.HearShot(UnityAxes.ToCore(player.position), "rifle");
                    actor.Tick(dt);
                    Assert.That(Vector3.Distance(at, actor.transform.position), Is.LessThan(.001f));
                    Assert.That(Quaternion.Angle(heading, actor.transform.rotation), Is.LessThan(.05f),
                        "The officer holds the cover heading until aiming.");
                }
                Assert.IsFalse(actor.Peeking);
            }
            finally
            {
                // EditMode does not run SwatActor.OnDisable for this fixture.
                if (encounter)
                {
                    encounter.ResetEncounter();
                    encounter.Officer.Body.Dispose();
                }
                Object.DestroyImmediate(yard.gameObject);
                Object.DestroyImmediate(player.gameObject);
            }
            Assert.AreEqual(listeners, GameEvents.Bus.SubscriberCount<ShotFired>());
        }

        [Test]
        public void WallBlocksRepliesAndClosesAnActiveBurst()
        {
            // Isolated fixture for the proposed 03 interface. No D1Session runs in this scene.
            var previous = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            var origin = new Vector3(-52, 3, 47);
            var start = new GameObject("At cover").transform;
            start.position = origin;
            var eye = new GameObject("Test receiver") { layer = 11 };
            eye.transform.position = origin + new Vector3(0, 1.6f, 6);
            var box = eye.AddComponent<BoxCollider>();
            box.center = Vector3.down * .8f;
            box.size = new Vector3(.65f, 1.7f, .45f);
            var health = new PlayerHealth { Position = UnityAxes.ToCore(origin + 6 * Vector3.forward) };
            var receiver = eye.AddComponent<D2HealthReceiver>();
            receiver.Health = health;
            var wall = new GameObject("Opaque wall") { layer = 8 };
            wall.transform.position = origin + new Vector3(0, 1.5f, 2);
            wall.AddComponent<BoxCollider>().size = new Vector3(4, 3, .25f);
            var actor = Object.Instantiate(Resources.Load<GameObject>("D2Officer"), origin, Quaternion.identity)
                .GetComponent<SwatActor>();
            var simulation = new BulletSimulator();
            var world = new UnityBulletWorld { mask = D2Encounter.BulletMask, playerRoot = eye.transform };
            int hits = 0, before = GameEvents.Bus.SubscriberCount<ShotFired>();
            simulation.HitLanded += h => { if (ReferenceEquals(h.Collider.Target, receiver)) hits++; };
            void Step()
            {
                const float dt = 1f / 60;
                Physics.SyncTransforms();
                actor.Tick(dt);
                Physics.SyncTransforms();
                simulation.Step(dt, world);
            }
            try
            {
                actor.Bind(start, start, eye.transform, simulation, health);
                GameEvents.Publish(new ShotFired(UnityAxes.ToCore(eye.transform.position), "rifle"));
                for (int i = 0; i < 210; ++i) Step();
                Assert.IsTrue(actor.Alert);
                Assert.Zero(actor.Replies);
                Assert.AreEqual(PlayerHealth.MaxHp, health.Hp);
                wall.SetActive(false);
                for (int i = 0; i < 240 && hits == 0; ++i) Step();
                Assert.AreEqual(1, actor.Replies);
                Assert.AreEqual(1, hits);
                Assert.AreEqual(88, health.Hp);
                wall.SetActive(true);
                for (int i = 0; i < 180; ++i) Step();
                Assert.AreEqual(1, actor.Replies);
                Assert.AreEqual(1, hits);
                Assert.Zero(simulation.Shots.Count);
                Assert.AreEqual(88, health.Hp);
                Debug.Log("KV-D2 VISIBILITY PASS blocked=0 open=1 receiver=88 blockedAgain=0");
            }
            finally
            {
                if (actor.Body != null)
                {
                    actor.enabled = false;
                    actor.ResetActor();
                    actor.Body.Dispose();
                }
                Object.DestroyImmediate(actor.gameObject);
                SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scene, true);
            }
            Assert.AreEqual(before, GameEvents.Bus.SubscriberCount<ShotFired>());
        }
    }
}
