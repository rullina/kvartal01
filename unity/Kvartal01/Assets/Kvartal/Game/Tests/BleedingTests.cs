using Kvartal.Game.Injuries;
using NUnit.Framework;

namespace Kvartal.Game.Tests
{
    public class BleedingTests
    {
        [Test]
        public void RepeatedHitsKeepEarlierPulsesAndGrowStains()
        {
            var wound = new Bleeding();
            wound.Hit(20);
            float first = wound.Stain01;
            Assert.That(first, Is.Positive);
            Assert.That(wound.Advance(0.75), Is.Zero);
            wound.Hit(10);
            float second = wound.Stain01;
            Assert.That(second, Is.GreaterThan(first));
            Assert.That(wound.RemainingDamage, Is.EqualTo(6));
            Assert.That(wound.SecondsLeft, Is.EqualTo(7.25));
            Assert.That(wound.Advance(0.25), Is.EqualTo(0.75));
            Assert.That(wound.Stain01, Is.GreaterThan(second));
            wound.Hit(10);
            Assert.That(wound.Advance(7), Is.EqualTo(7));
            Assert.That(wound.Advance(1), Is.EqualTo(0.25));
            Assert.That(wound.Active, Is.False);
            Assert.That(wound.Severity01, Is.Zero);
            Assert.That(wound.Advance(100), Is.Zero);
        }

        [Test]
        public void LongFrameAndShortFramesGiveSameDamageAndTiming()
        {
            var fast = new Bleeding();
            var slow = new Bleeding();
            slow.Hit(23);
            fast.Hit(23);
            double due = 0;
            for (int i = 0; i < 360; i++) due += fast.Advance(1.0 / 60);
            Assert.That(due, Is.EqualTo(slow.Advance(6)).Within(1e-9));
            Assert.That(fast.SecondsLeft, Is.EqualTo(slow.SecondsLeft).Within(1e-9));
            Assert.That(fast.RemainingDamage, Is.EqualTo(slow.RemainingDamage).Within(1e-9));
            Assert.That(fast.Stain01, Is.EqualTo(slow.Stain01));
            Assert.That(due + fast.Advance(double.MaxValue), Is.EqualTo(4.6).Within(1e-9));
            Assert.That(fast.SecondsLeft, Is.Zero);
        }

        [Test]
        public void ContinuousImpactsCannotStarvePulsesOrExceedPendingCap()
        {
            var wound = new Bleeding();
            double total = 0;
            for (int i = 0; i < 100; i++)
            {
                wound.Hit(double.MaxValue);
                Assert.That(wound.RemainingDamage, Is.EqualTo(20));
                Assert.That(wound.Severity01, Is.EqualTo(1));
                total += wound.Advance(0.1);
            }
            Assert.That(total, Is.Positive);
            Assert.That(wound.Stain01, Is.EqualTo(1));
            double woundBudget = wound.RemainingDamage;
            Assert.That(wound.Advance(100), Is.EqualTo(woundBudget).Within(1e-9));
            Assert.That(wound.Active, Is.False);
        }

        [Test]
        public void ClotPreservesStainAndResetClearsLifeAndClock()
        {
            var wound = new Bleeding();
            wound.Hit(25);
            wound.Advance(1.9);
            float stain = wound.Stain01;
            Assert.That(wound.Clot(), Is.True);
            Assert.That(wound.Clot(), Is.False);
            Assert.That(wound.Advance(10), Is.Zero);
            Assert.That(wound.Stain01, Is.EqualTo(stain));
            wound.Hit(1);
            Assert.That(wound.Advance(0.9), Is.Zero);
            wound.Reset();
            Assert.That(wound.Stain01, Is.Zero);
            Assert.That(wound.RemainingDamage, Is.Zero);
            Assert.That(wound.Active, Is.False);
            wound.Hit(5);
            Assert.That(wound.Advance(0.9), Is.Zero);
            Assert.That(wound.Advance(8), Is.EqualTo(1));
        }

        [Test]
        public void InvalidInputsAndPausedClockDoNothing()
        {
            var wound = new Bleeding();
            wound.Hit(5);
            float stain = wound.Stain01;
            foreach (double value in new[] { 0, -1, double.NaN, double.PositiveInfinity, double.NegativeInfinity })
            {
                wound.Hit(value);
                Assert.That(wound.Advance(value), Is.Zero);
            }
            Assert.That(wound.RemainingDamage, Is.EqualTo(1));
            Assert.That(wound.SecondsLeft, Is.EqualTo(8));
            Assert.That(wound.Stain01, Is.EqualTo(stain));
        }
    }
}
