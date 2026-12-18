using Kvartal.School.Fracture.SpikeRayFire;
using Xunit;

namespace Kvartal.School.Fracture.Spike.Tests
{
    public class CarRunTests
    {
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Straight_run_reaches_wall_at_expected_speed(bool crawl)
        {
            float speed = 0, distance = 0;
            for (int i = 0; i < 600 && distance < 22 - 2.05f - SpikeGeometry.WallThickness / 2; i++)
            {
                speed = CarRun.NextSpeed(speed, 1, false, crawl, .02f);
                distance += speed * .02f;
            }
            Assert.True(distance >= 19.75f);
            Assert.Equal(!crawl, new CarRun().Hit(700, speed));
        }

        [Theory]
        [InlineData(0, 0, 0, false)]
        [InlineData(120, 4, 0, false)]
        [InlineData(39, 100, 0, false)]
        [InlineData(600, 100, 70, false)] // Unity error shader on large part of frame.
        [InlineData(120, 80, 5, false)]
        [InlineData(40, 5, 4, true)]
        public void Frame_check_rejects_dark_flat_and_error_pink(int range, int bright, int pink, bool expected)
        {
            Assert.Equal(expected, CarRun.FrameLooksVisible(range, bright, pink));
        }

        [Fact]
        public void Brake_stops_and_reverse_is_limited()
        {
            float speed = 20;
            for (int i = 0; i < 100; i++) speed = CarRun.NextSpeed(speed, 1, true, false, .02f);
            Assert.Equal(0, speed);
            for (int i = 0; i < 100; i++) speed = CarRun.NextSpeed(speed, -1, false, false, .02f);
            Assert.Equal(-9f, speed);
        }

        [Fact]
        public void Light_contacts_do_not_accumulate_and_each_run_only_hits_once()
        {
            for (int i = 0; i < 4; i++)
            {
                var run = new CarRun();
                for (int f = 0; f < 20; f++) Assert.False(run.Hit(f, 5.99f));
                Assert.Equal(-1, run.ImpactFrame);
                Assert.Equal(0, run.PeakBodies);
                Assert.True(run.Hit(20, 6f));
                Assert.False(run.Hit(21, 22f));
                Assert.Equal(6f, run.ImpactSpeed);
                run.Sample(21, 15, 52);
            }
        }

        [Fact]
        public void Queued_demolition_and_contact_have_distinct_frame_intervals()
        {
            var run = new CarRun();
            run.Hit(5, 12);
            run.Sample(5, 10, 0);
            run.Sample(6, 42, 0);
            run.Sample(7, 13, 34);
            run.Sample(8, 53, 49);
            run.Sample(9, 12, 20);
            Assert.Equal(42f, run.ContactMs);
            Assert.Equal(53f, run.BreakMs);
            Assert.Equal(49, run.PeakBodies);
        }
    }
}
