using Kvartal.Game.Predators;
using NUnit.Framework;

namespace Kvartal.Game.Tests
{
    public sealed class PredatorReadinessTests
    {
        [Test]
        public void RestartAndSuspensionProtectInitialSpawn()
        {
            var gate = new PredatorReadiness();
            for (int i = 0; i < 2; i++)
            {
                gate.Suspend();
                gate.Tick(30, false);
                for (int frame = 0; frame < 28; frame++) gate.Tick(.1f, false);
                Assert.IsFalse(gate.CanHunt);
                for (int frame = 0; frame < 2; frame++) gate.Tick(.1f, false);
                Assert.IsTrue(gate.CanHunt);
                gate.Reset();
            }
        }

        [Test]
        public void CarExitAndFocusRegainRequireFreshGrace()
        {
            var gate = new PredatorReadiness();
            for (int i = 0; i < 32; i++) gate.Tick(.1f, false);
            Assert.IsTrue(gate.CanHunt);
            for (int i = 0; i < 80; i++) gate.Tick(.1f, true);
            Assert.IsFalse(gate.CanHunt);
            for (int i = 0; i < 14; i++) gate.Tick(.1f, false);
            Assert.IsFalse(gate.CanHunt);
            gate.Tick(.1f, false);
            gate.Tick(.1f, false);
            Assert.IsTrue(gate.CanHunt);
            gate.Suspend();
            for (int i = 0; i < 200; i++) gate.Tick(0, false);
            Assert.IsFalse(gate.CanHunt);
            for (int i = 0; i < 11; i++) gate.Tick(.1f, false);
            Assert.IsTrue(gate.CanHunt);
        }
    }
}
