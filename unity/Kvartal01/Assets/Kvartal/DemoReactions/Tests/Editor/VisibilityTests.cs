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
