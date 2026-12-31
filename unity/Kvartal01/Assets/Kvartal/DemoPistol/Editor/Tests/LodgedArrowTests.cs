using Kvartal.Core.Ballistics;
using NUnit.Framework;
using UnityEngine;

namespace Kvartal.DemoPistol.Editor.Tests
{
    public sealed class LodgedArrowTests
    {
        readonly Vector3 origin = new Vector3(710, 180, 610);
        Transform carrier, model, scene;
        BoxCollider host;
        ArrowFlight flight;
        UnityBulletWorld world;
        Vector3 wound;
        bool sameLife;
        int hits, pickups;

        BoxCollider Box(Transform parent, Vector3 at, Vector3 size)
        {
            var go = new GameObject("Fixture");
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            var box = go.AddComponent<BoxCollider>();
            box.size = size;
            return box;
        }

        [SetUp]
        public void SetUp()
        {
            scene = new GameObject("Fixture").transform;
            carrier = new GameObject("Actor").transform;
            carrier.SetParent(scene, false);
            carrier.position = wound = origin;
            sameLife = true;
            hits = pickups = 0;
            host = Box(carrier, origin + Vector3.forward * .1f, Vector3.one * .2f);
            var player = new GameObject("Player").transform;
            player.SetParent(scene, false);
            player.position = origin - Vector3.up - Vector3.forward * 3;
            world = new UnityBulletWorld { playerRoot = player };
            var sim = new BulletSimulator();
            sim.HitLanded += _ => hits++;
            flight = new ArrowFlight(sim, bolt => { pickups++; return true; })
            {
                BindWound = (c, p) => new ArrowWound(carrier, () => sameLife, () => wound)
            };
            Physics.SyncTransforms();
            Assert.IsTrue(flight.Launch(false, 1, origin - Vector3.forward, Vector3.forward));
            flight.Step(.02f, world);
            model = GameObject.Find("Bow arrow").transform;
            flight.PoseBodies(.016f);
            Assert.AreEqual(1, hits);
        }

        [TearDown]
        public void TearDown()
        {
            flight.Clear();
            Object.DestroyImmediate(scene.gameObject);
        }

        Vector3 Nock => model.position - model.forward * .77f;

        void Attached()
        {
            Assert.AreEqual(1, flight.ActiveCount);
            Assert.Less(Vector3.Distance(wound, model.position - model.forward * .035f), .0002f);
            Assert.IsNull(model.GetComponentInChildren<Rigidbody>());
            Assert.IsNull(model.GetComponentInChildren<Collider>());
            Assert.AreEqual(1, hits);
        }

        [Test]
        public void TracksSkinAndIgnoresOnlyThisCarrierEvenWhenHitboxDisables()
        {
            Box(carrier, wound - Vector3.forward * .4f, Vector3.one * .3f);
            host.enabled = false;
            wound += Vector3.up * .22f;
            carrier.rotation = Quaternion.Euler(0, 65, 0);
            flight.Step(.5f, world);
            flight.PoseBodies(.016f);
            Attached();
            Assert.Less(Vector3.Angle(model.forward, carrier.forward), .3f);
            sameLife = false;
            flight.PoseBodies(.016f);
            Assert.AreEqual(0, flight.ActiveCount);
        }

        [TestCase(.32f, .009f)]
        [TestCase(.68f, .029f)]
        public void AbruptTurnCannotSweepThroughThinPost(float length, float radius)
        {
            var post = Box(scene, wound - Quaternion.Euler(0, 26, 0) * Vector3.forward * length,
                new Vector3(.012f, 2, .012f));
            carrier.rotation = Quaternion.Euler(0, 58, 0);
            flight.PoseBodies(.016f);
            Attached();
            float turn = Vector3.SignedAngle(Vector3.forward, model.forward, Vector3.up);
            Assert.That(turn, Is.InRange(10f, 26f));
            Vector3 near = wound + Vector3.Project(post.transform.position - wound, model.forward);
            Assert.GreaterOrEqual(Vector3.Distance(near, post.ClosestPoint(near)), radius - .001f);
            post.enabled = false;
            for (int i = 0; i < 20; i++) flight.PoseBodies(.016f);
            Assert.Less(Vector3.Angle(carrier.forward, model.forward), .3f);
        }

        [Test]
        public void ThinWallEnteringFeathersKeepsArrowOnNearSide()
        {
            var vane = wound - model.forward * .685f;
            var wall = Box(scene, vane - Vector3.up * .021f, new Vector3(.18f, .008f, .06f));
            flight.PoseBodies(.016f);
            Attached();
            var moved = model.position - model.forward * .72f;
            Assert.Greater(moved.y, vane.y);
            Assert.GreaterOrEqual(Vector3.Distance(moved, wall.ClosestPoint(moved)), .0289f);
        }

        [Test]
        public void FeathersClearFloorAndPickupRequiresClearSight()
        {
            Box(scene, origin - Vector3.up * .35f, new Vector3(3, .1f, 3));
            carrier.rotation = Quaternion.Euler(-35, 0, 0);
            flight.PoseBodies(.016f);
            Attached();
            Assert.That(Nock.y - origin.y, Is.InRange(-.272f, -.25f));
            carrier.rotation = Quaternion.identity;
            var cover = Box(scene, origin - Vector3.forward * .85f, new Vector3(2, 2, .02f));
            world.playerRoot.position = origin - Vector3.up - Vector3.forward;
            flight.PoseBodies(.016f);
            flight.Step(.5f, world);
            Assert.AreEqual(0, pickups);
            cover.enabled = false;
            flight.Step(.02f, world);
            flight.Step(.02f, world);
            Assert.AreEqual(1, pickups);
            Assert.AreEqual(0, flight.ActiveCount);
            Assert.IsFalse(model);
        }

        [TestCase(false, true)]
        [TestCase(true, true)]
        [TestCase(true, false)]
        public void CompressionResistsOnlyClosingDynamicSegments(bool bolt, bool closing)
        {
            flight.Clear();
            hits = 0;
            var body = host.gameObject.AddComponent<Rigidbody>();
            body.useGravity = false;
            body.mass = 2;
            var away = Vector3.right;
            body.linearVelocity = away * (closing ? -4 : 4);
            int count = 0;
            flight.Resistance += (part, impulse) =>
            {
                Assert.AreSame(body, part);
                Assert.That(Vector3.Dot(away, impulse), Is.InRange(.001f, .321f));
                ++count;
            };
            Physics.SyncTransforms();
            for (int i = 0; i < 2; ++i)
                Assert.IsTrue(flight.Launch(bolt, 1, origin - Vector3.forward, Vector3.forward));
            flight.Step(.02f, world);
            flight.PoseBodies(.016f);
            flight.Step(.02f, world);
            Assert.AreEqual(0, count);
            Box(scene, wound - Vector3.forward * .33f - away * .013f, new Vector3(.01f, 1, .08f));
            flight.PoseBodies(.016f);
            flight.Step(.02f, world);
            Assert.AreEqual(closing ? 1 : 0, count);
            Assert.AreEqual(2, hits);
            Assert.AreEqual(2, flight.ActiveCount);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void PinnedWoundReleasesOnNearSideAndKeepsOnePickup(bool bolt)
        {
            float radius = .029f;
            if (bolt)
            {
                flight.Clear();
                hits = 0;
                Assert.IsTrue(flight.Launch(true, 1, origin - Vector3.forward, Vector3.forward));
                flight.Step(.02f, world);
                flight.PoseBodies(.016f);
                model = GameObject.Find("Crossbow bolt").transform;
                radius = Resources.Load<GameObject>("Kvartal/LocalBolt") ? .011f : .021f;
            }
            Box(scene, origin - Vector3.up * .45f, new Vector3(4, .1f, 4));
            Box(scene, origin + Vector3.forward * .16f, new Vector3(3, 3, .01f));
            carrier.position = wound = origin + Vector3.forward * .4f;
            for (int i = 0; i < 55; ++i) flight.PoseBodies(1f / 60);
            Assert.AreEqual(1, flight.ActiveCount);
            Assert.Less(model.position.z - origin.z, .155f);
            var end = model.position - model.forward * (bolt ? .49f : .77f);
            Assert.That(end.y - origin.y, Is.InRange(-.401f + radius, -.387f + radius));
            world.playerRoot.position = origin - Vector3.up - Vector3.forward;
            flight.Step(.5f, world);
            Assert.AreEqual(1, hits);
            Assert.AreEqual(1, pickups);
            Assert.AreEqual(0, flight.ActiveCount);
        }
    }
}
