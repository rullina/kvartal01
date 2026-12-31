using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using NUnit.Framework;
using UnityEngine;

namespace Kvartal.DemoReactions.Tests
{
    public sealed class SwatPerceptionTests
    {
        Transform yard, eye;
        BoxCollider wall;
        SwatActor officer;
        int listeners;

        [SetUp]
        public void BindOfficer()
        {
            listeners = GameEvents.Bus.SubscriberCount<ShotFired>();
            yard = new GameObject("Perception yard").transform;
            yard.position = new Vector3(-153, 6, 119);
            eye = new GameObject("Player eye").transform;
            eye.SetParent(yard, false);
            eye.localPosition = new Vector3(0, 1.59f, 5);
            wall = new GameObject("Sight blocker") { layer = 8 }.AddComponent<BoxCollider>();
            wall.transform.SetParent(yard, false);
            wall.transform.localPosition = new Vector3(0, 1.5f, 8);
            wall.size = new Vector3(24, 3, .25f);
            var prefab = Resources.Load<GameObject>("D2Officer");
            officer = Object.Instantiate(prefab, yard.position, yard.rotation, yard).GetComponent<SwatActor>();
            officer.Bind(yard, yard, eye, new BulletSimulator());
        }

        [TearDown]
        public void ReleaseOfficer()
        {
            // EditMode does not guarantee OnDisable for the bound officer.
            if (officer && officer.Body != null)
            {
                officer.enabled = false;
                officer.ResetActor();
                officer.Body.Dispose();
            }
            if (yard) Object.DestroyImmediate(yard.gameObject);
            Assert.AreEqual(listeners, GameEvents.Bus.SubscriberCount<ShotFired>());
        }

        void Step()
        {
            Physics.SyncTransforms();
            officer.Tick(.02f);
        }

        [Test]
        public void PatrolNeedsAnUnobstructedTargetInRangeAndInFront()
        {
            wall.enabled = false;
            eye.localPosition = new Vector3(0, 1.59f, -4);
            Step();
            Assert.IsFalse(officer.HasLastKnown);
            eye.localPosition = new Vector3(0, 1.59f, 32);
            for (int i = 0; i < 60; i++) Step();
            Assert.AreEqual(SwatDecision.Patrol, officer.Decision);
            Assert.Greater(officer.transform.localPosition.z, .3f);
            wall.enabled = true;
            eye.localPosition = new Vector3(0, 1.59f, 11);
            Step();
            Assert.IsFalse(officer.HasLastKnown);
            wall.enabled = false;
            Step();
            Assert.AreEqual(SwatDecision.Cover, officer.Decision);
            Assert.AreEqual(UnityAxes.ToCore(eye.position), officer.LastKnown);
        }

        [Test]
        public void GunshotLeadsToItsOriginThenExpiresWithoutNewEvidence()
        {
            var sound = UnityAxes.ToCore(eye.position);
            eye.localPosition = new Vector3(3, 1.59f, 11);
            GameEvents.Publish(new ShotFired(sound, "police"));
            GameEvents.Publish(new ShotFired(sound + Vec3.Right * 40, "rifle"));
            Step();
            Assert.IsFalse(officer.Alert);
            GameEvents.Publish(new ShotFired(sound, "rifle"));
            Assert.IsTrue(officer.HasLastKnown);
            bool investigated = false, searched = false;
            for (int i = 0; i < 750 && officer.Alert; i++)
            {
                Step();
                if (officer.HasLastKnown) Assert.AreEqual(sound, officer.LastKnown);
                investigated |= officer.Decision == SwatDecision.Investigate;
                if (officer.Decision == SwatDecision.Search &&
                    officer.Position.DistanceTo(sound.WithY(officer.Position.Y)) < .05f) searched = true;
            }
            Assert.IsTrue(investigated);
            Assert.IsTrue(searched, "Inspect the shot origin on the near side of the wall.");
            Assert.IsFalse(officer.HasLastKnown);
            Assert.AreEqual(SwatDecision.Patrol, officer.Decision);
            Assert.Zero(officer.Replies);
        }

        [Test]
        public void SquadGuardsSurviveResetAndVetoPatrolAndFire()
        {
            int moves = 0, shots = 0;
            bool allowFire = false;
            officer.AlertOnSight = false;
            officer.CanMove = (from, to) => { moves++; return false; };
            officer.CanFire = (from, to) => { shots++; return allowFire; };
            officer.ResetActor();
            for (int i = 0; i < 60; ++i) Step();
            Assert.IsFalse(officer.Alert, "Keep onboarding quiet despite an unobstructed view.");
            Assert.Greater(moves, 0);
            Assert.AreEqual(yard.position, officer.transform.position);

            officer.HearShot(UnityAxes.ToCore(eye.position), "rifle");
            for (int i = 0; i < 100; ++i) Step();
            Assert.Greater(shots, 0);
            Assert.Zero(officer.Replies);
            allowFire = true;
            for (int i = 0; i < 150 && officer.Replies == 0; ++i) Step();
            Assert.AreEqual(1, officer.Replies);
        }

        [Test]
        public void SearchIgnoresHiddenMovementUntilSightReturnsAndResetClearsContact()
        {
            var seen = UnityAxes.ToCore(eye.position);
            for (int i = 0; i < 150 && officer.Replies == 0; i++) Step();
            Assert.AreEqual(1, officer.Replies);
            Assert.AreEqual(seen, officer.LastKnown);
            for (int i = 0; i < 250; i++)
            {
                eye.localPosition = new Vector3(i % 2 == 0 ? 4 : -4, 1.59f, 11);
                Step();
                Assert.AreEqual(seen, officer.LastKnown);
                Assert.AreEqual(1, officer.Replies, "Losing sight must cancel the burst.");
            }
            Assert.AreEqual(SwatDecision.Search, officer.Decision);
            Assert.Less(officer.Position.DistanceTo(seen.WithY(officer.Position.Y)), .05f);
            wall.enabled = false;
            for (int i = 0; i < 350 && officer.Replies == 1; i++) Step();
            Assert.AreEqual(UnityAxes.ToCore(eye.position), officer.LastKnown);
            Assert.Greater(officer.Replies, 1);

            wall.enabled = true;
            officer.ResetActor();
            Step();
            Assert.AreEqual(SwatDecision.Patrol, officer.Decision);
            Assert.IsFalse(officer.HasLastKnown);
            Assert.Zero(officer.Replies);
            Assert.AreEqual(yard.position, officer.transform.position);
            Assert.AreEqual(listeners + 1, GameEvents.Bus.SubscriberCount<ShotFired>());
        }
    }
}
