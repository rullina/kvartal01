using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.Game.Injuries;
using Kvartal.Game.PredatorArt;
using Kvartal.Game.PredatorDamage;
using Kvartal.Game.Predators;
using NUnit.Framework;
using UnityEngine;

namespace Kvartal.Game.Tests
{
    public sealed class PredatorContactTests
    {
        GameObject scene;

        Transform Place(string name, Vector3 local)
        {
            var node = new GameObject(name).transform;
            node.SetParent(scene.transform, false);
            node.localPosition = local;
            return node;
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(scene);

        [TestCase(false, 16)]
        [TestCase(true, 24)]
        public void CommittedLungeReachesRealJawAndIssuesOneWound(bool wolf, int loss)
        {
            scene = new GameObject("Predator reach");
            scene.transform.position = new Vector3(360, 300, 360);
            var floor = Place("Ground", Vector3.down * .1f);
            floor.gameObject.AddComponent<BoxCollider>().size = new Vector3(6, .2f, 18);
            var feet = Place("Player", Vector3.forward * 5);
            feet.gameObject.layer = CollisionLayers.ToUnityLayer(CollisionLayers.Player);
            var walker = feet.gameObject.AddComponent<CharacterController>();
            walker.center = Vector3.up * .87f;
            walker.height = 1.74f;
            walker.radius = .29f;
            var player = new PlayerHealth { Position = UnityAxes.ToCore(feet.position) };
            using var wounds = new WoundSystem(player, feet);
            var root = Place("Adult", Vector3.zero);
            var motor = new PredatorMotor(root, feet, wolf);
            var brain = new PredatorBrain(wolf);
            var art = PredatorVisual.Create(root, wolf);
            var victim = PredatorHealth.Install(root, wolf, art.Body, art.Head, feet, player);
            victim.BindWounds(wounds);
            Physics.SyncTransforms();

            const float dt = 1f / 60;
            Vector3 home = root.position;
            int attempts = 0;
            bool warned = false;
            for (int i = 0; i < 150; i++)
            {
                Vector3 p = root.position;
                bool sees = motor.Clear(p + Vector3.up * .6f, feet.position + Vector3.up);
                brain.Tick(dt, p.x, p.z, home.x, home.z, sees, feet.position.x, feet.position.z, false, 0, 0);
                bool warning = brain.Phase == PredatorPhase.Warn;
                bool lunge = brain.Phase == PredatorPhase.Lunge;
                warned |= warning;
                if (brain.Speed > 0 || warning)
                    motor.Move(new Vector3(brain.GoalX, p.y, brain.GoalZ), brain.Speed, dt, lunge);
                art.Pose((root.position - p).magnitude / dt, warning, lunge, 0, false, dt);
                if (!brain.TryBite) continue;
                attempts++;
                Assert.IsTrue(warned && lunge && sees);
                Assert.IsTrue(victim.TryBite(art.Jaw.position, true));
            }
            Assert.AreEqual(1, attempts);
            Assert.AreEqual(100 - loss, player.Hp);
            Assert.AreEqual(1, wounds.Player.HitCount);
        }
    }
}
