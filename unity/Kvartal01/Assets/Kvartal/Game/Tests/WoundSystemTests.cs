using System.Collections.Generic;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.Game.Injuries;
using NUnit.Framework;
using UnityEngine;

namespace Kvartal.Game.Tests
{
    public class WoundSystemTests
    {
        GameObject feet, dog;
        PlayerHealth health;
        WoundSystem wounds;
        List<WoundChange> changes;

        [SetUp]
        public void SetUp()
        {
            feet = new GameObject("Feet");
            dog = new GameObject("Dog");
            health = new PlayerHealth();
            wounds = new WoundSystem(health, feet.transform);
            changes = new List<WoundChange>();
            wounds.Changed += (_, change) => changes.Add(change);
        }

        [TearDown]
        public void TearDown()
        {
            wounds.Dispose();
            UnityEngine.Object.DestroyImmediate(feet);
            UnityEngine.Object.DestroyImmediate(dog);
        }

        [Test]
        public void PlayerUsesAcceptedLossOnlyAndBleedDoesNotRepeatTheHit()
        {
            health.Invulnerable = true;
            health.Damage(20, Vec3.Zero);
            Assert.That(changes, Is.Empty);
            health.Invulnerable = false;
            health.Damage(20, Vec3.Zero);
            var player = wounds.Player;
            double budget = player.RemainingDamage;
            Assert.That(budget, Is.Positive);
            wounds.Tick(0);
            wounds.Tick(double.NaN);
            wounds.Tick(double.PositiveInfinity);
            Assert.That(health.Hp, Is.EqualTo(80));
            wounds.Tick(60);
            wounds.Tick(60);
            Assert.That(health.Hp, Is.EqualTo(80 - budget).Within(1e-7));
            Assert.That(player.HitCount, Is.EqualTo(1));
            CollectionAssert.AreEqual(new[] { WoundChange.Hit, WoundChange.Bleed, WoundChange.Clot }, changes);
        }

        [Test]
        public void TreatmentClotsWithoutHealingAndRevivalClearsStains()
        {
            health.Damage(23, Vec3.Zero);
            Assert.That(wounds.TreatPlayer(), Is.True);
            Assert.That(wounds.TreatPlayer(), Is.False);
            wounds.Tick(60);
            Assert.That(health.Hp, Is.EqualTo(77));
            Assert.That(wounds.Player.Stain01, Is.Positive);
            health.Damage(200, Vec3.Zero);
            Assert.That(wounds.Player.LastLoss, Is.EqualTo(77));
            Assert.That(wounds.Player.RemainingDamage, Is.Zero);
            Assert.That(changes.FindAll(c => c == WoundChange.Death), Has.Count.EqualTo(1));
            Assert.That(wounds.TreatPlayer(), Is.False);
            health.Revive();
            Assert.That(wounds.Player.Stain01, Is.Zero);
            Assert.That(wounds.Player.IsAlive, Is.True);
            Assert.That(wounds.Player.HitCount, Is.Zero);
            health.Damage(10, Vec3.Zero);
            Assert.That(wounds.Player.IsBleeding, Is.True);
        }

        [Test]
        public void LethalBleedingStopsTheSessionAndDoesNotApplyAgain()
        {
            double animalLoss = 0;
            var target = wounds.RegisterAnimal(dog.transform, () => true, loss => animalLoss += loss);
            target.Hit(20, Vector3.zero, "leg");
            health.Damage(99.9, Vec3.Zero);
            wounds.Tick(60);
            wounds.Tick(60);
            Assert.That(health.IsDowned, Is.True);
            Assert.That(animalLoss, Is.Zero);
            Assert.That(changes.FindAll(c => c == WoundChange.Death), Has.Count.EqualTo(1));
            wounds.ResetAll();
            health.Revive();
            wounds.Tick(60);
            Assert.That(target.Stain01, Is.Zero);
            Assert.That(animalLoss, Is.Zero);
        }

        [Test]
        public void SuspendedReceiversKeepPendingPulsesWithoutNewHits()
        {
            bool ready = true;
            double loss = 0;
            var target = wounds.RegisterAnimal(dog.transform, () => true, amount => loss += amount, () => ready);
            target.Hit(20, Vector3.up, "torso");
            health.Damage(20, Vec3.Zero);
            wounds.Tick(.75);
            float stain = target.Stain01;
            ready = false;
            health.Invulnerable = true;
            wounds.LegacyBloodIntensity = .5f;
            wounds.Tick(10);
            wounds.LegacyBloodIntensity = 0f;
            Assert.That(target.SecondsLeft, Is.EqualTo(7.25));
            Assert.That(target.Stain01, Is.EqualTo(stain));
            Assert.That(wounds.Player.SecondsLeft, Is.EqualTo(7.25));
            Assert.That(changes.Count, Is.EqualTo(2));
            ready = true;
            health.Invulnerable = false;
            wounds.Tick(.25);
            Assert.That(loss, Is.EqualTo(.5));
            Assert.That(health.Hp, Is.EqualTo(79.5));
            Assert.That(target.HitCount, Is.EqualTo(1));
            Assert.That(wounds.Player.HitCount, Is.EqualTo(1));
        }

        [Test]
        public void AnimalReentryAndFatalDamageRespectLifeBoundaries()
        {
            int count = 0;
            bool alive = true;
            WoundTarget target = null;
            target = wounds.RegisterAnimal(dog.transform, () => alive, loss =>
            {
                count++;
                target.Hit(loss, Vector3.zero, null);
                wounds.Tick(10);
                alive = false;
            });
            target.Hit(double.NaN, Vector3.zero, "leg");
            target.Hit(28, Vector3.up, "torso");
            dog.SetActive(false);
            wounds.Tick(60);
            Assert.That(count, Is.Zero);
            dog.SetActive(true);
            wounds.Tick(60);
            wounds.Tick(60);
            Assert.That(count, Is.EqualTo(1));
            Assert.That(target.HitCount, Is.EqualTo(1));
            Assert.That(target.Zone, Is.EqualTo("torso"));
            Assert.That(target.Point, Is.EqualTo(Vector3.up));
            Assert.That(target.IsBleeding, Is.False);
            Assert.That(changes[changes.Count - 1], Is.EqualTo(WoundChange.Death));
            alive = true;
            target.Reset();
            target.Hit(15, Vector3.up, "arm");
            Assert.That(target.HitCount, Is.EqualTo(1));
            target.Dispose();
            wounds.Tick(60);
            Assert.That(count, Is.EqualTo(1));
        }

#if UNITY_EDITOR
        [Test]
        public void InactiveSchoolRigBindsOnceAndUsesMitigatedLoss()
        {
            var prefab = Resources.Load<GameObject>("D2Officer");
            Assert.That(prefab, Is.Not.Null);
            var body = UnityEngine.Object.Instantiate(prefab, dog.transform);
            var actor = body.GetComponent<Kvartal.DemoReactions.SwatActor>();
            actor.Initialize();
            try
            {
                actor.AlertOnSight = false;
                body.SetActive(false);
                wounds.BindAdults(dog.transform);
                wounds.BindAdults(dog.transform);
                wounds.LegacyBloodIntensity = .5f;
                Assert.That(actor.Body.BloodIntensity, Is.EqualTo(.5f));
                wounds.LegacyBloodVisible = false;
                Assert.That(actor.Body.BloodIntensity, Is.Zero);
                Assert.That(actor.Body.BloodVisible, Is.False);
                body.SetActive(true);
                actor.ResetActor();
                WoundTarget adult = null;
                wounds.Changed += (target, change) =>
                {
                    if (change == WoundChange.Hit) adult = target;
                };
                actor.TakeDamage(new DamageInfo(20, DamageKind.Collision, zone: "torso"));
                Assert.That(adult.Kind, Is.EqualTo(WoundKind.Adult));
                Assert.That(adult.LastLoss, Is.EqualTo(15));
                double expected = actor.Hp - adult.RemainingDamage;
                wounds.Tick(60);
                Assert.That(actor.Hp, Is.EqualTo(expected).Within(1e-7));
                Assert.That(changes.FindAll(c => c == WoundChange.Hit), Has.Count.EqualTo(1));
                actor.ResetActor();
                Assert.That(adult.Stain01, Is.Zero);
                wounds.LegacyBloodVisible = true;
                Assert.That(actor.Body.BloodVisible, Is.True);
                Assert.That(actor.Body.BloodIntensity, Is.EqualTo(1f));
            }
            finally
            {
                wounds.Dispose();
                actor.Body.Dispose();
                UnityEngine.Object.DestroyImmediate(body);
            }
        }
#endif

        [Test]
        public void ResetInsideDamageCallbackCancelsTheOldLifeAndDisposeUnsubscribes()
        {
            var animal = wounds.RegisterAnimal(dog.transform, () => true, _ => wounds.ResetAll());
            animal.Hit(25, Vector3.zero, "leg");
            wounds.Tick(60);
            Assert.That(changes.Contains(WoundChange.Bleed), Is.False);
            Assert.That(animal.IsBleeding, Is.False);
            wounds.Dispose();
            changes.Clear();
            health.Revive();
            health.Damage(25, Vec3.Zero);
            wounds.Tick(60);
            Assert.That(changes, Is.Empty);
            Assert.That(health.Hp, Is.EqualTo(75));
        }
    }
}
