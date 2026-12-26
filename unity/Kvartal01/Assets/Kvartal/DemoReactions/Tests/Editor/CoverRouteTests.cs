using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using NUnit.Framework;
using UnityEngine;

namespace Kvartal.DemoReactions.Tests
{
    public sealed class CoverRouteTests
    {
        const float Dt = 1f / 60;
        Transform yard, cover;
        D2Encounter encounter;
        SwatActor officer;

        Transform Marker(string name, Vector3 local)
        {
            var marker = new GameObject(name).transform;
            marker.SetParent(yard, false);
            marker.localPosition = local;
            return marker;
        }

        BoxCollider Box(int layer, Vector3 center, Vector3 size)
        {
            var part = Marker("Obstacle", center);
            part.gameObject.layer = CollisionLayers.ToUnityLayer(layer);
            var box = part.gameObject.AddComponent<BoxCollider>();
            box.size = size;
            return box;
        }

        [SetUp]
        public void SetUp()
        {
            yard = new GameObject("Officer navigation").transform;
            yard.position = new Vector3(132, 5, -95);
            Marker("SwatStart", Vector3.zero);
            cover = Marker("Cover", new Vector3(.07f, 0, 8.13f));
            Marker("Pane", new Vector3(10, 1, 0));
            var eye = Marker("Player", new Vector3(0, 1.6f, 12));
            Box(CollisionLayers.World, Vector3.down * .1f, new Vector3(30, .2f, 30));
            encounter = D2Encounter.Install(yard, eye, new BulletSimulator());
            encounter.AfterExit();
            officer = encounter.Officer;
            officer.AlertOnSight = false;
            officer.HearShot(UnityAxes.ToCore(eye.position), "rifle");
            Assert.IsTrue(officer.GoingToCover);
        }

        [TearDown]
        public void TearDown()
        {
            if (encounter)
            {
                encounter.ResetEncounter();
                encounter.Officer.Body.Dispose();
            }
            Object.DestroyImmediate(yard.gameObject);
        }

        Vector3 Step()
        {
            Physics.SyncTransforms();
            Vector3 before = officer.transform.position;
            officer.Tick(Dt);
            Vector3 after = officer.transform.position;
            Assert.That(Vector3.Distance(before, after), Is.LessThanOrEqualTo(.056f));
            Assert.IsFalse(Physics.CheckCapsule(after + Vector3.up * .32f, after + Vector3.up * 1.52f,
                .24f, CollisionLayers.ToUnityMask(LayerMasks.WorldAndVehicle), QueryTriggerInteraction.Ignore),
                "The movement capsule must stay outside cars and walls.");
            return after - yard.position;
        }

        void AssertArrived()
        {
            Assert.IsFalse(officer.GoingToCover);
            Assert.That(Vector3.Distance(cover.position, officer.transform.position), Is.LessThan(.02f));
        }

        [Test]
        public void ParkedNivaRequiresAClearDetour()
        {
            // Same chassis box as NivaPilotBuild, parked across the route.
            var car = Box(CollisionLayers.Vehicle, new Vector3(0, .86f, 3), new Vector3(1.58f, 1.18f, 3.53f));
            car.transform.localRotation = Quaternion.Euler(0, 90, 0);
            float widest = 0;
            for (int i = 0; i < 480 && officer.GoingToCover; ++i)
                widest = Mathf.Max(widest, Mathf.Abs(Step().x));
            Assert.That(widest, Is.GreaterThan(2f));
            AssertArrived();
        }

        [Test]
        public void BlockingTheChosenSideForcesAnOppositeDetour()
        {
            Box(CollisionLayers.World, new Vector3(0, 1, 3), new Vector3(3, 2, .2f));
            var gate = Box(CollisionLayers.World, new Vector3(10, 1, 1.8f), new Vector3(8, 2, .1f));
            Vector3 position = Vector3.zero;
            for (int i = 0; i < 120 && Mathf.Abs(position.x) < .3f; ++i) position = Step();
            Assert.That(Mathf.Abs(position.x), Is.GreaterThanOrEqualTo(.3f));
            float side = Mathf.Sign(position.x);
            gate.transform.localPosition = new Vector3(4 * side, 1, 1.8f);
            bool crossedOpposite = false;
            for (int i = 0; i < 480 && officer.GoingToCover; ++i)
            {
                position = Step();
                if (Mathf.Abs(position.z - 3) < .1f && position.x * side < -1.7f) crossedOpposite = true;
            }
            Assert.IsTrue(crossedOpposite);
            AssertArrived();
        }

        [Test]
        public void SealedRouteWaitsWithoutFalseCoverAndRecoversWhenOpened()
        {
            var wall = Box(CollisionLayers.World, new Vector3(0, 1, 3), new Vector3(60, 2, .1f));
            for (int i = 0; i < 90; ++i)
            {
                Assert.That(Step().sqrMagnitude, Is.LessThan(.0001f));
                Assert.IsTrue(officer.GoingToCover);
                Assert.IsFalse(officer.Peeking);
                Assert.Zero(officer.Crouch);
                Assert.Zero(officer.Replies);
                Assert.Zero(officer.Speed);
            }
            wall.enabled = false;
            for (int i = 0; i < 240 && officer.GoingToCover; ++i) Step();
            AssertArrived();
        }
    }
}
