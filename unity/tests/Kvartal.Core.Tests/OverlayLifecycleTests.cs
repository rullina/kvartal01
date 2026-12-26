using System.Collections.Generic;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Xunit;

namespace Kvartal.Core.Tests
{
    public class OverlayLifecycleTests
    {
        const double FrameTime = 0.01;
        const double Hurt = 0.5;
        const double LowHealth = 15.0;
        const double FullHealth = 100.0;

        readonly DamageOverlay overlay = new DamageOverlay();
        readonly List<double> heartbeats = new List<double>();

        public OverlayLifecycleTests()
        {
            overlay.Heartbeat += heartbeats.Add;
        }

        [Fact]
        public void Invalid_directions_are_ignored_before_a_valid_hit()
        {
            overlay.OnHit(10, Vec3.Zero);
            overlay.OnHit(10, Vec3.PositiveInfinity);
            overlay.OnHit(10, new Vec3(1, float.NaN, 0));
            Assert.Empty(overlay.Impacts);

            overlay.Update(FrameTime, hurt: 0, hp: FullHealth, isDowned: false);
            AssertCleared();
            Assert.Empty(heartbeats);

            ShowHitAtLowHealth();
        }

        [Fact]
        public void Reset_clears_an_active_overlay()
        {
            ShowHitAtLowHealth();

            overlay.Reset();

            AssertClearedThroughHealthyUpdate();
        }

        [Fact]
        public void Hiding_the_ui_clears_an_active_overlay()
        {
            ShowHitAtLowHealth();

            overlay.Update(FrameTime, Hurt, LowHealth, isDowned: false, visible: false);

            AssertClearedThroughHealthyUpdate();
        }

        [Fact]
        public void Being_downed_clears_an_active_overlay()
        {
            ShowHitAtLowHealth();

            overlay.Update(FrameTime, Hurt, hp: 0, isDowned: true, visible: true);

            AssertClearedThroughHealthyUpdate();
        }

        void ShowHitAtLowHealth()
        {
            var direction = new Vec3(1, 0, 0);
            overlay.OnHit(10, direction);
            overlay.Update(FrameTime, Hurt, LowHealth, isDowned: false);

            Assert.Equal(direction, Assert.Single(overlay.Impacts).Direction);
            Assert.True(overlay.ArrowsVisible);
            Assert.True(overlay.EdgeVisible);
            Assert.True(overlay.Critical > 0.0);
            Assert.True(overlay.Pulse > 0.0);
            Assert.True(overlay.BeatTime > 0.0);
            Assert.Single(heartbeats);
        }

        void AssertClearedThroughHealthyUpdate()
        {
            AssertCleared();
            Assert.Single(heartbeats);

            overlay.Update(FrameTime, hurt: 0, hp: FullHealth, isDowned: false, visible: true);

            AssertCleared();
            Assert.Single(heartbeats);
        }

        void AssertCleared()
        {
            Assert.Empty(overlay.Impacts);
            Assert.False(overlay.ArrowsVisible);
            Assert.False(overlay.EdgeVisible);
            Assert.Equal(0.0, overlay.Critical);
            Assert.Equal(0.0, overlay.Pulse);
            Assert.Equal(0.0, overlay.BeatTime);
        }
    }
}
