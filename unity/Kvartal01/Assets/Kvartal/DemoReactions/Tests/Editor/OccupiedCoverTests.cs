using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using NUnit.Framework;
using UnityEngine;

namespace Kvartal.DemoReactions.Tests
{
    public sealed class OccupiedCoverTests
    {
        const float Dt = .02f;
        Transform yard, cover, car;
        SwatActor officer;
        PlayerHealth health;
        int listeners;

        Transform Marker(string name, Vector3 local)
        {
            var marker = new GameObject(name).transform;
            marker.SetParent(yard, false);
            marker.localPosition = local;
            return marker;
        }

        [SetUp]
        public void BindOfficer()
        {
            listeners = GameEvents.Bus.SubscriberCount<ShotFired>();
            yard = new GameObject("Occupied cover yard").transform;
            yard.position = new Vector3(-117, 6, 143);
            var floor = Marker("Floor", Vector3.down * .1f);
            floor.gameObject.layer = CollisionLayers.ToUnityLayer(CollisionLayers.World);
            floor.gameObject.AddComponent<BoxCollider>().size = new Vector3(36, .2f, 36);
            cover = Marker("Assigned cover", Vector3.forward * 8);
            car = Marker("Niva chassis", new Vector3(10, .86f, 8));
            car.gameObject.layer = CollisionLayers.ToUnityLayer(CollisionLayers.Vehicle);
            car.gameObject.AddComponent<BoxCollider>().size = new Vector3(1.58f, 1.18f, 3.53f);
            car.localRotation = Quaternion.Euler(0, 90, 0);

            var eye = Marker("Player out of sight", new Vector3(0, 1.59f, -24));
            var prefab = Resources.Load<GameObject>("D2Officer");
            officer = Object.Instantiate(prefab, yard.position, yard.rotation, yard).GetComponent<SwatActor>();
            officer.AlertOnSight = false;
            health = new PlayerHealth();
            officer.Bind(yard, cover, eye, new BulletSimulator(), health);
            officer.CanMove = (from, to) => to.x <= yard.position.x + 1;
        }

        [TearDown]
        public void ReleaseOfficer()
        {
            if (officer && officer.Body != null)
            {
                officer.enabled = false;
                officer.ResetActor();
                officer.Body.Dispose();
            }
            if (yard) Object.DestroyImmediate(yard.gameObject);
            Assert.AreEqual(listeners, GameEvents.Bus.SubscriberCount<ShotFired>());
        }

        void HearShot()
        {
            Physics.SyncTransforms();
            var shot = yard.TransformPoint(new Vector3(0, 1.59f, 12));
            officer.HearShot(UnityAxes.ToCore(shot), "rifle");
            Assert.IsTrue(officer.GoingToCover);
        }

        void Step()
        {
            Physics.SyncTransforms();
            var before = officer.transform.position;
            officer.Tick(Dt);
            var feet = officer.transform.position;
            Assert.LessOrEqual(Vector3.Distance(before, feet), 3.3f * Dt + .00003f);
            Assert.LessOrEqual(feet.x, yard.position.x + 1.0001f, "Respect the squad movement guard.");
            Assert.IsFalse(Physics.CheckCapsule(feet + Vector3.up * .32f, feet + Vector3.up * 1.52f,
                .24f, CollisionLayers.ToUnityMask(LayerMasks.WorldAndVehicle), QueryTriggerInteraction.Ignore));
            Assert.AreEqual(SwatDecision.Cover, officer.Decision, "A timeout cannot count as arrival.");
            Assert.Zero(officer.Replies);
        }

        float ReachCover()
        {
            for (int i = 0; i < 350 && officer.GoingToCover; ++i) Step();
            Assert.IsFalse(officer.GoingToCover, "The officer must reach a free position.");
            Step();
            Assert.Greater(officer.Crouch, 0);
            return Vector3.Distance(cover.position, officer.transform.position);
        }

        [Test]
        public void PlayerDeathStopsTheMoveAndResetClearsTheOrder()
        {
            HearShot();
            for (int i = 0; i < 20; ++i) Step();
            Assert.Greater(officer.Speed, 0);
            var last = officer.Position;
            var clue = officer.LastKnown;
            health.Damage(100, last);
            officer.HearShot(last, "rifle");
            for (int i = 0; i < 50; ++i) Step();
            Assert.AreEqual(clue, officer.LastKnown);
            Assert.AreEqual(last, officer.Position);
            Assert.Zero(officer.Speed);
            health.Revive();
            officer.ResetActor();
            Assert.IsFalse(officer.Alert || officer.GoingToCover);
        }

        [Test]
        public void ParkedCarForcesNearbyFreeCover()
        {
            car.position = cover.position + Vector3.up * .86f;
            HearShot();
            Assert.That(ReachCover(), Is.InRange(1f, 4.02f));
        }

        [Test]
        public void CarMovingOntoAssignedCoverInvalidatesTheRouteInProgress()
        {
            HearShot();
            for (int i = 0; i < 100 && officer.transform.localPosition.z < 1.5f; ++i) Step();
            Assert.GreaterOrEqual(officer.transform.localPosition.z, 1.5f);
            Assert.Greater(officer.Speed, 0);
            car.position = cover.position + Vector3.up * .86f;
            Assert.That(ReachCover(), Is.InRange(1f, 4.02f));
        }

        [Test]
        public void BriefObstructionClearsInTimeToKeepAssignedCover()
        {
            car.position = cover.position + Vector3.up * .86f;
            HearShot();
            for (int i = 0; i < 15; ++i) Step();
            Assert.IsTrue(officer.GoingToCover);
            car.position += Vector3.right * 10;
            Assert.Less(ReachCover(), .02f);
        }
    }
}
