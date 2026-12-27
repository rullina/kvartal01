using System.Collections;
using System.Reflection;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.DemoPistol;
using Kvartal.DemoRange;
using Kvartal.DemoReactions;
using Kvartal.Vehicles.Pilot;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Kvartal.DemoVehicle.Tests
{
    public sealed class CourtyardReceiverTests
    {
        const float Delta = 1f / 60f;
        const BindingFlags Lifecycle = BindingFlags.Instance | BindingFlags.NonPublic;
        static readonly Vector3 Origin = new Vector3(7040f, 50f, 7000f);

        GameObject fixture;
        NivaPilot pilot;
        PilotWalker movement;
        CharacterController walker;
        CourtyardRange range;
        CapsuleCollider hitbox;
        PlayerHealth health;
        D1Target witness;
        D1Session session;
        BulletSimulator simulation;

        [UnityTest]
        public IEnumerator ShotsReachTheWitnessAboveTheActualStance()
        {
            yield return new EnterPlayMode();
            Build();

            Assert.That(walker.height, Is.EqualTo(1.74f).Within(.001f));
            var standing = Shoot(1.40f);
            Assert.That(health.HitDirection.Z, Is.GreaterThan(.99f), "source behind in core axes");
            var ownShot = Shoot(1.40f, "yarik");
            Assert.That(health.HitDirection, Is.EqualTo(Vec3.Zero), "own shot has no damage arrow");

            // Measure both sides of a partial transition. The ray stays at 1.40 m.
            Step(1, crouch: true);
            Assert.That(walker.height, Is.InRange(1.40f, 1.74f));
            var beginning = Shoot(1.40f);
            Step(12, crouch: true);
            Assert.That(walker.height, Is.InRange(1.16f, 1.40f));
            var during = Shoot(1.40f);

            Step(70, crouch: true);
            Assert.That(walker.height, Is.EqualTo(1.16f).Within(.001f));
            var crouchHigh = Shoot(1.40f);
            var crouchMid = Shoot(.90f);
            double crouchFraction = health.Crouch;

            // The ceiling blocks the movement cast without crossing the 1.40 m shot.
            var ceiling = Block("Ceiling", new Vector3(0f, 1.6f, 0f), new Vector3(2f, .18f, 2f));
            Physics.SyncTransforms();
            Step(60);
            Assert.That(walker.height, Is.EqualTo(1.16f).Within(.001f));
            var blocked = Shoot(1.40f);
            ceiling.enabled = false;
            Step(60);
            Assert.That(walker.height, Is.EqualTo(1.74f).Within(.001f));

            Step(1, toggleProne: true);
            Step(100);
            Assert.That(walker.height, Is.EqualTo(.62f).Within(.001f));
            var proneHigh = Shoot(1.40f);
            var proneMid = Shoot(.90f);
            var proneLow = Shoot(.30f);
            double proneFraction = health.Prone;

            Assert.That(standing, Is.EqualTo((88d, 100d)), "standing at 1.40 m");
            Assert.That(ownShot, Is.EqualTo((100d, 88d)), "own shot at 1.40 m");
            Assert.That(beginning, Is.EqualTo((88d, 100d)), "early crouch transition at 1.40 m");
            Assert.That(during, Is.EqualTo((100d, 88d)), "later crouch transition at 1.40 m");
            Assert.That(crouchHigh, Is.EqualTo((100d, 88d)), "crouch at 1.40 m");
            Assert.That(crouchMid, Is.EqualTo((88d, 100d)), "crouch at 0.90 m");
            Assert.That(blocked, Is.EqualTo((100d, 88d)), "ceiling blocks standing at 1.40 m");
            Assert.That(proneHigh, Is.EqualTo((100d, 88d)), "prone at 1.40 m");
            Assert.That(proneMid, Is.EqualTo((100d, 88d)), "prone at 0.90 m");
            Assert.That(proneLow, Is.EqualTo((88d, 100d)), "prone at 0.30 m");
            Assert.That(crouchFraction, Is.EqualTo(1d));
            Assert.That(proneFraction, Is.EqualTo(1d));
        }

        [UnityTest]
        public IEnumerator WallBetweenShooterAndPlayerStopsTheShot()
        {
            yield return new EnterPlayMode();
            Build();

            Assert.That(Shoot(1.40f), Is.EqualTo((88d, 100d)), "open line");
            var wall = Block("Wall", new Vector3(0f, 1.5f, -1.5f), new Vector3(3f, 3f, .2f));
            Assert.That(D2Encounter.BulletMask & (1 << wall.gameObject.layer), Is.Not.Zero);
            Assert.That(D2Encounter.BulletMask & (1 << hitbox.gameObject.layer), Is.Not.Zero);
            Assert.That(wall.isTrigger, Is.False);
            Physics.SyncTransforms();
            Assert.That(Shoot(1.40f), Is.EqualTo((100d, 100d)), "wall before the player");
            Assert.That(health.HitDirection, Is.EqualTo(Vec3.Zero), "wall blocks hit feedback too");
            wall.gameObject.layer = CollisionLayers.ToUnityLayer(CollisionLayers.MovementCapsule);
            Assert.That(D2Encounter.BulletMask & (1 << wall.gameObject.layer), Is.Zero);
            Physics.SyncTransforms();
            Assert.That(Shoot(1.40f), Is.EqualTo((88d, 100d)), "movement-only capsule cannot shield player");
            wall.enabled = false;
            Physics.SyncTransforms();
            Assert.That(Shoot(1.40f), Is.EqualTo((88d, 100d)), "wall removed");
        }

        [UnityTest]
        public IEnumerator DenseRayKeepsTheNearestWall()
        {
            yield return new EnterPlayMode();
            Build();
            var world = new UnityBulletWorld { mask = D2Encounter.BulletMask };
            var nearest = Block("Front wall", new Vector3(0, 1, -2), new Vector3(1, 2, .05f));
            for (int i = 0; i < 40; ++i)
                Block("Back wall", new Vector3(0, 1, -1.8f + .1f * i), new Vector3(1, 2, .05f));
            Physics.SyncTransforms();
            var from = UnityAxes.ToCore(Origin + new Vector3(0, 1, -3));
            var to = UnityAxes.ToCore(Origin + new Vector3(0, 1, 4));
            for (int i = 0; i < 2; ++i)
            {
                Assert.That(world.Raycast(from, to, false, out var hit), Is.True);
                Assert.That(((UnityBulletCollider)hit.Collider).Collider, Is.SameAs(nearest));
            }
        }

        [UnityTest]
        public IEnumerator ReceiverIsInactiveWhileSeatedAndStandingAgainAfterExit()
        {
            yield return new EnterPlayMode();
            Build();

            var vehicle = Child("Niva", new Vector3(1.6f, 0f, 0f));
            vehicle.SetActive(false);
            var car = vehicle.AddComponent<NivaPilotCar>();
            var model = new GameObject("Model").transform;
            model.SetParent(vehicle.transform, false);
            foreach (string part in new[] { "WheelFL", "WheelFR", "WheelRL", "WheelRR",
                         "SteeringWheel", "GaugeNeedle1", "GaugeNeedle2" })
                new GameObject(part).transform.SetParent(model, false);
            car.SetModel(model);
            vehicle.SetActive(true);
            vehicle.GetComponent<Rigidbody>().isKinematic = true;

            pilot.Configure(car, walker, fixture.GetComponentInChildren<Camera>());
            movement = (PilotWalker)typeof(NivaPilot).GetProperty("OnFoot", Lifecycle).GetValue(pilot);
            Physics.SyncTransforms();
            Step(70, crouch: true);
            Assert.That(walker.height, Is.EqualTo(1.16f).Within(.001f));
            Call(pilot, "Interact");
            Assert.That(pilot.IsDriving, Is.True);
            Assert.That(Shoot(.30f), Is.EqualTo((100d, 88d)), "seated at the former foot position");
            Assert.That(hitbox.enabled, Is.False);

            Call(pilot, "Interact");
            Assert.That(pilot.IsDriving, Is.False);
            Assert.That(Shoot(1.40f), Is.EqualTo((88d, 100d)), "standing after exit");
            Assert.That((health.Crouch, health.Prone), Is.EqualTo((0d, 0d)));

            walker.transform.position += Vector3.right * .75f;
            Assert.That(Shoot(1.40f), Is.EqualTo((88d, 100d)), "receiver follows feet before the next simulation step");
        }

        [UnityTearDown]
        public IEnumerator LeavePlayMode()
        {
            if (fixture) Object.DestroyImmediate(fixture);
            if (Application.isPlaying) yield return new ExitPlayMode();
        }

        void Build()
        {
            fixture = new GameObject("Courtyard receiver fixture");
            fixture.transform.position = Origin;
            Block("Ground", new Vector3(0f, -.5f, 0f), new Vector3(10f, 1f, 16f));

            int playerLayer = CollisionLayers.ToUnityLayer(CollisionLayers.Player);
            var feet = Child("Feet", Vector3.up * .035f);
            feet.layer = playerLayer;
            walker = feet.AddComponent<CharacterController>();
            walker.minMoveDistance = 0f;
            var view = Child("View", Vector3.zero).AddComponent<Camera>();
            pilot = fixture.AddComponent<NivaPilot>();
            pilot.enabled = false;
            pilot.Configure(null, walker, view);
            movement = (PilotWalker)typeof(NivaPilot).GetProperty("OnFoot", Lifecycle).GetValue(pilot);

            var trigger = new GameObject("Bullet trigger") { layer = playerLayer };
            trigger.transform.SetParent(feet.transform, false);
            hitbox = trigger.AddComponent<CapsuleCollider>();
            hitbox.radius = walker.radius;
            hitbox.height = walker.height;
            hitbox.center = walker.center;
            hitbox.isTrigger = true;
            var receiver = trigger.AddComponent<D2HealthReceiver>();

            var behind = Block("Witness", new Vector3(0f, .9f, 3f), new Vector3(2f, 1.8f, .2f));
            witness = behind.gameObject.AddComponent<D1Target>();

            range = fixture.AddComponent<CourtyardRange>();
            range.enabled = false;
            range.Configure(pilot, fixture.transform, feet.transform, view, hitbox, receiver, null, null);
            simulation = (BulletSimulator)Call(range, "BindBallistics");
            health = receiver.Health;
            session = fixture.GetComponent<D1Session>();
            Physics.SyncTransforms();
            Step(40);
        }

        (double Player, double Witness) Shoot(float height, string source = "police")
        {
            Vector3 feet = walker.transform.position;
            health.Revive();
            witness.ClearMarks();
            Call(range, "FixedUpdate");
            Vector3 origin = new Vector3(feet.x, feet.y + height, feet.z - 3f);
            simulation.Fire(UnityAxes.ToCore(origin), UnityAxes.ToCore(Vector3.forward * 600f), 0, 0, 12, source);
            Call(session, "FixedUpdate");
            Assert.That(simulation.Shots, Is.Empty);
            var result = (health.Hp, (double)witness.Health);
            TestContext.WriteLine(System.FormattableString.Invariant(
                $"source={source} height={height:F2} controller={walker.height:F3} receiver={hitbox.height:F3} player={result.Item1} witness={result.Item2}"));
            return result;
        }

        void Step(int ticks, bool crouch = false, bool toggleProne = false)
        {
            for (int i = 0; i < ticks; i++)
                movement.Step(new NivaPilot.PilotInput(Vector2.zero, Vector2.zero, false, false, false,
                    false, crouch, false, i == 0 && toggleProne), 0f, Delta);
        }

        GameObject Child(string name, Vector3 position)
        {
            var item = new GameObject(name);
            item.transform.SetParent(fixture.transform, false);
            item.transform.localPosition = position;
            return item;
        }

        BoxCollider Block(string name, Vector3 position, Vector3 size)
        {
            var item = Child(name, position);
            item.layer = CollisionLayers.ToUnityLayer(CollisionLayers.World);
            var box = item.AddComponent<BoxCollider>();
            box.size = size;
            return box;
        }

        static object Call(MonoBehaviour behaviour, string method) =>
            behaviour.GetType().GetMethod(method, Lifecycle).Invoke(behaviour, null);
    }
}
