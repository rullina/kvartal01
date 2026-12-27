using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Xunit;

namespace Kvartal.Core.Tests
{
    public class DownedRestartTests
    {
        [Fact]
        public void RestartsOnceAfterTheAutoDelay()
        {
            var restart = new DownedRestart();
            Assert.False(restart.Tick(3.9, true, false));
            Assert.True(restart.Tick(0.2, true, false));
            Assert.False(restart.Tick(10, true, true));
        }

        [Fact]
        public void KeyCountsOnlyAfterTheManualDelay()
        {
            var restart = new DownedRestart();
            Assert.False(restart.Tick(0.5, true, true));
            Assert.True(restart.Tick(0.6, true, true));
        }

        [Fact]
        public void PausedOrAliveTimeDoesNotCount()
        {
            var restart = new DownedRestart();
            restart.Tick(3, true, false);
            Assert.False(restart.Tick(0, true, false));
            restart.Tick(1, false, false);
            Assert.False(restart.Tick(3.9, true, false));
        }

        // The HUD feeds the camera yaw as -eulerY in radians (UnityAxes) and core Z = -Unity Z.
        [Theory]
        [InlineData(0, 0, 5, 0, -1)]   // facing +Z, shooter ahead: top
        [InlineData(0, 5, 0, 1, 0)]    // shooter on the right
        [InlineData(0, -5, 0, -1, 0)]  // shooter on the left
        [InlineData(0, 0, -5, 0, 1)]   // shooter behind: bottom
        [InlineData(90, 5, 0, 0, -1)]  // facing +X, shooter ahead
        [InlineData(90, 0, 5, -1, 0)]  // facing +X, shooter at +Z is on the left
        public void ArrowPointsAtTheShooter(double eulerY, double unityX, double unityZ, int screenX, int screenY)
        {
            var health = new PlayerHealth();
            var overlay = new DamageOverlay();
            health.Damaged += amount => overlay.OnHit(amount, health.HitDirection);
            health.Damage(12, new Vec3((float)unityX, 0, (float)-unityZ));

            var impact = Assert.Single(overlay.Impacts);
            var (x, y) = DamageOverlay.ScreenDirection(impact.Direction, -eulerY * System.Math.PI / 180.0);
            Assert.Equal(screenX, x, 3);
            Assert.Equal(screenY, y, 3);
        }
    }
}
