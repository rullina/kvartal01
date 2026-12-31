using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kvartal.DemoRange.Tests
{
    public sealed class FirePathTests
    {
        Transform yard;
        FirePath path;

        [SetUp]
        public void Build()
        {
            yard = new GameObject("Fire path fixture").transform;
            yard.position = new Vector3(200, 25, 300);
            path = new FirePath(yard.gameObject.scene.GetPhysicsScene());
        }

        [TearDown]
        public void Remove() => Object.DestroyImmediate(yard.gameObject);

        BoxCollider Box(Vector3 at, Vector3 size)
        {
            var shape = new GameObject("Solid").AddComponent<BoxCollider>();
            shape.transform.SetParent(yard, false);
            shape.transform.localPosition = at;
            shape.size = size;
            return shape;
        }

        [TestCase(-1)]
        [TestCase(1)]
        public void PartitionBlocksCrateSpreadAndContact(int side)
        {
            var size = new Vector3(.54f, .52f, .42f);
            var crate = Box(new Vector3(1, .3f, side * 2.26f), size).transform;
            var target = Box(new Vector3(-.1f, .3f, side * 2.4f), size).transform;
            var wall = Box(new Vector3(.48f, 1.5f, side * 1.86f), new Vector3(.16f, 3, 1.7f));
            Physics.SyncTransforms();
            bool Clear(float rise) => path.Clear(crate.position, target.position + Vector3.up * rise, crate, target);
            Assert.False(Clear(0));
            Assert.False(Clear(.12f));
            Assert.False(Clear(.25f));
            wall.enabled = false;
            Physics.SyncTransforms();
            Assert.True(Clear(0));
            Assert.True(Clear(.12f));
            Assert.False(path.Clear(crate.position, target.position, crate, null));
        }

        [Test]
        public void SideWallRedirectsSmokeAndLowCeilingStopsIt()
        {
            var source = Box(new Vector3(1, .3f, -2.26f), new Vector3(.54f, .52f, .42f)).transform;
            var origin = source.position + Vector3.up * .57f;
            var position = origin - Vector3.forward * .17f;
            var velocity = new Vector3(0, 1, -.18f);
            Box(new Vector3(1, 1.5f, -2.8f), new Vector3(2, 3, .2f));
            Physics.SyncTransforms();
            Assert.True(path.RouteSmoke(source, origin, 1.76f, ref position, ref velocity));
            Assert.AreEqual(origin, position);
            Assert.AreEqual(Vector3.up, velocity);
            Box(new Vector3(1, 1.4f, -2.26f), new Vector3(1, .1f, 1));
            Physics.SyncTransforms();
            Assert.False(path.RouteSmoke(source, origin, 1.76f, ref position, ref velocity));
        }

        [Test]
        public void EmbeddedHeatSourceCannotEscapeOrUseZeroLengthShortcut()
        {
            var from = Box(Vector3.zero, Vector3.one * .5f).transform;
            var wall = Box(Vector3.zero, new Vector3(.16f, 3, 1.7f));
            Physics.SyncTransforms();
            Assert.False(path.Clear(from.position, from.position + Vector3.right, from, null));
            Assert.False(path.Clear(from.position, from.position, from, null));
            wall.isTrigger = true;
            Physics.SyncTransforms();
            Assert.True(path.Clear(from.position, from.position + Vector3.right, from, null));
        }
    }
}
