using NUnit.Framework;
using Axis = Kvartal.Vehicles.Pilot.PilotDriveInput.Axis;

namespace Kvartal.Vehicles.Pilot.Tests
{
    public class PilotDriveInputTests
    {
        PilotDriveInput drive;

        [SetUp]
        public void Reset() => drive = default;

        [Test]
        public void MergedTapsKeepTheirOwnFramesAndLastOneStep()
        {
            drive.Sample(7, default, new Axis(1), false, false);
            drive.Sample(8, new Axis(-1), default, false, false);
            drive.Sample(9, default, default, false, false);
            Assert.AreEqual(-1, drive.Steering);
            Assert.AreEqual(1, drive.Pedal);
            Assert.AreEqual(7, drive.PedalFrame);
            Assert.AreEqual(8, drive.SteerFrame);
            Assert.AreEqual(7, drive.SourceFrame);
            drive.Consume();
            Assert.AreEqual(0, drive.Steering);
            Assert.AreEqual(0, drive.Pedal);
            Assert.AreEqual(9, drive.SourceFrame);
        }

        [Test]
        public void CompletedPressInsideOneUpdateDoesNotRepeatDuringCatchUp()
        {
            drive.Sample(0, new Axis(false, false, true, false),
                new Axis(false, false, false, true), false, false);
            Assert.IsTrue(drive.Ready);
            Assert.AreEqual(1, drive.Steering);
            Assert.AreEqual(-1, drive.Pedal);
            drive.Consume();
            Assert.AreEqual(0, drive.Steering);
            Assert.AreEqual(0, drive.Pedal);
        }

        [Test]
        public void OppositesCancelAndReversalsReplaceEarlierTaps()
        {
            drive.Sample(1, new Axis(1), new Axis(1), false, false);
            drive.Sample(2, new Axis(true, true, false, true), new Axis(-1), false, false);
            drive.Sample(3, default, default, false, false);
            Assert.AreEqual(0, drive.Steering);
            Assert.AreEqual(-1, drive.Pedal);
            Assert.AreEqual(2, drive.PedalFrame);
        }

        [Test]
        public void OpposingPedalsBrakeUntilReleasedWithoutQueuingTheEarlierTap()
        {
            drive.Sample(1, default, new Axis(-1), false, false);
            drive.Sample(2, default, new Axis(true, true, true, false), false, false);
            drive.Consume();
            Assert.IsTrue(drive.BothPedals);
            Assert.IsFalse(drive.Brake);
            Assert.AreEqual(0, drive.Pedal);
            drive.Sample(3, default, default, false, false);
            Assert.IsFalse(drive.BothPedals);
            Assert.AreEqual(0, drive.Pedal);
        }

        [Test]
        public void BrakeTapWinsForOneStepThenRestoresOnlyHeldThrottle()
        {
            drive.Sample(1, default, new Axis(1), false, true);
            drive.Sample(2, default, new Axis(1), false, false);
            Assert.IsTrue(drive.Brake);
            Assert.AreEqual(1, drive.BrakeFrame);
            Assert.AreEqual(0, drive.Pedal);
            drive.Consume();
            Assert.IsFalse(drive.Brake);
            Assert.AreEqual(1, drive.Pedal);
            drive.Sample(3, default, new Axis(1), false, false);
            drive.Sample(4, default, default, false, false);
            Assert.AreEqual(0, drive.Pedal);
        }

        [Test]
        public void HeldBrakeAndAnalogSteerSurviveCatchUpWithoutGhostRelease()
        {
            drive.Sample(1, new Axis(.35f), new Axis(-.5f), true, true);
            for (int step = 0; step < 4; step++)
            {
                Assert.IsTrue(drive.Brake);
                Assert.AreEqual(.35f, drive.Steering);
                Assert.AreEqual(0, drive.Pedal);
                drive.Consume();
            }
            drive.Sample(2, new Axis(.35f), new Axis(-.5f), true, false);
            drive.Sample(3, default, default, false, false);
            Assert.IsFalse(drive.Brake);
            Assert.AreEqual(0, drive.Steering);
            Assert.AreEqual(0, drive.Pedal);
        }

        [Test]
        public void InterruptDropsAllPendingAndHeldCommands()
        {
            drive.Sample(1, new Axis(1), new Axis(-1), true, true);
            drive = default;
            Assert.IsFalse(drive.Ready);
            drive.Sample(2, default, default, false, false);
            Assert.AreEqual(0, drive.Steering);
            Assert.AreEqual(0, drive.Pedal);
            Assert.IsFalse(drive.Brake);
        }
    }
}
