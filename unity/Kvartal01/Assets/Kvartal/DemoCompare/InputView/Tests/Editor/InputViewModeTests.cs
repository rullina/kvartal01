using NUnit.Framework;

namespace Kvartal.DemoCompare.InputView.Tests
{
    public class InputViewModeTests
    {
        private static InputViewMode NewMode(float yaw = 0f) =>
            new InputViewMode(new ViewPose { Y = 1.7f, Yaw = yaw, VerticalFov = InputViewMode.ReferenceVerticalFov }, 3.5f, 0.25f);

        [Test]
        public void HoldingOrOpeningTheModeWithTheButtonDownNeverRepeats()
        {
            var m = NewMode();
            var down = new ViewFrame { Held = true, Pressed = true };
            Assert.That(m.Sample(down), Is.Null);
            Assert.That(m.Sample(default), Is.Null);
            Assert.That(m.Sample(down).Value.Serial, Is.EqualTo(1UL));
            for (int i = 0; i < 20; ++i)
                Assert.That(m.Sample(new ViewFrame { Held = true }), Is.Null);
            Assert.That(m.Sample(default), Is.Null);
            Assert.That(m.Sample(down).Value.Serial, Is.EqualTo(2UL));
        }

        [Test]
        public void ClickThatFinishesBetweenFramesProducesOneIntentWithSelectedItemAndPose()
        {
            var m = NewMode();
            m.Sample(default);
            var result = m.Sample(new ViewFrame { Pressed = true, Held = false, Select = ViewItem.Probe, LookX = 20f });
            Assert.That(result.Value.Item, Is.EqualTo(ViewItem.Probe));
            Assert.That(result.Value.Pose.Yaw, Is.EqualTo(5f));
            Assert.That(m.Sample(default), Is.Null);
        }

        [Test]
        public void ShotStaysSelectedAndFiresOncePerPress()
        {
            var m = NewMode();
            m.Sample(default);
            var shot = m.Sample(new ViewFrame { Select = ViewItem.Shot, Pressed = true, Held = true });
            Assert.That(shot.Value.Item, Is.EqualTo(ViewItem.Shot));
            Assert.That(m.Sample(new ViewFrame { Held = true }), Is.Null);
            Assert.That(m.Sample(default), Is.Null);
            var second = m.Sample(new ViewFrame { Pressed = true });
            Assert.That(second.Value.Item, Is.EqualTo(ViewItem.Shot));
            Assert.That(second.Value.Serial, Is.EqualTo(shot.Value.Serial + 1));
        }

        [Test]
        public void BlockedInputCannotMoveSelectOrSubmitAndHeldAcrossResumeIsSuppressed()
        {
            var m = NewMode();
            m.Sample(default);
            var start = m.Pose;
            Assert.That(m.Sample(new ViewFrame {
                Blocked = true, Held = true, Pressed = true, Forward = 1, Seconds = 0.1f,
                LookY = 20, Select = ViewItem.Probe
            }), Is.Null);
            Assert.That(m.Pose, Is.EqualTo(start));
            Assert.That(m.Item, Is.EqualTo(ViewItem.Marker));
            Assert.That(m.Sample(new ViewFrame { Pressed = true, Held = true }), Is.Null);
            Assert.That(m.Sample(new ViewFrame { Held = true }), Is.Null);
            Assert.That(m.Sample(default), Is.Null);
            Assert.That(m.Sample(new ViewFrame { Pressed = true }), Is.Not.Null);
        }

        [Test]
        public void MenuTransitionWithoutSampleAlsoDisarms()
        {
            var m = NewMode();
            m.Sample(default);
            m.Disarm();
            Assert.That(m.Sample(new ViewFrame { Held = true, Pressed = true }), Is.Null);
            m.Sample(default);
            Assert.That(m.Sample(new ViewFrame { Pressed = true }).Value.Serial, Is.EqualTo(1UL));
        }

        [Test]
        public void MovesInYawPlaneAtSameSpeedOnTheDiagonalAndClampsPitch()
        {
            var m = NewMode(90f);
            m.Sample(new ViewFrame { Forward = 1, Seconds = 0.1f, LookY = -999f });
            Assert.That(m.Pose.X, Is.EqualTo(0.35f).Within(1e-5f));
            Assert.That(m.Pose.Z, Is.EqualTo(0f).Within(1e-5f));
            Assert.That(m.Pose.Y, Is.EqualTo(1.7f));
            Assert.That(m.Pose.Pitch, Is.EqualTo(85f));
            m = NewMode();
            m.Sample(new ViewFrame { Forward = 1, Side = 1, Seconds = 0.1f });
            Assert.That(m.Pose.X * m.Pose.X + m.Pose.Z * m.Pose.Z, Is.EqualTo(0.35f * 0.35f).Within(1e-5f));
        }

        [Test]
        public void ReplayingIdenticalFramesInTwoSessionsPreservesFovPoseItemAndSerial()
        {
            var a = NewMode();
            var b = NewMode();
            var frames = new[] {
                new ViewFrame(), new ViewFrame { Side = 1f, LookY = 3f, Seconds = 0.016f },
                new ViewFrame { Pressed = true, Select = ViewItem.Probe, LookX = -0.5f, Held = true },
                new ViewFrame { Held = true }, new ViewFrame { Blocked = true },
                new ViewFrame(), new ViewFrame { Pressed = true, Forward = 1f, Seconds = 0.020f }
            };
            int count = 0;
            foreach (var frame in frames)
            {
                var x = a.Sample(frame);
                var y = b.Sample(frame);
                Assert.That(x.HasValue, Is.EqualTo(y.HasValue));
                Assert.That(b.Pose, Is.EqualTo(a.Pose));
                Assert.That(b.Pose.VerticalFov, Is.EqualTo(55f));
                if (!x.HasValue) continue;
                ++count;
                Assert.That(y.Value.Serial, Is.EqualTo(x.Value.Serial));
                Assert.That(y.Value.Pose, Is.EqualTo(x.Value.Pose));
                Assert.That(y.Value.Item, Is.EqualTo(x.Value.Item));
            }
            Assert.That(count, Is.EqualTo(2));
        }
    }
}
