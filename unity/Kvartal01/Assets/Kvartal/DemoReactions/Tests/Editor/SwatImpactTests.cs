using Kvartal.Contracts;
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
            Assert.IsTrue(Body.Staggered && Body.NeedsPose && !Body.Down);
            Assert.That(Body.AimFactor, Is.EqualTo(.6f).Within(.001f));
            Body.Tick(.36f);
            Assert.AreEqual(1f, Body.AimFactor);
            hit.Damage = 50;
            Assert.IsTrue(torso.BulletHit(hit));
            Assert.IsTrue(actor.IsAlive && Body.Down);
            Assert.AreEqual(0f, Body.AimFactor);
            Assert.AreEqual(14, Body.DynamicCount);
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
