using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using NUnit.Framework;
using Kvartal.Game.Injuries;
using UnityEngine;

namespace Kvartal.Game.PredatorDamage.Tests
{
    public class PredatorLifeTests
    {
        [Test]
        public void WoundTickCanKillWithoutStartingAnotherImpactAndResetClearsPendingLoss()
        {
            var life = new PredatorLife(false);
            var root = new GameObject("Animal");
            var feet = new GameObject("Player");
            try
            {
                using var wounds = new WoundSystem(new PlayerHealth(), feet.transform);
                var target = wounds.RegisterAnimal(root.transform, () => !life.IsDead, loss => life.Lose(loss));
                int hits = 0, deaths = 0;
                wounds.Changed += (_, change) =>
                {
                    if (change == WoundChange.Hit) ++hits;
                    if (change == WoundChange.Death) ++deaths;
                };
                target.Hit(life.Lose(64), Vector3.up, "torso");
                wounds.Tick(0);
                Assert.AreEqual(1, life.Hp);
                wounds.Tick(8);
                Assert.IsTrue(life.IsDead);
                Assert.AreEqual(1, hits);
                Assert.AreEqual(1, deaths);
                life.Reset();
                target.Reset();
                target.Hit(life.Lose(12), Vector3.up, "torso");
                life.Reset();
                target.Reset();
                wounds.Tick(10);
                Assert.AreEqual(65, life.Hp);
                Assert.AreEqual(0, target.HitCount);
                Assert.AreEqual(0, target.Stain01);
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(feet);
            }
        }
        [Test]
        public void SingleWeaponDispatchClampsLethalLossAndResetClearsDeath()
        {
            var life = new PredatorLife(true);
            foreach (string source in new[] { "rifle", "knife", "arrow", "bolt" })
            {
                var hit = new BulletHitInfo { Damage = 20, Source = source };
                Assert.AreEqual(20, life.Weapon(hit, "torso"));
                Assert.IsTrue(hit.IsTarget);
                Assert.IsFalse(hit.Killed);
                Assert.AreEqual(0, life.Weapon(hit, "head"));
                Assert.AreEqual("torso", hit.Zone);
            }
            var final = new BulletHitInfo { Damage = 6 };
            Assert.AreEqual(10, life.Weapon(final, "head"));
            Assert.IsTrue(final.Killed);
            Assert.IsTrue(life.IsDead);
            Assert.AreEqual(0, life.Hp);
            Assert.AreEqual(0, life.Lose(1));
            var late = new BulletHitInfo { Damage = 10 };
            Assert.AreEqual(0, life.Weapon(late, "torso"));
            Assert.IsFalse(late.IsTarget);
            life.Reset();
            Assert.AreEqual(90, life.Hp);
            Assert.IsFalse(life.IsDead);
        }

        [Test]
        public void InvalidLossDoesNotCorruptHealthOrAwardMarkers()
        {
            var life = new PredatorLife(false);
            foreach (double amount in new[] { 0, -2, double.NaN, double.PositiveInfinity })
            {
                var hit = new BulletHitInfo { Damage = amount };
                Assert.AreEqual(0, life.Weapon(hit, "torso"));
                Assert.IsFalse(hit.IsTarget);
            }
            Assert.AreEqual(65, life.Hp);
        }

        [Test]
        public void OneImpactPerCarUntilSeparationEvenWithMultipleShapes()
        {
            var life = new PredatorLife(true);
            var car = new object();
            foreach (double speed in new[] { -8, 0, 2, double.NaN })
                Assert.AreEqual(0, life.CarDamage(car, 0, speed));
            Assert.AreEqual(36, life.CarDamage(car, 0, 5));
            for (int i = 0; i < 100; ++i)
                Assert.AreEqual(0, life.CarDamage(car, i * .02, 6));
            Assert.AreEqual(24, life.CarDamage(new object(), 2, 4));
            Assert.AreEqual(12, life.CarDamage(car, 2.5, 3));
            life.Reset();
            Assert.AreEqual(12, life.CarDamage(car, 2.5, 3));
        }

        [Test]
        public void ImmuneHiddenAndDeadTargetsDoNotConsumeBites()
        {
            var life = new PredatorLife(false);
            var player = new PlayerHealth { Invulnerable = true };
            var origin = new Vec3(0, 0, -2);
            int count = 0;
            player.Damaged += _ => ++count;
            Assert.IsFalse(life.TryBite(player, origin, 0, true));
            player.Invulnerable = false;
            Assert.IsFalse(life.TryBite(player, origin, 0, false));
            Assert.AreEqual(0, count);
            Assert.IsTrue(life.TryBite(player, origin, 0, true));
            Assert.AreEqual(84, player.Hp);
            Assert.AreEqual(-1, player.HitDirection.Z);
            Assert.IsFalse(life.TryBite(player, origin, 1.59, true));
            Assert.IsTrue(life.TryBite(player, origin, 1.6, true));
            Assert.AreEqual(2, count);
            life.Lose(100);
            Assert.IsFalse(life.TryBite(player, origin, 5, true));
            life.Reset();
            Assert.IsTrue(life.TryBite(player, origin, 1.6, true));
            player.Damage(100, origin);
            Assert.IsFalse(life.TryBite(player, origin, 10, true));
            player.Revive();
            Assert.IsTrue(life.TryBite(player, origin, 10, true));
        }
    }
}
