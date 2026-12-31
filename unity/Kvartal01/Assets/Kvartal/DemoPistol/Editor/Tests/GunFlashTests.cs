using Kvartal.Core.Ballistics;
using NUnit.Framework;
using UnityEngine;

namespace Kvartal.DemoPistol.Editor.Tests
{
    public sealed class GunFlashTests
    {
        [Test]
        public void RimIgnoresRearSightAndUnevenVertexDensity()
        {
            var vertices = new[] { new Vector3(-.01f, -.5f, .02f), new Vector3(.01f, -.498f, .04f),
                new Vector3(.01f, -.5f, .04f), new Vector3(.03f, .1f, .12f) };
            var bounds = new Bounds(vertices[0], Vector3.zero);
            foreach (var point in vertices) bounds.Encapsulate(point);
            var tip = D1GunFlash.FrontRim(vertices, bounds);
            Assert.Less(Vector3.Distance(new Vector3(0, -.5f, .03f), tip), .00001f);
            Assert.IsNotNull(Resources.Load<Shader>("D1GunFlash"));
        }

        [Test]
        public void ViewVolumeHonorsMaskOwnerTriggersAndSaturation()
        {
            var root = new GameObject("Flash test").transform;
            var eye = new Vector3(4100, 120, 4100);
            var center = eye + Vector3.forward * .7f;
            var contacts = new Collider[16];
            var world = new UnityBulletWorld { mask = 1 << 8 };
            BoxCollider Box(Transform parent, float distance, int layer = 8)
            {
                var obj = new GameObject("Flash blocker") { layer = layer };
                obj.transform.SetParent(parent);
                obj.transform.position = eye + Vector3.forward * distance;
                var box = obj.AddComponent<BoxCollider>();
                box.size = new Vector3(.2f, .2f, .005f);
                return box;
            }
            bool Clear()
            {
                Physics.SyncTransforms();
                return D1GunFlash.Clear(world, contacts, eye, center, .08f);
            }
            try
            {
                world.playerRoot = Box(root, 0).transform;
                Box(world.playerRoot, .1f);
                world.ignoredCollider = Box(root, .25f);
                Box(root, .3f, 9);
                Assert.IsTrue(Clear(), "shooter, walking controller and excluded layer");
                Assert.IsFalse(D1GunFlash.Clear(world, new Collider[1], eye, center, .08f), "full buffer");
                var plate = Box(root, .4f);
                Assert.IsFalse(Clear(), "thin wall");
                plate.isTrigger = true;
                Assert.IsFalse(Clear(), "trigger glass");
                plate.transform.position = eye;
                Assert.IsFalse(Clear(), "embedded eye");
                plate.transform.position = center + Vector3.forward * .04f;
                Assert.IsFalse(Clear(), "flash radius intersects cover");
                plate.transform.position = center + Vector3.forward * .2f;
                Assert.IsTrue(Clear(), "distant wall beyond muzzle");
            }
            finally { Object.DestroyImmediate(root.gameObject); }
        }
    }
}
