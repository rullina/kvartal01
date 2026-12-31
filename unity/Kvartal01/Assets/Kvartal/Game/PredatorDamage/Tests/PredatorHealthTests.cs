using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.Game.Injuries;
using NUnit.Framework;
using UnityEngine;

namespace Kvartal.Game.PredatorDamage.Tests
{
    public sealed class PredatorHealthTests
    {
        GameObject scene;
        PlayerHealth player;
        WoundSystem wounds;
        PredatorHealth animal;
        Transform feet;

        Transform Place(string label, Transform parent, Vector3 position)
        {
            var item = new GameObject(label).transform;
            item.SetParent(parent, false);
            item.localPosition = position;
            return item;
        }

        [SetUp]
        public void SetUp()
        {
            scene = new GameObject("Animal contact fixture");
            scene.transform.position = new Vector3(200, 200, 200);
            feet = Place("Player", scene.transform, Vector3.forward);
            feet.gameObject.layer = CollisionLayers.ToUnityLayer(CollisionLayers.Player);
            var walker = feet.gameObject.AddComponent<CharacterController>();
            walker.center = Vector3.up * .87f;
            walker.height = 1.74f;
            walker.radius = .29f;
            player = new PlayerHealth { Position = UnityAxes.ToCore(feet.position) };
            wounds = new WoundSystem(player, feet);
            var root = Place("Wolf", scene.transform, Vector3.zero);
            var body = Place("Body", root, Vector3.up * .59f);
            var head = Place("Head", root, new Vector3(0, .78f, .54f));
            animal = PredatorHealth.Install(root, true, body, head, feet, player);
            animal.BindWounds(wounds);
            Physics.SyncTransforms();
        }

        [TearDown]
        public void TearDown()
        {
            try { wounds?.Dispose(); }
            finally { Object.DestroyImmediate(scene); }
        }

        [Test]
        public void SharedDispatchReportsOneWoundAndStopsAfterDeath()
        {
            var simulation = new BulletSimulator();
            var collider = animal.Head.GetComponentInChildren<CapsuleCollider>();
            Assert.IsTrue(collider.isTrigger);
            var contact = new UnityBulletCollider(collider);
            var point = UnityAxes.ToCore(animal.Head.position);
            var ray = new RayHit(point, Vec3.Zero, contact, 0);
            int hits = 0, stains = 0;
            PredatorImpact impact = default;
            animal.Hit += value => { impact = value; hits++; };
            wounds.Changed += (target, change) =>
            {
                if (change == WoundChange.Hit && target.Root == animal.transform) ++stains;
            };
            simulation.Impact(ray, new Vec3(0, 0, -20), 20, "arrow");
            Assert.AreEqual(50, animal.Hp);
            Assert.AreEqual("arrow", impact.Damage.Source);
            Assert.AreEqual(animal.Head, impact.Anchor);
            Assert.AreEqual(Vector3.forward, impact.Direction);
            Assert.AreEqual(animal.Head.position, impact.Point);
            wounds.Tick(1);
            Assert.Less(animal.Hp, 50);
            Assert.AreEqual(1, hits);
            Assert.AreEqual(1, stains);
            double remaining = animal.Hp;
            simulation.Impact(ray, new Vec3(0, 0, -50), 65, "bolt");
            Assert.IsTrue(impact.Killed);
            Assert.AreEqual(remaining, impact.Damage.Amount);
            Assert.IsFalse(collider.enabled);
            animal.TakeDamage(new DamageInfo(12, DamageKind.Collision));
            Assert.AreEqual(2, hits);
            Assert.AreEqual(2, stains);
            animal.ResetLife();
            wounds.Tick(9);
            Assert.IsTrue(collider.enabled);
            Assert.AreEqual(90, animal.Hp);
        }

        [Test]
        public void ContactRequiresVisibilityReachAndEligibility()
        {
            Vector3 jaw = animal.Head.position + Vector3.forward * .22f;
            Assert.IsFalse(animal.TryBite(jaw, false));
            Assert.IsFalse(animal.TryBite(jaw + Vector3.up * 2, true));
            var wall = Place("Wall", scene.transform, new Vector3(0, .7f, .5f));
            wall.gameObject.layer = CollisionLayers.ToUnityLayer(CollisionLayers.World);
            wall.gameObject.AddComponent<BoxCollider>().size = new Vector3(1, 2, .06f);
            Physics.SyncTransforms();
            Assert.IsFalse(animal.TryBite(jaw, true));
            wall.gameObject.SetActive(false);
            animal.Active = false;
            Assert.IsFalse(animal.TryBite(jaw, true));
            animal.TakeDamage(new DamageInfo(10));
            Assert.AreEqual(90, animal.Hp);
            animal.Active = true;
            player.Invulnerable = true;
            Assert.IsFalse(animal.TryBite(jaw, true));
            player.Invulnerable = false;
            Assert.IsTrue(animal.TryBite(jaw, true));
            Assert.IsFalse(animal.TryBite(jaw, true));
            Assert.AreEqual(76, player.Hp);
            animal.ResetLife();
            Assert.IsTrue(animal.TryBite(jaw, true));
        }
    }
}
