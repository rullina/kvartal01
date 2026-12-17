using System;
using Kvartal.Actors.AI;
using Kvartal.Actors.Navigation;
using Kvartal.Contracts;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;

namespace Kvartal.AdapterCheck
{
    public class NavigationTests
    {
        NavMeshAgent agent;

        [SetUp]
        public void SetUp()
        {
            StubScene.Clear();
            agent = new GameObject().AddComponent<NavMeshAgent>();
        }

        [Test]
        public void PartialPathEndsAtLastReachablePointAndInvalidPathHasNoGoal()
        {
            var actor = new NavMeshActor(agent, "civilian");
            actor.RunTo(Vec3.One);
            agent.pathPending = false;
            agent.hasPath = true;
            agent.pathStatus = NavMeshPathStatus.PathPartial;
            agent.remainingDistance = 2;
            Assert.That(actor.HasGoal, Is.True);
            agent.remainingDistance = 0.3f;
            Assert.That(actor.HasGoal, Is.False);
            agent.remainingDistance = float.PositiveInfinity;
            agent.pathStatus = NavMeshPathStatus.PathInvalid;
            Assert.That(actor.HasGoal, Is.False);
            UnityEngine.Object.Destroy(agent);
            Assert.That(actor.Alive, Is.False);
        }

        [Test]
        public void PoliceWaitForPathAndArrivalBeforeCrouching()
        {
            var police = new PoliceAI(new XorShiftRandom(5), null, null);
            var actor = new NavMeshActor(agent, "police");
            actor.Position = new Vec3(4, 1, -2);
            Assert.That(agent.transform.position, Is.EqualTo(new Vector3(4, 1, 2)));
            var unit = police.Add(actor, new Vec3(1, 2, 3));
            Assert.That(agent.destination, Is.EqualTo(new Vector3(1, 2, -3)));
            Assert.That(agent.speed, Is.EqualTo(3.3f));
            police.Step(1.0 / 60);
            Assert.That(unit.State, Is.EqualTo(PoliceAI.UnitState.Moving));
            agent.pathPending = false;
            agent.hasPath = true;
            agent.remainingDistance = 1;
            police.Step(1.0 / 60);
            Assert.That(actor.CrouchWanted, Is.False);
            agent.remainingDistance = 0.44f;
            police.Step(1.0 / 60);
            Assert.That(actor.CrouchWanted, Is.True);
            Assert.That(unit.State, Is.EqualTo(PoliceAI.UnitState.Cover));
        }

        [Test]
        public void CrowdRunsThroughBreachAndReleasesActor()
        {
            var crowd = new Crowd(new XorShiftRandom(7), null) {
                Center = Vec3.Zero, HasBreach = true, Breach = new Vec3(0, 0, -10), Panicking = true
            };
            var actor = new NavMeshActor(agent, "civilian");
            agent.isStopped = true; // Переиспользованный агент из пула.
            actor.Place(new Vec3(0, 0, -4), Mathf.PI / 2);
            Assert.That(agent.isStopped, Is.False);
            Assert.That(agent.transform.forward.x, Is.EqualTo(-1f).Within(0.001));
            actor.Panic(Vec3.Zero);
            crowd.Track(actor);
            crowd.OpenBreach();
            Assert.That(agent.speed, Is.EqualTo(5.4f));
            Assert.That(agent.destination.z, Is.EqualTo(9));
            agent.transform.position = new Vector3(0, 0, 10);
            crowd.Step(1.0 / 60);
            Assert.That(agent.destination.z, Is.EqualTo(40));
            agent.transform.position = new Vector3(0, 0, 39);
            crowd.Step(1.0 / 60);
            Assert.That(actor.Alive, Is.False);
            Assert.That(crowd.People, Is.Empty);
            Assert.That(actor.HasGoal, Is.False);
        }

        [Test]
        public void RejectionCancelsOldRouteAndNoMapDoesNotStartOne()
        {
            var actor = new NavMeshActor(agent, "civilian");
            int rejected = 0;
            actor.RouteRejected += _ => rejected++;
            actor.RunTo(Vec3.One);
            Assert.That(actor.HasGoal, Is.True);
            agent.AcceptDestination = false;
            actor.RunTo(Vec3.Zero);
            Assert.That(actor.HasGoal, Is.False);
            agent.isOnNavMesh = false;
            actor.RunTo(Vec3.One);
            Assert.That(rejected, Is.EqualTo(2));
            Assert.Throws<InvalidOperationException>(() => actor.Position = Vec3.Zero);
        }

        [Test]
        public void DownAndRisingPauseAgentAndNotifyOnce()
        {
            var actor = new NavMeshActor(agent, "swat");
            int count = 0;
            actor.GotUp += () => count++;
            actor.SetPosture(true, false);
            actor.TakeCover(Vec3.One);
            Assert.That(actor.HasGoal, Is.False);
            actor.SetPosture(false, true);
            Assert.That(agent.isStopped, Is.True);
            actor.SetPosture(false, false);
            actor.SetPosture(false, false);
            Assert.That(agent.isStopped, Is.False);
            Assert.That(count, Is.EqualTo(1));
        }
    }
}
