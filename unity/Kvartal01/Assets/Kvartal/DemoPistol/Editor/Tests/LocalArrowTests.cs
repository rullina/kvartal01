using System.IO;
using System.Linq;
using Kvartal.Core.Ballistics;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Kvartal.DemoPistol.Editor.Tests
{
    public sealed class LocalArrowTests
    {
        [TestCase(1)]
        [TestCase(-1)]
        public void WideEndIsRearAndOffsetPointBecomesTip(int sign)
        {
            var point = new Vector3(.02f, -.01f, .1f * sign);
            var points = new[] { point, new Vector3(-.02f, 0, .08f * sign),
                new Vector3(-.08f, 0, -2 * sign), new Vector3(.08f, 0, -2 * sign) };
            ArrowAlignment.Fit(points, out var tip, out var axis, out float scale);
            Assert.AreEqual(point, tip);
            Assert.AreEqual(Vector3.forward * sign, axis);
            Assert.AreEqual(.77f, scale * 2.1f, 1e-6f);
        }

        [Test]
        public void AmbiguousEndsAreRejected()
        {
            Assert.Throws<InvalidDataException>(() => ArrowAlignment.Fit(
                new[] { Vector3.zero, Vector3.forward }, out _, out _, out _));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void FiredModelFollowsContactAndLeavesOnPickup(bool bolt)
        {
            var origin = new Vector3(570, 210, 800);
            var player = new GameObject("Arrow test player");
            var wall = new GameObject("Arrow test wall") { layer = 11 };
            int recovered = 0;
            var flight = new ArrowFlight(new BulletSimulator(), kind =>
            {
                Assert.AreEqual(bolt, kind);
                recovered++;
                return true;
            });
            try
            {
                player.transform.position = origin - Vector3.up;
                wall.transform.position = origin + Vector3.forward * .9f;
                wall.AddComponent<BoxCollider>().size = new Vector3(1, 1, .04f);
                Physics.SyncTransforms();
                var world = new UnityBulletWorld { playerRoot = player.transform, mask = 1 << 11 };
                Assert.IsTrue(flight.Launch(bolt, 1, origin, Vector3.forward));
                var root = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Single(t =>
                    t.name == (bolt ? "Crossbow bolt" : "Bow arrow") && t.position == origin);
                var filter = root.GetComponentsInChildren<MeshFilter>().Single();
                Assert.IsNull(root.GetComponentInChildren<Collider>());
                var prefab = Resources.Load<GameObject>(bolt ? "Kvartal/LocalBolt" : "Kvartal/LocalArrow");
                if (!bolt && prefab)
                {
                    var mesh = filter.sharedMesh;
                    Assert.AreSame(prefab.GetComponentInChildren<MeshFilter>().sharedMesh, mesh);
                    Assert.IsTrue(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(mesh, out string guid, out long id));
                    Assert.AreEqual("d48dd6cd9c4bd224899ae5b1075cfef7", guid);
                    Assert.AreEqual(8216945100838204255L, id);
                    var points = ArrowAlignment.Read(mesh);
                    ArrowAlignment.Fit(points, out var tip, out _, out _);
                    Assert.Less(Vector3.Distance(filter.transform.TransformPoint(tip), origin), .0002f);
                    Assert.AreEqual(-.77f, points.Min(p => filter.transform.TransformPoint(p).z - origin.z), .0002f);
                }
                else if (bolt && prefab)
                {
                    Assert.AreSame(prefab.GetComponentInChildren<MeshFilter>().sharedMesh, filter.sharedMesh);
                    Assert.AreEqual("Crossbow_Arrow", filter.name);
                    Assert.AreEqual(0, filter.sharedMesh.bounds.max.z, .0001f);
                    Assert.AreEqual(-.49f, filter.sharedMesh.bounds.min.z, .0001f);
                }
                else
                {
                    Assert.AreEqual("Fletched shaft", filter.sharedMesh.name);
                    Assert.AreEqual(bolt ? .49f : .77f, filter.sharedMesh.bounds.size.z, .0001f);
                }
                flight.Step(.02f, world);
                Assert.AreEqual(.915f, root.position.z - origin.z, .0002f);
                wall.transform.position += Vector3.right * .25f;
                Physics.SyncTransforms();
                flight.Step(.02f, world);
                Assert.AreEqual(.25f, root.position.x - origin.x, .0002f);
                flight.Step(.5f, world);
                Assert.AreEqual(1, recovered);
                Assert.AreEqual(0, flight.ActiveCount);
                Assert.IsTrue(!root);
                flight.Clear();
                if (prefab) Assert.IsTrue(prefab.GetComponentInChildren<MeshFilter>().sharedMesh);
            }
            finally
            {
                flight.Clear();
                Object.DestroyImmediate(wall);
                Object.DestroyImmediate(player);
            }
        }
    }
}
