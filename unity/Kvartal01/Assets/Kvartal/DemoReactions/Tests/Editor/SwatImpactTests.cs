using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using NUnit.Framework;
using UnityEngine;

namespace Kvartal.DemoReactions.Tests
{
    public sealed class SwatImpactTests
    {
        SwatActor actor;
        SwatBody Body => actor.Body;
        Vector3 Chest => actor.Rig.Bone("Bip01 Spine2").position;

        [SetUp]
        public void Spawn()
        {
            var prefab = Resources.Load<GameObject>("D2Officer");
            actor = Object.Instantiate(prefab, new Vector3(117, 8, -203), Quaternion.identity)
                .GetComponent<SwatActor>();
            actor.Initialize();
        }

        [TearDown]
        public void Remove()
        {
            if (!actor) return;
            Body?.Dispose();
            Object.DestroyImmediate(actor.gameObject);
        }

        [Test]
        public void LocalHitPenalizesAimWithoutCollapseThenHeavyHitDrops()
        {
            var torso = System.Array.Find(actor.GetComponentsInChildren<SwatSegment>(), s => s.Zone == "torso");
            var hit = new BulletHitInfo
            {
                Damage = 25, Position = UnityAxes.ToCore(Chest),
                Normal = Vec3.Back, Velocity = Vec3.Forward * 32, Source = "rifle"
            };
            Assert.IsTrue(torso.BulletHit(hit));
            Assert.IsTrue(Body.Reacting && !Body.Staggered && Body.NeedsPose && !Body.Down);
            Assert.That(Body.AimFactor, Is.EqualTo(.76f).Within(.001f));
            Body.Tick(.81f);
            Assert.AreEqual(1f, Body.AimFactor);
            hit.Damage = 50;
            Assert.IsTrue(torso.BulletHit(hit));
            Assert.IsTrue(actor.IsAlive && Body.Down);
            Assert.AreEqual(0f, Body.AimFactor);
            Assert.AreEqual(14, Body.DynamicCount);
        }

        // Integration check with D03. A light hit must perturb the actual second round,
        // not stop decisions, cancel the burst or just move the rendered rifle.
        [Test]
        public void LightHitDuringBurstStillFiresWithDispersion()
        {
            var eye = new GameObject("Target eye").transform;
            eye.position = actor.transform.position + new Vector3(0, 1.59f, 7);
            var sim = new BulletSimulator();
            try
            {
                actor.Bind(actor.transform, actor.transform, eye, sim);
                for (int i = 0; i < 150 && actor.Replies == 0; ++i) actor.Tick(.02f);
                Assert.AreEqual(1, actor.Replies);
                var torso = System.Array.Find(actor.GetComponentsInChildren<SwatSegment>(), s => s.Zone == "torso");
                Assert.IsTrue(torso.BulletHit(new BulletHitInfo
                {
                    Damage = 25, Position = UnityAxes.ToCore(Chest),
                    Normal = Vec3.Forward, Velocity = Vec3.Back * 32, Source = "rifle"
                }));
                for (int i = 0; i < 12 && actor.Replies == 1; ++i) actor.Tick(.02f);
                Assert.AreEqual(2, actor.Replies);
                Assert.IsTrue(Body.Reacting && !Body.Staggered && !Body.Down);
                var round = sim.Shots[1];
                var direct = eye.position - Vector3.up * .22f - UnityAxes.ToUnity(round.Pos);
                Assert.Greater(Vector3.Angle(direct, UnityAxes.ToUnity(round.Vel)), .3f);
            }
            finally
            {
                actor.enabled = false;
                actor.ResetActor(); // Release the EditMode listener before destroying the target.
                Object.DestroyImmediate(eye.gameObject);
            }
        }

        [Test]
        public void VehicleContactTransfersMomentumWithoutAnotherDamageOrMark()
        {
            Body.ApplyVehicleImpulse(Chest, Vector3.zero);
            Body.ApplyVehicleImpulse(Chest, Vector3.right * float.NaN);
            Assert.AreEqual(1f, Body.AimFactor);
            actor.TakeDamage(new DamageInfo(12, DamageKind.Collision, source: "vehicle"));
            double hp = actor.Hp;
            Body.ApplyVehicleImpulse(Chest, Vector3.right * 60);
            Assert.That(Body.AimFactor, Is.InRange(.01f, .99f));
            Assert.IsFalse(Body.Down);
            Body.ApplyVehicleImpulse(Chest, Vector3.right * 120);
            Assert.IsTrue(Body.Down);
            Assert.AreEqual(hp, actor.Hp);
            Assert.Zero(Body.HitCount + Body.MarkCount);
            Vector3 force = Vector3.zero;
            foreach (var part in actor.GetComponentsInChildren<Rigidbody>())
                force += part.GetAccumulatedForce(.02f);
            Assert.That((force * .02f - Vector3.right * 120).magnitude, Is.LessThan(.1f));
            actor.ResetActor();
            Assert.IsFalse(Body.Down || Body.Rising || Body.Staggered);
            Assert.AreEqual(1f, Body.AimFactor);
            Assert.Zero(Body.DynamicCount);
        }

        [TestCase(8, false)]
        [TestCase(9, true)]
        [TestCase(10, false)]
        [TestCase(11, true)]
        public void StumbleBracesInsteadOfCrossingObstacle(int layer, bool trigger)
        {
            var origin = actor.transform.position;
            var floor = new GameObject("Floor") { layer = 8 };
            var wall = new GameObject("Blocker") { layer = layer };
            try
            {
                floor.transform.position = origin - Vector3.up * .05f;
                floor.AddComponent<BoxCollider>().size = new Vector3(4, .10f, 4);
                wall.transform.position = origin + Vector3.up + Vector3.right * .41f;
                var shape = wall.AddComponent<BoxCollider>();
                shape.size = new Vector3(.01f, 2, 2);
                shape.isTrigger = trigger;
                Body.ApplyVehicleImpulse(Chest, Vector3.right * 60);
                Assert.IsTrue(Body.Staggered);
                Body.Tick(.02f);
                Assert.AreEqual(origin, actor.transform.position);
                Assert.Zero(Body.StepSpeed);
                Assert.IsTrue(Body.Staggered && !Body.Down);

                wall.SetActive(false);
                actor.ResetActor();
                Body.ApplyVehicleImpulse(Chest, Vector3.right * 60);
                Body.Tick(.02f);
                Assert.That(actor.transform.position.x - origin.x, Is.InRange(.005f, .05f));
            }
            finally
            {
                Object.DestroyImmediate(floor);
                Object.DestroyImmediate(wall);
            }
        }

        [Test]
        public void FatalHandoffRetainsTheCurrentBonePose()
        {
            var root = actor.transform.position;
            var pelvis = actor.Rig.Bone("Bip01 Pelvis");
            var part = actor.transform.Find("D2 Bip01 Pelvis").GetComponent<Rigidbody>();
            // Present a more recent pose than the kinematic sample. Death can arrive
            // between animation and the next body update.
            pelvis.position += Vector3.right * .18f + Vector3.up * .04f;
            var before = pelvis.position;
            Assert.That(Vector3.Distance(before,part.position), Is.GreaterThan(.15f));
            actor.TakeDamage(new DamageInfo(350, DamageKind.Collision, source: "vehicle"));
            Assert.IsFalse(actor.IsAlive);
            Body.Tick(.016f); // No physics step. A displacement here is a handoff discontinuity.
            Assert.That(Vector3.Distance(pelvis.position,before), Is.LessThan(.001f));
            Assert.That(Vector3.Distance(part.position,before), Is.LessThan(.001f));
            Assert.AreEqual(root, actor.transform.position);
            Assert.AreEqual(14, Body.DynamicCount);
        }

        [Test]
        public void LethalCollisionNeverStartsRecovery()
        {
            actor.TakeDamage(new DamageInfo(350, DamageKind.Collision, source: "vehicle"));
            Body.ApplyVehicleImpulse(Chest, Vector3.forward * 220);
            Body.Tick(8);
            Assert.IsTrue(!actor.IsAlive && Body.Down && !Body.Rising);
            Assert.Zero(Body.AimFactor);
            Assert.Zero(Body.HitCount + Body.MarkCount);
        }
    }
}
