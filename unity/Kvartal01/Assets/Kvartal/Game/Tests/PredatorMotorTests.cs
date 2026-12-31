using Kvartal.Game.Predators;
using NUnit.Framework;
using UnityEngine;

namespace Kvartal.Game.Tests
{
    public sealed class PredatorMotorTests
    {
        Transform scene, animal, player;
        PredatorMotor motor;
        Vector3 Origin => scene.position;

        Transform Child(string name, Vector3 local)
        {
            var child = new GameObject(name).transform;
            child.SetParent(scene, false);
            child.localPosition = local;
            return child;
        }

        BoxCollider Box(Vector3 center, Vector3 size, int layer)
        {
            var box = Child("Box", center).gameObject.AddComponent<BoxCollider>();
            box.gameObject.layer = layer;
            box.size = size;
            Physics.SyncTransforms();
            return box;
        }

        [SetUp]
        public void Setup()
        {
            scene = new GameObject("Motor tests").transform;
            scene.position = new Vector3(500, 50, 500);
            animal = Child("Animal", Vector3.zero);
            player = Child("Player", Vector3.forward * 6);
            Box(Vector3.down * .1f, new Vector3(16, .2f, 16), 8);
            motor = new PredatorMotor(animal, player, false);
        }

        [TearDown]
        public void Cleanup() => Object.DestroyImmediate(scene.gameObject);

        [TestCase(8)]
        [TestCase(10)]
        [TestCase(0)]
        public void SolidCoverBlocksSpawnSightAndLungeButAllowsDetour(int layer)
        {
            var cover = Box(new Vector3(0, .5f, .7f), new Vector3(2, 1, .05f), layer);
            Vector3 eye = Origin + Vector3.up * .6f;
            Assert.IsFalse(motor.Clear(eye, eye + Vector3.forward * 2));
            Assert.IsFalse(motor.Clear(cover.transform.position, eye));
            Assert.IsFalse(motor.TryGround(Origin + Vector3.forward * .7f, out _));
            motor.Move(player.position, 9, .1f, true);
            Assert.AreEqual(Origin, animal.position);
            for (int i = 0; i < 120; i++)
            {
                motor.Move(player.position, 4, .02f, false);
                if (Vector3.Distance(player.position, animal.position) < 1f) break;
            }
            Assert.Less(Vector3.Distance(player.position, animal.position), 1f);
        }

        [TestCase(false, .9f)]
        [TestCase(true, 1f)]
        public void WarningTurnsInPlaceAndLungeStopsAtContact(bool wolf, float distance)
        {
            motor = new PredatorMotor(animal, player, wolf);
            player.localPosition = Vector3.right * 2;
            motor.Move(player.position, 0, 0, false);
            Assert.AreEqual(Vector3.forward, animal.forward);
            for (int i = 0; i < 4; i++) motor.Move(player.position, 0, .1f, false);
            Assert.AreEqual(Origin, animal.position);
            Assert.Greater(animal.forward.x, .99f);
            for (int i = 0; i < 4; i++) motor.Move(player.position, 9, .1f, true);
            Assert.AreEqual(distance, Vector3.Distance(player.position, animal.position), .001f);
        }

        [Test]
        public void NoGroundBeyondEdgeOrUnderVehicle()
        {
            animal.localPosition = Vector3.forward * 7.9f;
            Vector3 before = animal.position;
            Vector3 goal = Origin + Vector3.forward * 9;
            Box(Vector3.forward * 9 - Vector3.up * .1f, new Vector3(1, .2f, 1), 10);
            Assert.IsFalse(motor.TryGround(goal, out _));
            motor.Move(goal, 9, .1f, true);
            Assert.AreEqual(before, animal.position);
        }
    }
}
