using NUnit.Framework;

namespace Kvartal.DemoRange.Tests
{
    public sealed class ArcheryMotionTests
    {
        [Test]
        public void NockDrawLooseAndPause()
        {
            var m = new ArcheryMotion();
            m.Step(false, false, 0, false, .3f, false, .1f);
            Assert.IsTrue(m.Shaft);
            Assert.That(m.Feed, Is.InRange(.01f, .99f));
            Assert.AreEqual(-180, m.Nock);
            m.Step(false, true, 2, true, -1, false, .25f);
            Assert.AreEqual(1, m.Aim);
            Assert.AreEqual(-630, m.Nock);
            Assert.AreEqual(-325, m.Tip);
            m.Step(false, true, 0, true, -1, true, .01f);
            Assert.IsFalse(m.Shaft);
            Assert.AreEqual(1, m.Kick);
            m.Step(false, true, 0, false, -1, false, 0);
            Assert.AreEqual(1, m.Pull);
            m.Step(false, true, 0, false, -1, false, .06f);
            Assert.AreEqual(0, m.Pull);
            Assert.Greater(m.Pluck, .9f);
            m.Step(false, false, 1, false, -1, false, 1);
            Assert.AreEqual(0, m.Kick);
            Assert.AreEqual(0, m.Pull);
            Assert.IsFalse(m.Shaft);
        }

        [Test]
        public void CrossbowCocksBeforeBoltAndStaysLatched()
        {
            var m = new ArcheryMotion();
            m.Step(true, false, 0, false, .3f, false, .1f);
            Assert.AreEqual(1, m.Reach);
            Assert.That(m.Pull, Is.InRange(.1f, .9f));
            Assert.IsFalse(m.Shaft);
            m.Step(true, false, 0, false, .65f, false, .1f);
            Assert.AreEqual(0, m.Reach);
            Assert.AreEqual(-415, m.Nock);
            Assert.IsTrue(m.Shaft);
            Assert.Less(m.Feed, 1);
            m.Step(true, true, 0, true, -1, false, .2f);
            Assert.AreEqual(-415, m.Nock);
            Assert.AreEqual(1, m.Feed);
            m.Step(true, true, 0, false, -1, true, .02f);
            Assert.IsFalse(m.Shaft);
            m.Step(true, false, 0, false, -1, false, .1f);
            Assert.AreEqual(-85, m.Nock);
            Assert.AreEqual(370, m.Span);
        }

        [Test]
        public void SpareArrowFeedsOnlyAfterFollowThrough()
        {
            var m = new ArcheryMotion();
            m.Step(false, false, .7f, true, -1, false, .1f);
            m.Step(false, false, 0, true, -1, true, .02f);
            m.Step(false, false, 0, true, -1, false, .10f);
            Assert.IsFalse(m.Shaft);
            m.Step(false, false, 0, true, -1, false, .10f);
            Assert.IsTrue(m.Shaft);
            Assert.That(m.Feed, Is.InRange(.01f, .99f));
            m.Step(false, false, 0, true, -1, false, .16f);
            Assert.AreEqual(1, m.Feed);
            Assert.AreEqual(0, m.Pull);
        }

        [Test]
        public void SwitchOrHideClearsTheOldPose()
        {
            var m = new ArcheryMotion();
            m.Step(true, true, 0, true, -1, false, .5f);
            m.Step(true, true, 0, false, -1, true, .1f);
            m.Step(false, false, 0, true, -1, false, 0);
            Assert.AreEqual(0, m.Kick);
            Assert.AreEqual(0, m.Aim);
            Assert.AreEqual(-180, m.Nock);
            m.Step(false, true, .8f, true, -1, false, .2f);
            m.Reset();
            Assert.IsFalse(m.Shaft);
            Assert.AreEqual(0, m.Pull);
            Assert.AreEqual(0, m.Aim);
        }
    }
}
