using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor.SceneManagement;

namespace Kvartal.DemoReactions.Tests
{
    public sealed class BodyContactTests
    {
        [Test]
        public void ThreeTorsoPointsFollowSkinAndReceiverAfterReactivation()
        {
            var previous = SceneManager.GetActiveScene();
            // An Untitled scene prevents additive creation, including in batchmode.
            bool replaceUntitled = false;
            for (int i = 0; i < SceneManager.sceneCount; i++)
                replaceUntitled |= string.IsNullOrEmpty(SceneManager.GetSceneAt(i).path);
            if (replaceUntitled && !Application.isBatchMode && (SceneManager.sceneCount > 1 || previous.isDirty))
                Assert.Ignore("Save the Untitled scene before running the body contact test.");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,
                replaceUntitled ? NewSceneMode.Single : NewSceneMode.Additive);
            GameObject floor = null;
            GameObject obj = null;
            try
            {
                SceneManager.SetActiveScene(scene);
                var origin = new Vector3(32, 4, -23);
                floor = new GameObject("D2 test receiver") { layer = 8 };
                obj = Object.Instantiate(Resources.Load<GameObject>("D2Officer"), origin, Quaternion.identity);
                floor.transform.position = origin - Vector3.up * .05f;
                floor.AddComponent<BoxCollider>().size = new Vector3(6, .1f, 6);
                var actor = obj.GetComponent<SwatActor>();
                actor.Initialize();
                using var body = actor.Body;
                var rig = actor.Rig;
                var world = new UnityBulletWorld { mask = 1 << 9 };
                float projection = 0, drift = 0;
                void Rest()
                {
                    rig.BindPose();
                    body.Tick(0);
                    Physics.SyncTransforms();
                }
                void Contact(float x, float y, int side, string zone, string surface)
                {
                    var p = origin + new Vector3(x, y, 0);
                    Vector3 direction = Vector3.forward * side;
                    Assert.IsTrue(world.Raycast(UnityAxes.ToCore(p - direction), UnityAxes.ToCore(p + direction),
                        false, out var hit));
                    var info = new BulletHitInfo
                    {
                        Position = hit.Position, Normal = hit.Normal, Collider = hit.Collider,
                        Velocity = UnityAxes.ToCore(direction * 30), Source = "D1"
                    };
                    Assert.IsTrue(hit.Collider.Target.BulletHit(info));
                    Assert.AreEqual(zone, info.Zone);
                    Assert.AreEqual(surface, body.LastSurface);
                    projection = Mathf.Max(projection, body.LastProjectionError);
                    Assert.Less(body.LastProjectionError, .09f);
                    Assert.Less(Vector3.Distance(body.LastMark, UnityAxes.ToUnity(info.Position)), .09f);
                }

                Assert.AreEqual(14, obj.GetComponentsInChildren<SwatSegment>().Length);
                Assert.AreEqual(13, obj.GetComponentsInChildren<ConfigurableJoint>().Length);
                Rest();
                Contact(-.081f, 1.29f, 1, "torso", "gear");
                Contact(.076f, 1.29f, 1, "torso", "gear");
                // Expire the burst without entering a fall, then mark the space in between.
                body.Tick(2.1f);
                Rest();
                Contact(.012f, 1.29f, 1, "torso", "gear");
                Assert.AreEqual(3, body.HitCount);
                Assert.AreEqual(3, body.MarkCount);
                Assert.AreEqual(3, body.GroundCount);
                var first = body.MarkPoint(0);
                var ground = body.GroundPoint(0);
                Assert.That(body.MarkPoint(2).x, Is.InRange(first.x + .05f, body.MarkPoint(1).x - .04f));
                for (int step = 1; step <= 40; ++step)
                {
                    rig.Pose(.02f, 0, 0, step / 40f, 0, 0);
                    body.Tick(.02f);
                    if (step % 5 == 0)
                        for (int i = 0; i < 3; ++i) drift = Mathf.Max(drift, body.MarkDrift(i));
                }
                float shift = Vector3.Distance(first, body.MarkPoint(0));
                Assert.Greater(shift, .08f);
                Assert.Less(drift, .002f);
                Assert.Less(Vector3.Distance(ground, body.GroundPoint(0)), .001f);
                floor.transform.position += Vector3.right * .1f;
                Assert.Less(Vector3.Distance(ground + Vector3.right * .1f, body.GroundPoint(0)), .001f);

                obj.SetActive(false);
                obj.SetActive(true);
                actor.ResetActor();
                Assert.AreEqual(0, body.MarkCount + body.GroundCount + body.DynamicCount);
                Rest();
                Contact(.011f, 1.76f, 1, "head", "gear");
                Contact(.007f, 1.65f, -1, "head", "skin");
                Assert.AreEqual(2, body.MarkCount);
                body.Collapse();
                Assert.AreEqual(14, body.DynamicCount);
                foreach (var rb in obj.GetComponentsInChildren<Rigidbody>())
                {
                    Assert.AreNotEqual(0, rb.includeLayers.value & (1 << 8));
                    Assert.AreNotEqual(0, rb.excludeLayers.value & (1 << 9));
                }
                actor.ResetActor();
                Assert.AreEqual(0, body.MarkCount + body.GroundCount + body.DynamicCount);
                Rest();
                Contact(.007f, 1.29f, -1, "torso", "gear");
                Contact(.10f, .70f, -1, "leg", "fabric");
                actor.ResetActor();
                Debug.Log($"KV-D2 SKIN PASS back=3 front=1 helmet=1 skin=1 fabric=1 maxProjection={projection*1000:F3}mm " +
                    $"maxDrift={drift*1000:F4}mm movement={shift:F3}m reactivated=1 reset=0");
            }
            finally
            {
                if (obj != null) Object.DestroyImmediate(obj);
                if (floor != null) Object.DestroyImmediate(floor);
                if (replaceUntitled)
                    EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                else
                {
                    SceneManager.SetActiveScene(previous);
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }
    }
}
