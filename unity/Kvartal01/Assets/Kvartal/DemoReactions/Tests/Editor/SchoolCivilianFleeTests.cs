using System.Collections;
using Kvartal.Actors.Civilian;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.DemoRange;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;

namespace Kvartal.DemoReactions.Tests
{
    public sealed class SchoolCivilianFleeTests
    {
        const int World = 8;
        const int FramesPerSecond = 30;

        // Enter Play Mode before creating any test state. Domain reload discards captured locals.
        [UnitySetUp]
        public IEnumerator EnterRuntime()
        {
            yield return new EnterPlayMode();
        }

        [UnityTearDown]
        public IEnumerator LeaveRuntime()
        {
            if (Application.isPlaying) yield return new ExitPlayMode();
        }

        static Transform Marker(Transform parent, string name, Vector3 point, float yaw = 0)
        {
            var marker = new GameObject(name).transform;
            marker.SetParent(parent, false);
            marker.SetLocalPositionAndRotation(point, Quaternion.Euler(0, yaw, 0));
            return marker;
        }

        static GameObject Solid(Transform room, string name, Vector3 center, Vector3 size)
        {
            var part = Marker(room, name, center);
            part.gameObject.layer = World;
            part.gameObject.AddComponent<BoxCollider>().size = size;
            return part.gameObject;
        }

        static void BuildRoom(Transform room)
        {
            // The school room's plan from DemoYardBuilder.
            Solid(room, "Floor", new Vector3(.65f, -.1f, 0), new Vector3(8.3f, .2f, 6));
            Solid(room, "Back wall", new Vector3(-3.4f, 1.5f, 0), new Vector3(.2f, 3, 5.8f));
            foreach (float side in new[] { -1f, 1f })
            {
                Solid(room, "Side wall", new Vector3(0, 1.5f, side * 2.8f), new Vector3(6.6f, 3, .2f));
                Solid(room, "Entrance pier", new Vector3(3.4f, 1.5f, side * 1.9f), new Vector3(.2f, 3, 2));
                Solid(room, "Jamb", new Vector3(.48f, 1.19f, side * .65f * 1.55f), new Vector3(.26f, 2.38f, .06f * 1.55f));
                Solid(room, "Partition", new Vector3(.48f, 1.5f, side * 1.86f), new Vector3(.16f, 3, 1.7f));
            }
            Solid(room, "Furniture", new Vector3(-.8f, .415f, -1.72f), new Vector3(1.43f, .83f, 1.22f));
            var crate = Solid(room, "Movable crate", new Vector3(1.45f, .30f, -1.1f), new Vector3(.54f, .52f, .42f));
            crate.AddComponent<Rigidbody>().mass = 4;
            var markers = Marker(room, "Test characters", Vector3.zero);
            Marker(markers, "By the desk", new Vector3(-2.1f, 0, -1.5f), 55);
            Marker(markers, "In passage", new Vector3(-2.75f, 0, 2.18f), 90);
            Marker(markers, "In the corridor", new Vector3(1.28f, 0, 1.75f), 200);
            Marker(room, "End of passage", new Vector3(-.28f, 0, 2.18f));
        }

        static bool Visible(Vector3 muzzle, Vector3 feet) =>
            !Physics.Linecast(muzzle, feet + Vector3.up * 1.6f, 1 << World, QueryTriggerInteraction.Ignore) ||
            !Physics.Linecast(muzzle, feet + Vector3.up * 1.1f, 1 << World, QueryTriggerInteraction.Ignore);

        static float Gap(Vector3 a, Vector3 b) => Vector3.ProjectOnPlane(a - b, Vector3.up).magnitude;

        static void CheckRoute(Transform[] adults)
        {
            for (int i = 0; i < adults.Length; ++i)
            {
                Transform adult = adults[i];
                Vector3 feet = adult.position;
                Assert.IsFalse(Physics.CheckCapsule(feet + Vector3.up * .32f, feet + Vector3.up * 1.5f,
                    .18f, 1 << World, QueryTriggerInteraction.Ignore), adult.name + " clipped a wall or desk.");
                for (int j = 0; j < i; ++j)
                    Assert.That(Gap(feet, adults[j].position), Is.GreaterThan(.4f), "Adults overlapped in transit.");
            }
        }

        static void AssertStopped(Transform adult)
        {
            if (!adult.TryGetComponent(out NavMeshAgent agent) || !agent.isActiveAndEnabled) return;
            Assert.IsTrue(agent.isOnNavMesh, adult.name);
            Assert.IsFalse(agent.pathPending || agent.hasPath, adult.name + " still has a route.");
            Assert.That(agent.velocity.magnitude, Is.LessThan(.05f), adult.name);
        }

        [UnityTest]
        public IEnumerator DisplacedWalkerWaitsForClearFloorThenResumesPatrol()
        {
            var room = new GameObject("Civilian recovery test").transform;
            var visitor = new GameObject("Visitor").transform;
            int previousRate = Time.captureFramerate;
            try
            {
                Time.captureFramerate = FramesPerSecond;
                room.position = new Vector3(-200, 5, 150);
                Solid(room, "Floor", Vector3.down * .1f, new Vector3(8, .2f, 6));
                var markers = Marker(room, "Test characters", Vector3.zero);
                Marker(markers, "In passage", new Vector3(-2, 0, 0));
                Marker(room, "End of passage", new Vector3(1, 0, 0));
                visitor.position = room.position + new Vector3(0, 0, 2);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/Kvartal/Actors/Civilian/CivilianHumanoid.prefab");
                var participants = SchoolParticipants.Install(room, visitor, prefab.GetComponent<CivilianVisual>());
                var adult = room.Find("In passage");
                var agent = adult.GetComponent<NavMeshAgent>();
                yield return null;

                // Add supported floor beyond the baked edge. Reproduce the disabled agent
                // and displaced root handed back by the body at the end of a rise.
                Solid(room, "Apron", new Vector3(5, -.1f, 0), new Vector3(2, .2f, 6));
                agent.enabled = false;
                Vector3 landing = room.position + Vector3.right * 4.55f;
                adult.position = landing;
                Assert.IsTrue(NavMesh.SamplePosition(landing, out var surface, 1.25f, NavMesh.AllAreas));
                Assert.That(Gap(landing, surface.position), Is.GreaterThan(.3f));
                var barrier = Solid(room, "Barrier", new Vector3(4.1f, 1, 0), new Vector3(.06f, 2, 2));
                Physics.SyncTransforms();
                for (int i = 0; i < FramesPerSecond; ++i) yield return null;
                Assert.IsFalse(agent.enabled, "Never attach across a wall.");
                Assert.That(Gap(landing, adult.position), Is.LessThan(.01f));

                barrier.SetActive(false);
                Physics.SyncTransforms();
                for (int i = 0; i < 3 * FramesPerSecond && !agent.enabled; ++i)
                {
                    Vector3 before = adult.position;
                    yield return null;
                    Assert.That(Gap(before, adult.position), Is.LessThan(.09f), "Walk back without teleporting.");
                }
                Assert.IsTrue(agent.enabled && agent.isOnNavMesh, "The adult should rejoin the school surface.");
                for (int i = 0; i < 3 * FramesPerSecond; ++i) yield return null;
                Assert.That(adult.localPosition.x, Is.LessThan(2f), "Patrol should resume after reattachment.");
                visitor.position = room.position + Vector3.right * 10;
                participants.ResetParticipants();
                yield return null;
                Assert.That(adult.localPosition.x, Is.EqualTo(-2).Within(.1f));
                AssertStopped(adult);
            }
            finally
            {
                Time.captureFramerate = previousRate;
                Object.Destroy(room.gameObject);
                Object.Destroy(visitor.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator AdultsRunFromAShotAndEndOutOfSight()
        {
            const string path = "Assets/Kvartal/Actors/Civilian/CivilianHumanoid.prefab";
            var room = new GameObject("Civilian flee test").transform;
            var visitor = new GameObject("Shooter outside").transform;
            int previousRate = Time.captureFramerate;
            try
            {
                Time.captureFramerate = FramesPerSecond;
                room.position = new Vector3(-200, 5, 150);
                BuildRoom(room);
                visitor.position = room.position + new Vector3(4.4f, 0, 0);
                Physics.SyncTransforms();

                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.IsNotNull(prefab, path);
                var participants = SchoolParticipants.Install(room, visitor, prefab.GetComponent<CivilianVisual>());
                var simulation = new BulletSimulator();
                participants.Listen(simulation);
                Transform corridor = room.Find("In the corridor");
                var adults = new[] { room.Find("By the desk"), room.Find("In passage"), corridor };
                var starts = new Vector3[adults.Length];
                for (int i = 0; i < adults.Length; ++i)
                {
                    Assert.IsNotNull(adults[i], $"Missing adult {i}.");
                    Assert.IsNotNull(adults[i].GetComponent<SwatActor>());
                    starts[i] = adults[i].position;
                }

                Vector3 muzzle = visitor.position + Vector3.up * 1.4f;
                Assert.IsTrue(Visible(muzzle, corridor.position), "The corridor must start exposed.");
                simulation.Fire(UnityAxes.ToCore(muzzle), UnityAxes.ToCore(Vector3.left), 0, 0, 0, "rifle");
                bool crossedPassage = false;
                for (int frame = 0; frame < 9 * FramesPerSecond; ++frame)
                {
                    yield return null;
                    CheckRoute(adults);
                    Vector3 p = room.InverseTransformPoint(corridor.position);
                    crossedPassage |= Mathf.Abs(p.x - .48f) < .12f && Mathf.Abs(p.z) < .62f * 1.55f;
                }

                Assert.IsTrue(crossedPassage, "The corridor adult must detour through the partition opening.");
                Assert.That(Gap(muzzle, corridor.position), Is.GreaterThan(Gap(muzzle, starts[2]) + .6f));
                var stops = new Vector3[adults.Length];
                for (int i = 0; i < adults.Length; ++i)
                {
                    Transform adult = adults[i];
                    stops[i] = adult.position;
                    Vector3 local = room.InverseTransformPoint(stops[i]);
                    Assert.IsFalse(Visible(muzzle, stops[i]), $"{adult.name} is still visible at {local}.");
                    Assert.That(Mathf.Abs(local.z), Is.LessThan(2.7f), adult.name);
                    Assert.That(Mathf.Abs(local.x), Is.LessThan(3.3f), adult.name);
                    for (int j = 0; j < i; ++j)
                        Assert.That(Gap(stops[i], stops[j]), Is.GreaterThan(.52f), "Adults share a refuge.");
                    AssertStopped(adult);
                }

                for (int frame = 0; frame < FramesPerSecond; ++frame) yield return null;
                for (int i = 0; i < adults.Length; ++i)
                    Assert.That(Gap(stops[i], adults[i].position), Is.LessThan(.03f), "Drift after arrival.");

                participants.ResetParticipants();
                for (int frame = 0; frame < FramesPerSecond; ++frame) yield return null;
                for (int i = 0; i < adults.Length; ++i)
                {
                    Assert.That(Gap(starts[i], adults[i].position), Is.LessThan(.1f), adults[i].name);
                    AssertStopped(adults[i]);
                }
                simulation.Fire(UnityAxes.ToCore(muzzle), UnityAxes.ToCore(Vector3.left), 0, 0, 0, "police");
                for (int frame = 0; frame < 3 * FramesPerSecond; ++frame) yield return null;
                Assert.That(Gap(starts[2], corridor.position), Is.GreaterThan(.6f),
                    "Reset must preserve listening and allow a second escape.");
            }
            finally
            {
                Time.captureFramerate = previousRate;
                Object.Destroy(room.gameObject);
                Object.Destroy(visitor.gameObject);
            }
        }
    }
}
