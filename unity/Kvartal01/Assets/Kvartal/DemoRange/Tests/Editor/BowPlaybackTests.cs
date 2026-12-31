using NUnit.Framework;
using Take = Kvartal.DemoRange.BowPlayback.Take;

namespace Kvartal.DemoRange.Tests
{
    public sealed class BowPlaybackTests
    {
        [Test]
        public void PullUsesFourteenFramesThenSettlesWhileHeld()
        {
            var p = new BowPlayback();
            p.Step(false, 0, true, false, .1f);
            Assert.AreEqual(Take.Idle, p.Pose);
            p.Step(true, .5f, true, false, .1f);
            Assert.AreEqual(Take.PullString, p.Pose);
            Assert.AreEqual(7f/26, p.Phase, .00001);
            Assert.IsTrue(p.Capture && p.Shaft);
            p.Step(true, 1, true, false, .1f);
            Assert.AreEqual(14f/26, p.Phase, .00001);
            p.Step(true, 1, true, false, 0);
            Assert.AreEqual(14f/26, p.Phase, .00001);
            p.Step(true, 1, true, false, .4f);
            Assert.AreEqual(1, p.Phase);
            Assert.AreEqual(1, p.Aim);
        }

        [Test]
        public void AbortBlendsFromCurrentPoseAndKeepsShaft()
        {
            var p = new BowPlayback();
            p.Step(false, .22f, true, false, .04f);
            p.Step(false, 0, true, false, .01f);
            Assert.AreEqual(Take.ReleaseString, p.Pose);
            Assert.AreEqual(13 - 8 * .22f, p.Phase * 24, .001f);
            Assert.AreEqual(0, p.Blend);
            Assert.IsTrue(p.Capture && p.Shaft);
            p.Step(false, 0, true, false, .25f);
            Assert.AreEqual(Take.Idle, p.Pose);
            Assert.IsTrue(p.Shaft);
        }

        [Test]
        public void FireHidesHeldArrowUntilNockAndAllowsRedraw()
        {
            var p = new BowPlayback();
            p.Step(false, .3f, true, false, .2f);
            p.Step(false, 0, true, true, .01f);
            Assert.AreEqual(Take.ShootArrow, p.Pose);
            Assert.IsFalse(p.Shaft);
            Assert.AreEqual(0, p.Blend);
            float snap = p.Phase;
            Assert.AreEqual(1.54f, snap * 25, .001f);
            p.Step(false, 0, true, false, 0);
            Assert.AreEqual(snap, p.Phase);
            p.Step(false, 0, true, false, .16f);
            Assert.AreEqual(Take.DrawArrow, p.Pose);
            Assert.IsFalse(p.Shaft);
            p.Step(false, 0, true, false, .12f);
            Assert.IsTrue(p.Shaft);
            p.Step(false, .05f, true, false, .07f);
            Assert.AreEqual(Take.PullString, p.Pose);
            Assert.IsTrue(p.Shaft);
        }

        [Test]
        public void EmptyRecoveryAndResetNeverDuplicateArrows()
        {
            var p = new BowPlayback();
            p.Step(true, 1, true, false, .2f);
            p.Step(true, 0, false, true, .01f);
            p.Step(false, 0, false, false, .36f);
            Assert.AreEqual(Take.NoArrow, p.Pose);
            Assert.IsFalse(p.Shaft);
            p.Step(false, 0, true, false, .1f);
            Assert.AreEqual(Take.DrawArrow, p.Pose);
            Assert.IsFalse(p.Shaft);
            p.Reset();
            p.Step(false, 0, true, false, 0);
            Assert.AreEqual(Take.Idle, p.Pose);
            Assert.IsFalse(p.Capture);
            Assert.IsTrue(p.Shaft);
            Assert.AreEqual(0, p.Aim);
        }
    }
}
