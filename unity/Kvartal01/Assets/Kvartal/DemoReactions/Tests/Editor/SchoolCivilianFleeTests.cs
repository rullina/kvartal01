using System.Collections;
using System.Linq;
using Kvartal.Actors.Civilian;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.DemoRange;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Kvartal.DemoReactions.Tests
{
    public sealed class SchoolCivilianFleeTests
    {
        const int World = 8;

        [UnityTest]
        public IEnumerator AdultsRunFromAShotAndEndOutOfSight()
        {
            const string path = "Assets/Kvartal/Actors/Civilian/CivilianHumanoid.prefab";
            yield return new EnterPlayMode();
            var room = new GameObject("Civilian flee test").transform;
            var visitor = new GameObject("Shooter outside").transform;
            try
            {
                room.position = new Vector3(-200, 5, 150);
                Transform Marker(Transform parent, string name, Vector3 point, float yaw = 0)
                {
                    var marker = new GameObject(name).transform;
                    marker.SetParent(parent, false);
                    marker.SetLocalPositionAndRotation(point, Quaternion.Euler(0, yaw, 0));
                    return marker;
                }
                void Solid(string name, Vector3 center, Vector3 size)
                {
                    var part = Marker(room, name, center);
                    part.gameObject.layer = World;
                    part.gameObject.AddComponent<BoxCollider>().size = size;
                }
                // The school room's plan from DemoYardBuilder.
                Solid("Floor", new Vector3(.65f, -.1f, 0), new Vector3(8.3f, .2f, 6));
                Solid("Back wall", new Vector3(-3.4f, 1.5f, 0), new Vector3(.2f, 3, 5.8f));
                foreach (float side in new[] { -1f, 1f })
                {
                    Solid("Side wall", new Vector3(0, 1.5f, side * 2.8f), new Vector3(6.6f, 3, .2f));
                    Solid("Entrance pier", new Vector3(3.4f, 1.5f, side * 1.9f), new Vector3(.2f, 3, 2));
                    Solid("Partition", new Vector3(.48f, 1.5f, side * 1.86f), new Vector3(.16f, 3, 1.7f));
                }
                Solid("Furniture", new Vector3(-.8f, .415f, -1.72f), new Vector3(1.43f, .83f, 1.22f));
                var markers = Marker(room, "Test characters", Vector3.zero);
                Marker(markers, "By the desk", new Vector3(-2.1f, 0, -1.5f), 55);
                Marker(markers, "In passage", new Vector3(-2.75f, 0, 2.18f), 90);
                Marker(markers, "In the corridor", new Vector3(1.28f, 0, 1.75f), 200);
                Marker(room, "End of passage", new Vector3(-.28f, 0, 2.18f));
                visitor.position = room.position + new Vector3(4.4f, 0, 0);
                Physics.SyncTransforms();

                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<CivilianVisual>();
                var adapter = typeof(CourtyardRange).Assembly.GetType("Kvartal.DemoRange.SchoolParticipants", true);
                var participants = adapter.GetMethod("Install").Invoke(null, new object[] { room, visitor, prefab });
                var simulation = new BulletSimulator();
                adapter.GetMethod("Listen").Invoke(participants, new object[] { simulation });
                var adults = new[] { "By the desk", "In passage", "In the corridor" }
                    .Select(name => room.Find(name).GetComponent<SwatActor>()).ToArray();

                Vector3 muzzle = visitor.position + Vector3.up * 1.4f;
                bool Seen(SwatActor adult, float height) =>
                    !Physics.Linecast(muzzle, adult.transform.position + Vector3.up * height, 1 << World);
                Assert.IsTrue(adults.Any(adult => Seen(adult, 1.6f)), "Someone starts in the line of fire.");
                var corridor = adults[2].transform.position;

                simulation.Fire(UnityAxes.ToCore(muzzle), UnityAxes.ToCore(Vector3.left), 0, 0, 0, "rifle");
                float deadline = Time.time + 9;
                while (Time.time < deadline) yield return null;

                Assert.That(Vector3.Distance(corridor, adults[2].transform.position), Is.GreaterThan(.6f),
                    "The exposed adult left the corridor spot.");
                foreach (var adult in adults)
                {
                    Vector3 local = room.InverseTransformPoint(adult.transform.position);
                    Assert.IsFalse(Seen(adult, 1.6f) || Seen(adult, 1.1f), $"{adult.name} is still visible at {local}.");
                    Assert.That(Mathf.Abs(local.z), Is.LessThan(2.7f), adult.name + " stayed inside the room.");
                }
            }
            finally
            {
                Object.Destroy(room.gameObject);
                Object.Destroy(visitor.gameObject);
            }
            yield return new ExitPlayMode();
        }
    }
}
