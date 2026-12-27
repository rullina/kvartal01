using NUnit.Framework;
using UnityEngine;

namespace Kvartal.DemoReactions.Tests
{
    public sealed class SwatRecoveryTests
    {
        static readonly Vector3 Origin = new Vector3(-151, 12, 132);
        SwatActor actor;
        GameObject scenery;
        BoxCollider floor;
        SwatBody Body => actor.Body;

        BoxCollider Box(Vector3 offset, Vector3 size, int layer = 8)
        {
            var go = new GameObject("Recovery obstacle") { layer = layer };
            go.transform.SetParent(scenery.transform, false);
            go.transform.position = Origin + offset;
            var shape = go.AddComponent<BoxCollider>();
            shape.size = size;
            return shape;
        }

        [SetUp]
        public void PlaceFallenBody()
        {
            scenery = new GameObject("Recovery fixture");
            floor = Box(Vector3.down * .1f, new Vector3(5, .2f, 5));
            var prefab = Resources.Load<GameObject>("D2Officer");
            actor = Object.Instantiate(prefab, Origin + Vector3.up, Quaternion.identity).GetComponent<SwatActor>();
            actor.Initialize();
            Body.ApplyVehicleImpulse(actor.transform.position, Vector3.right * 100);
            // Rotate the complete physical rig onto its back at the lower landing.
            // No solver or scene time needed to exercise the production get-up queries.
            var pelvis = actor.transform.Find("D2 Bip01 Pelvis").GetComponent<Rigidbody>();
            var at = pelvis.position;
            var rotation = Quaternion.Euler(90, 0, 0);
            foreach (var part in actor.GetComponentsInChildren<Rigidbody>())
            {
                part.position = Origin + Vector3.up * .22f + rotation * (part.position - at);
                part.rotation = rotation * part.rotation;
                part.linearVelocity = part.angularVelocity = Vector3.zero;
            }
            Physics.SyncTransforms();
        }

        [TearDown]
        public void Remove()
        {
            if (actor)
            {
                Body?.Dispose();
                Object.DestroyImmediate(actor.gameObject);
            }
            Object.DestroyImmediate(scenery);
        }

        void AssertBlocked()
        {
            Body.Tick(2.5f);
            Assert.IsTrue(Body.Down && !Body.Rising);
            Assert.AreEqual(14, Body.DynamicCount);
            Assert.AreEqual(Origin + Vector3.up, actor.transform.position);
        }

        [TestCase(8, false)]
        [TestCase(9, false)]
        [TestCase(9, true)]
        [TestCase(10, false)]
        [TestCase(11, true)]
        [TestCase(28, false)]
        public void OccupantBlocksUntilClear(int layer, bool trigger)
        {
            var obstacle = Box(Vector3.up, new Vector3(.04f, 2, 2), layer);
            obstacle.isTrigger = trigger;
            AssertBlocked();
            obstacle.enabled = false;
            Body.Tick(.21f);
            Assert.IsTrue(Body.Rising && !Body.Down);
            Assert.Zero(Body.DynamicCount);
            Assert.That(Vector3.Distance(Origin, actor.transform.position), Is.LessThan(.005f));
            actor.Rig.ResetPose();
            Body.Tick(1.2f);
            Assert.IsFalse(Body.Rising || Body.Down);
            Assert.That(Body.AimFactor, Is.EqualTo(.55f).Within(.001f));
            Body.Tick(.8f);
            Assert.AreEqual(1, Body.AimFactor);
        }

        [Test]
        public void MissingSupportNarrowTreadAndCarRoofCannotBecomeFloor()
        {
            floor.enabled = false;
            AssertBlocked();
            floor.enabled = true;
            floor.size = new Vector3(.16f, .2f, 5);
            AssertBlocked();
            floor.size = new Vector3(5, .2f, 5);
            floor.gameObject.layer = 10;
            AssertBlocked();
        }

        [Test]
        public void LowCeilingBlocksButSceneryTriggerDoesNot()
        {
            var ceiling = Box(Vector3.up * 1.75f, new Vector3(3, .1f, 3));
            AssertBlocked();
            ceiling.isTrigger = true;
            Body.Tick(.21f);
            Assert.IsTrue(Body.Rising);
        }

        [Test]
        public void CivilianRequiresNavigableLandingAndRechecksDuringRise()
        {
            Body.Armored = false;
            Body.CanStandAt = _ => false;
            AssertBlocked();
            Body.CanStandAt = feet => feet.x < Origin.x - .25f;
            Body.Tick(.21f);
            Assert.IsTrue(Body.Rising);
            Assert.Less(actor.transform.position.x, Origin.x - .25f);
            Body.CanStandAt = _ => false;
            actor.Rig.ResetPose();
            Body.Tick(1.2f);
            Assert.IsTrue(Body.Down && !Body.Rising);
            actor.ResetActor();
            Assert.IsFalse(Body.Armored);
            Assert.IsFalse(Body.CanStandAt(Origin));
        }

        [Test]
        public void AValidNavigationPointAcrossAWallIsUnreachable()
        {
            Box(Vector3.left * .18f + Vector3.up, new Vector3(.02f, 2, 3));
            Body.CanStandAt = feet => feet.x < Origin.x - .25f;
            AssertBlocked();
        }

        [Test]
        public void CannotRecoverOnTopOfTallCover()
        {
            floor.transform.position += Vector3.up * 1.5f;
            foreach (var part in actor.GetComponentsInChildren<Rigidbody>())
                part.position += Vector3.up * 1.5f;
            AssertBlocked();
        }

        [Test]
        public void InterruptedRiseRechecksTheLandingWithoutASecondKnockdownDelay()
        {
            Body.Tick(2.5f);
            Assert.IsTrue(Body.Rising);
            var car = Box(Vector3.up, Vector3.one, 10);
            actor.Rig.ResetPose();
            Body.Tick(.2f);
            Assert.IsTrue(Body.Down && !Body.Rising);
            Body.Tick(.21f);
            Assert.IsTrue(Body.Down && !Body.Rising);
            car.enabled = false;
            Body.Tick(.10f);
            Assert.IsTrue(Body.Down && !Body.Rising);
            Body.Tick(.11f);
            Assert.IsTrue(Body.Rising && !Body.Down);
            Assert.Zero(Body.DynamicCount);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void ChangedWorldInterruptsBlendBeforePoseCommit(bool carArrives)
        {
            Body.Tick(2.5f);
            Assert.IsTrue(Body.Rising);
            if (carArrives) Box(Vector3.up, Vector3.one, 10);
            else floor.enabled = false;
            actor.Rig.ResetPose();
            Body.Tick(1.2f);
            Assert.IsTrue(Body.Down && !Body.Rising);
            Assert.AreEqual(14, Body.DynamicCount);
            Assert.Zero(Body.AimFactor);
            Assert.That(actor.Rig.Bone("Bip01 Pelvis").position.y - Origin.y, Is.EqualTo(.22f).Within(.01f));
        }
    }
}
