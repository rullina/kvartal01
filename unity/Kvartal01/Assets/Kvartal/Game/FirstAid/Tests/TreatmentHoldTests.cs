using NUnit.Framework;

namespace Kvartal.Game.FirstAid.Tests
{
    public sealed class TreatmentHoldTests
    {
        readonly TreatmentHold hold = new TreatmentHold();

        [SetUp]
        public void Reset() => hold.Cancel();

        [Test]
        public void ContinuousHoldCompletesOnceAfterTwoSeconds()
        {
            Assert.IsFalse(hold.Step(3, true, true, false));
            Assert.AreEqual(0, hold.Progress);
            Assert.IsFalse(hold.Step(1.5f, false, true, false));
            Assert.AreEqual(.75f, hold.Progress);
            Assert.IsTrue(hold.Step(.5f, false, true, false));
            Assert.IsFalse(hold.Active);
            Assert.IsFalse(hold.Step(3, false, true, false));
        }

        [TestCase(true, true, .25f)]
        [TestCase(false, false, .25f)]
        [TestCase(true, false, 0f)]
        [TestCase(true, false, -1f)]
        [TestCase(true, false, float.NaN)]
        [TestCase(true, false, float.PositiveInfinity)]
        public void InterruptionWinsOnLastFrameAndRequiresNewPress(bool held, bool blocked, float dt)
        {
            hold.Step(.1f, true, true, false);
            hold.Step(1.75f, false, true, false);
            Assert.IsFalse(hold.Step(dt, false, held, blocked));
            Assert.AreEqual(0, hold.Progress);
            Assert.IsFalse(hold.Step(2, false, true, false));
            Assert.IsFalse(hold.Step(.1f, true, true, false));
            Assert.IsTrue(hold.Step(2, false, true, false));
        }

        [Test]
        public void BlockedPressOrCancelledHoldCannotCarryAcrossLives()
        {
            Assert.IsFalse(hold.Step(.1f, true, true, true));
            Assert.IsFalse(hold.Step(2, false, true, false));
            hold.Step(.1f, true, true, false);
            hold.Cancel();
            Assert.IsFalse(hold.Step(2, false, true, false));
        }

        [Test]
        public void SecondPressBetweenFramesStartsFromZero()
        {
            hold.Step(.1f, true, true, false);
            hold.Step(1.95f, false, true, false);
            Assert.IsFalse(hold.Step(.1f, true, true, false));
            Assert.AreEqual(0, hold.Progress);
        }
    }
}
