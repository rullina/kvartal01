using System.Collections;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Kvartal.DemoReactions.Tests
{
    public sealed class CoverRouteTests
    {
        const float Dt = 1f / 60;
        Transform yard, cover;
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

        // Create and dispose the physics rig in Play Mode, away from editor simulations.
        // Run each case synchronously so FixedUpdate cannot interleave with manual ticks.
        void StartEncounter()
        {
            yard = new GameObject("Officer navigation").transform;
            yard.position = new Vector3(132, 5, -95);
            Marker("SwatStart", Vector3.zero);
            cover = Marker("Cover", new Vector3(.07f, 0, 8.13f));
            Marker("Pane", new Vector3(10, 1, 0));
            var eye = Marker("Player", new Vector3(0, 1.6f, 12));
            Box(CollisionLayers.World, Vector3.down * .1f, new Vector3(30, .2f, 30));
            var encounter = D2Encounter.Install(yard, eye, new BulletSimulator());
            encounter.AfterExit();
            officer = encounter.Officer;
            officer.AlertOnSight = false;
            officer.HearShot(UnityAxes.ToCore(eye.position), "rifle");
            Assert.IsTrue(officer.GoingToCover);
        }

        [UnityTearDown]
        public IEnumerator LeaveYard()
        {
            if (Application.isPlaying) yield return new ExitPlayMode();
        }

        Vector3 Step(float dt = Dt)
        {
            Physics.SyncTransforms();
            Vector3 before = officer.transform.position;
            officer.Tick(dt);
            Vector3 after = officer.transform.position;
            float travel = Vector3.Distance(before, after);
            Assert.That(travel, Is.LessThanOrEqualTo(3.3f * dt + .00003f));
            Assert.That(officer.Speed * dt, Is.EqualTo(travel).Within(.00003f),
                "The animation speed must account for travel clipped at a waypoint.");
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

        [UnityTest]
        public IEnumerator ParkedNivaRequiresAClearDetour()
        {
            yield return new EnterPlayMode();
            StartEncounter();
            // Same chassis box as NivaPilotBuild, parked across the route.
            var car = Box(CollisionLayers.Vehicle, new Vector3(0, .86f, 3), new Vector3(1.58f, 1.18f, 3.53f));
            car.transform.localRotation = Quaternion.Euler(0, 90, 0);
            float widest = 0;
            for (int i = 0; i < 480 && officer.GoingToCover; ++i)
                widest = Mathf.Max(widest, Mathf.Abs(Step().x));
            Assert.That(widest, Is.GreaterThan(2f));
            AssertArrived();
        }

        [UnityTest]
        public IEnumerator BlockingTheChosenSideForcesAnOppositeDetour()
        {
            yield return new EnterPlayMode();
            StartEncounter();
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

        [UnityTest]
        public IEnumerator SharpTurnAtRunSpeedClipsTheLastStepToTheCorner()
        {
            yield return new EnterPlayMode();
            StartEncounter();
            const float dt = .02f;
            for (int i = 0; i < 30; ++i) Step(dt);
            Assert.That(officer.Speed, Is.EqualTo(3.3f).Within(.001f));

            // Block the forward route at speed. The new route starts with 0.4 m to the right.
            var start = officer.transform.position - yard.position;
            Box(CollisionLayers.World, start + new Vector3(-1.95f, 1, .42f), new Vector3(4, 2, .1f));
            for (int i = 0; i < 7; ++i) Step(dt);
            var before = officer.transform.position;
            var corner = Step(dt) - start;
            float travel = Vector3.Distance(before, officer.transform.position);
            Assert.That(corner.x, Is.EqualTo(.4f).Within(.001f));
            Assert.That(corner.z, Is.EqualTo(0).Within(.001f));
            Debug.Log($"D2 corner travel={travel:F5} m animation={officer.Speed * dt:F5} m");
            for (int i = 0; i < 240 && officer.GoingToCover; ++i) Step(dt);
            AssertArrived();
        }

        [UnityTest]
        public IEnumerator SealedRouteWaitsWithoutFalseCoverAndRecoversWhenOpened()
        {
            yield return new EnterPlayMode();
            StartEncounter();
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
