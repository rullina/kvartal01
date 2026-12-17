using Kvartal.Sandbox;
using NUnit.Framework;

namespace Kvartal.AdapterCheck
{
    public sealed class SandboxButtonsTests
    {
        [Test]
        public void TapBetweenTicksIsDeliveredOnce()
        {
            var buttons = new SandboxButtons();
            buttons.Sample(true, true);
            buttons.Sample(false, false);
            buttons.Tick(true, out bool jump, out bool prone);
            Assert.IsTrue(jump && prone);
            buttons.Tick(true, out jump, out prone);
            Assert.IsFalse(jump || prone);
        }

        [Test]
        public void JumpSurvivesBriefLossOfFloorContact()
        {
            var buttons = new SandboxButtons();
            buttons.Sample(true, false);
            buttons.Tick(false, out _, out _);
            buttons.Tick(true, out bool jump, out _);
            Assert.IsTrue(jump);
            buttons.Tick(true, out jump, out _);
            Assert.IsFalse(jump);
        }

        [Test]
        public void AirborneTapExpiresBeforeLanding()
        {
            var buttons = new SandboxButtons();
            buttons.Sample(true, false);
            for (int i = 0; i < 5; i++) buttons.Tick(false, out _, out _);
            buttons.Tick(true, out bool jump, out _);
            Assert.IsFalse(jump);
        }
    }
}
