using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using NUnit.Framework;
using UnityEngine;

namespace Kvartal.DemoPistol.Editor.Tests
{
    public sealed class ArrowFlightTests
    {
        // D2Encounter.BulletMask. Keep this assembly independent of DemoReactions.
        const int Mask = 1 | (1 << 8) | (1 << 9) | (1 << 10) | (1 << 11);
        readonly Vector3 eye = new Vector3(4300, 100, 4300);
        Transform root;
        ArrowFlight flight;
        UnityBulletWorld world;
        Collider struck;
        int hits, recovered;

        BoxCollider Plate(float distance, int layer, Transform parent)
        {
            var plate = new GameObject("Arrow test plate") { layer = layer };
            plate.transform.SetParent(parent, false);
            plate.transform.position = eye + Vector3.forward * distance;
            var box = plate.AddComponent<BoxCollider>();
            box.size = new Vector3(1, 1, .015f);
            return box;
        }

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("Arrow flight fixture").transform;
            var player = new GameObject("Shooter").transform;
            player.SetParent(root, false);
            player.position = eye - Vector3.up;
            world = new UnityBulletWorld { mask = Mask, playerRoot = player };
            hits = recovered = 0;
            struck = null;
            var simulation = new BulletSimulator();
            simulation.HitLanded += info =>
            {
                hits++;
                struck = ((UnityBulletCollider)info.Collider).Collider;
            };
            flight = new ArrowFlight(simulation, bolt => { recovered++; return true; });
        }

        [TearDown]
        public void TearDown()
        {
            flight.Clear();
            Object.DestroyImmediate(root.gameObject);
        }

        [Test]
        public void ThinMovingTriggerStopsBoltAndCarriesPickup()
        {
            Plate(.1f, 9, world.playerRoot);
            world.ignoredCollider = Plate(.2f, 8, root);
            Plate(.3f, 12, root);
            var car = Plate(.7f, 10, root);
            car.isTrigger = true;
            car.gameObject.AddComponent<BulletSurface>().vehicle = true;
            Plate(1.2f, 11, root);
            Physics.SyncTransforms();

            Assert.IsTrue(flight.Launch(true, 1, eye, Vector3.forward));
            flight.Step(0, world);
            Assert.AreEqual(0, hits);
            flight.Step(.02f, world);
            Assert.AreSame(car, struck);
            Assert.AreEqual(1, flight.ActiveCount);
            car.transform.position += Vector3.right * 5;
            car.transform.localScale = new Vector3(2, 1, 1);
            car.transform.rotation = Quaternion.Euler(0, 90, 0);
            Physics.SyncTransforms();
            flight.Step(.5f, world);
            Assert.AreEqual(0, recovered);
            world.playerRoot.position = car.transform.position - Vector3.right - Vector3.up;
            Physics.SyncTransforms();
            flight.Step(.02f, world);
            Assert.AreEqual(1, hits);
            Assert.AreEqual(1, recovered);
            Assert.AreEqual(0, flight.ActiveCount);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void FirstSurfaceBlocksTargetAndShatteredGlassLeavesNoPickup(bool glass)
        {
            var wall = Plate(.42f, 0, root);
            if (glass) wall.gameObject.AddComponent<BulletSurface>().surface = SurfaceKinds.Glass;
            Plate(.55f, 9, root);
            Physics.SyncTransforms();
            Assert.IsTrue(flight.Launch(false, 1, eye, Vector3.forward));
            flight.Step(.02f, world);
            Assert.AreSame(wall, struck);
            Assert.AreEqual(glass ? 0 : 1, flight.ActiveCount);
            wall.enabled = false;
            flight.Step(.5f, world);
            Assert.AreEqual(1, hits);
            Assert.AreEqual(0, recovered);
            Assert.AreEqual(0, flight.ActiveCount);
        }

        [Test]
        public void CapacityNeverEvictsFlyingShotsAndClearAllowsReuse()
        {
            Plate(.6f, 8, root);
            Physics.SyncTransforms();
            for (int i = 0; i < 24; i++)
                Assert.IsTrue(flight.Launch(i % 2 == 0, 1, eye, Vector3.forward));
            Assert.IsFalse(flight.Launch(false, 1, eye, Vector3.forward));
            flight.Step(.02f, world);
            Assert.AreEqual(24, hits);
            Assert.IsTrue(flight.Launch(false, 1, eye, Vector3.forward));
            Assert.AreEqual(24, flight.ActiveCount);
            flight.Clear();
            flight.Clear();
            flight.Step(1, world);
            Assert.AreEqual(0, flight.ActiveCount);
            Assert.AreEqual(0, recovered);
            Assert.AreEqual(24, hits);
            Assert.IsTrue(flight.Launch(true, 1, eye, Vector3.forward));
            flight.Step(.02f, world);
            Assert.AreEqual(25, hits);
        }
    }
}
