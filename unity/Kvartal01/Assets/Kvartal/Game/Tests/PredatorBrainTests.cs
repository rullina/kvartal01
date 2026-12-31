using Kvartal.Game.Predators;
using NUnit.Framework;

namespace Kvartal.Game.Tests
{
    public class PredatorBrainTests
    {
        static void See(PredatorBrain brain, float playerX = .8f, float dt = .05f) =>
            brain.Tick(dt, 0, 0, 0, 0, true, playerX, 0, false, 0, 0);

        static PredatorBrain WindUp(bool wolf, float distance)
        {
            var brain = new PredatorBrain(wolf);
            See(brain, distance);
            Assert.AreEqual(PredatorPhase.Warn, brain.Phase);
            Assert.Zero(brain.Speed);
            int ticks = 0;
            while (brain.Phase == PredatorPhase.Warn && ticks < 20)
            {
                Assert.IsFalse(brain.TryBite);
                See(brain, distance);
                ticks++;
            }
            Assert.AreEqual(PredatorPhase.Lunge, brain.Phase);
            Assert.That(ticks * .05f, Is.InRange(wolf ? .55f : .7f, wolf ? .61f : .76f));
            Assert.IsFalse(brain.TryBite);
            return brain;
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RequiresWarningAndLungeBeforeOneBiteThenStops(bool wolf)
        {
            var brain = WindUp(wolf, .8f);
            See(brain);
            Assert.IsFalse(brain.TryBite);
            See(brain);
            Assert.IsTrue(brain.TryBite);
            Assert.Zero(brain.Speed);
            See(brain, dt: 0f);
            Assert.IsFalse(brain.TryBite);
            for (int i = 0; i < (wolf ? 40 : 32); i++)
            {
                See(brain);
                Assert.AreEqual(PredatorPhase.Recover, brain.Phase);
                Assert.Zero(brain.Speed);
                Assert.IsFalse(brain.TryBite);
            }
            See(brain, dt: .1f);
            Assert.AreEqual(PredatorPhase.Warn, brain.Phase);
        }

        [TestCase(false, .96f)]
        [TestCase(true, 1.10f)]
        public void BiteNeedsActualContactAtCurrentPosition(bool wolf, float reach)
        {
            var brain = WindUp(wolf, 2f);
            Assert.AreEqual(reach, brain.ContactRange);
            See(brain, reach + .01f, .1f);
            Assert.IsFalse(brain.TryBite);
            brain.Tick(.05f, 1.2f, 0, 0, 0, true, 2f, 0, false, 0, 0);
            Assert.IsTrue(brain.TryBite);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void DodgeKeepsLungeLockedAndBlockedSightCancelsBite(bool wolf)
        {
            var brain = WindUp(wolf, 2f);
            brain.Tick(.1f, 0, 0, 0, 0, true, 0, 2, false, 0, 0);
            Assert.AreEqual(2f, brain.GoalX);
            Assert.Zero(brain.GoalZ);
            Assert.IsFalse(brain.TryBite);
            brain.Tick(.05f, 0, 0, 0, 0, false, .5f, 0, false, 0, 0);
            Assert.AreEqual(PredatorPhase.Recover, brain.Phase);
            Assert.IsFalse(brain.TryBite);
            See(brain);
            Assert.IsFalse(brain.TryBite);
        }

        [Test]
        public void SearchUsesLatestEvidenceThenReturnsHome()
        {
            var brain = new PredatorBrain(false);
            See(brain, 8f);
            Assert.AreEqual(PredatorPhase.Chase, brain.Phase);
            brain.Tick(.1f, 2, 0, 0, 0, false, 4, 5, false, 0, 0);
            Assert.AreEqual(PredatorPhase.Investigate, brain.Phase);
            Assert.AreEqual(8f, brain.GoalX);
            Assert.Zero(brain.GoalZ);
            brain.Tick(.1f, 2, 0, 0, 0, false, 6, 7, true, 2, 3);
            Assert.AreEqual(2f, brain.GoalX);
            Assert.AreEqual(3f, brain.GoalZ);
            brain.Tick(.1f, 2, 3, 0, 0, false, 8, 9, false, 0, 0);
            Assert.Zero(brain.Speed);
            for (int i = 0; i < 51; i++)
                brain.Tick(.1f, 2, 3, 0, 0, false, 2, 3, false, 0, 0);
            Assert.AreEqual(PredatorPhase.Return, brain.Phase);
            Assert.Zero(brain.GoalX);
            Assert.Zero(brain.GoalZ);
        }

        [TestCase(false, 24f)]
        [TestCase(true, 32f)]
        public void LeashAndResetDiscardDanger(bool wolf, float radius)
        {
            var brain = WindUp(wolf, .8f);
            brain.Reset();
            brain.Tick(.1f, 9, 7, 9, 7, true, 10 + radius, 7, true, 9, 8 + radius);
            Assert.AreEqual(PredatorPhase.Idle, brain.Phase);
            Assert.AreEqual(9f, brain.GoalX);
            Assert.AreEqual(7f, brain.GoalZ);
            See(brain);
            Assert.AreEqual(PredatorPhase.Warn, brain.Phase);
            brain.Tick(.1f, radius + 1, 0, 0, 0, true, radius, 0, true, radius, 0);
            Assert.AreEqual(PredatorPhase.Return, brain.Phase);
            Assert.IsFalse(brain.TryBite);
        }
    }
}
