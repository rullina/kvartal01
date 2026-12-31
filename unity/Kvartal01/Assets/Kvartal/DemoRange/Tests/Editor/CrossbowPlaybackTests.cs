using NUnit.Framework;
using Take = Kvartal.DemoRange.CrossbowPlayback.Take;

namespace Kvartal.DemoRange.Tests
{
    public sealed class CrossbowPlaybackTests
    {
        readonly CrossbowPlayback player = new();
        void Step(float dt, bool loaded = false, float reload = -1, bool fired = false, bool aim = false) =>
            player.Step(aim, loaded, reload, fired, dt, 1, 4, .4f, .5f, .55f);

        [SetUp]
        public void Reset() => player.Reset();

        [Test]
        public void EmptyEquipAndBoltRevealFollowGameState()
        {
            Step(.01f);
            Assert.AreEqual(Take.Equip, player.Pose);
            Assert.IsFalse(player.ShowBolt);
            Step(1);
            Assert.AreEqual(Take.Reload, player.Pose);
            Assert.AreEqual(0, player.Phase);
            Step(.4f, reload:.54f);
            Assert.IsFalse(player.ShowBolt);
            Step(.01f, reload:.55f);
            Assert.IsTrue(player.ShowBolt);
            Assert.AreEqual(.55f, player.Phase);
            Step(.1f, loaded:true);
            Assert.AreEqual(Take.Idle, player.Pose);
            Assert.IsTrue(player.ShowBolt);
            Step(5, loaded:true);
            Assert.AreEqual(.25f, player.Phase);
        }

        [Test]
        public void ConfirmedFireOverridesEquipAndPauseFreezesPlayback()
        {
            Step(.2f, loaded:true, aim:true);
            Step(.01f, fired:true, aim:true);
            Assert.AreEqual(Take.AimFire, player.Pose);
            Assert.IsFalse(player.ShowBolt);
            Step(.25f, aim:true);
            Step(0);
            Assert.AreEqual(.5f, player.Phase);
            Assert.AreEqual(1, player.Aim);
            Step(.25f);
            Assert.AreEqual(Take.Reload, player.Pose);
            Assert.IsFalse(player.ShowBolt);
            Step(.1f, loaded:true);
            Step(.01f, fired:true);
            Assert.AreEqual(Take.Fire, player.Pose);
            Step(.2f);
            Assert.AreEqual(.5f, player.Phase);
        }

        [Test]
        public void InterruptedLoadAndHideClearBoltAndAim()
        {
            Step(.1f, reload:.8f);
            Assert.IsTrue(player.ShowBolt);
            Step(.2f, aim:true);
            Assert.IsFalse(player.ShowBolt);
            Assert.AreEqual(0, player.Phase);
            Assert.AreEqual(1, player.Aim);
            player.Reset();
            Assert.IsFalse(player.ShowBolt);
            Assert.AreEqual(0, player.Aim);
            Step(.01f, loaded:true);
            Assert.AreEqual(Take.Equip, player.Pose);
            Assert.IsTrue(player.ShowBolt);
            Step(.01f, reload:.2f);
            Assert.AreEqual(Take.Reload, player.Pose);
            Assert.AreEqual(.2f, player.Phase);
            Assert.IsFalse(player.ShowBolt);
        }
    }
}
