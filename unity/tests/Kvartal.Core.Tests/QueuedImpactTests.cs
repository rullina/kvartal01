using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Xunit;

namespace Kvartal.Core.Tests
{
    public class QueuedImpactTests
    {
        [Theory]
        [InlineData(false, false)]
        [InlineData(true, true)]
        public void Hidden_or_downed_frame_discards_hits_before_first_display(bool visible, bool isDowned)
        {
            var overlay = new DamageOverlay();
            overlay.OnHit(10, new Vec3(1, 0, 0));
            overlay.OnHit(15, new Vec3(0, 0, -1));
            Assert.Equal(2, overlay.Impacts.Count);
            Assert.False(overlay.ArrowsVisible);

            overlay.Update(0.01, hurt: 0, hp: isDowned ? 0 : 75, isDowned: isDowned, visible: visible);
            Assert.Empty(overlay.Impacts);
            Assert.False(overlay.ArrowsVisible);

            overlay.Update(0.01, hurt: 0, hp: 100, isDowned: false);
            Assert.False(overlay.ArrowsVisible);

            var freshDirection = new Vec3(-1, 0, 0);
            overlay.OnHit(5, freshDirection);
            overlay.Update(0.01, hurt: 0, hp: 95, isDowned: false);
            Assert.True(overlay.ArrowsVisible);
            Assert.Equal(freshDirection, Assert.Single(overlay.Impacts).Direction);
        }

        [Fact]
        public void Reset_discards_a_hit_before_first_display()
        {
            var overlay = new DamageOverlay();
            overlay.OnHit(10, new Vec3(1, 0, 0));
            Assert.Single(overlay.Impacts);

            overlay.Reset();
            Assert.Empty(overlay.Impacts);
            overlay.Update(0.01, hurt: 0, hp: 100, isDowned: false);
            Assert.False(overlay.ArrowsVisible);
        }
    }
}
