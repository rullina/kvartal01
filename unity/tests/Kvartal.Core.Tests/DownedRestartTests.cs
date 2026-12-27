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

        [Fact]
        public void PauseBlocksManualRestartEvenAfterDelay()
        {
            var restart = new DownedRestart();
            Assert.False(restart.Tick(1.2, true, false));
            Assert.False(restart.Tick(0, true, true));
            Assert.False(restart.Tick(-1, true, true));
            Assert.False(restart.Tick(double.NaN, true, false));
            Assert.Equal(1.2, restart.Elapsed);
        }

        [Fact]
        public void FocusAndMenuBlockBothPathsAndDiscardResumeEdge()
        {
            var restart = new DownedRestart();
            Assert.False(restart.Tick(1, true, false));
            Assert.False(restart.Tick(30, true, true, active: false));
            Assert.Equal(3, restart.Remaining);
            Assert.False(restart.Tick(.01, true, true));
            Assert.True(restart.Tick(.01, true, true));
            Assert.False(restart.Tick(30, true, false));
            Assert.False(restart.Tick(0, false, false, active: false));
            Assert.False(restart.Tick(3, true, false));
            Assert.False(restart.Tick(0, true, true));
            Assert.True(restart.Tick(1, true, true));
            Assert.False(restart.Tick(10, true, true));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void CheckpointDecisionExcludesReentryAndDuplicateReload(bool accepted)
        {
            var run = new RunRestart();
            int attempts = 0, reloads = 0;
            void Reload() => reloads++;
            bool Checkpoint()
            {
                attempts++;
                Assert.True(run.Pending);
                run.Request(null, Reload);
                return accepted;
            }
            run.Request(Checkpoint, Reload);
            run.Request(Checkpoint, Reload);
            Assert.Equal(1, attempts);
            Assert.Equal(accepted ? 0 : 1, reloads);
        }

        [Fact]
        public void ThrowingFallbackReleasesGuardAndAllowsRetry()
        {
            var run = new RunRestart();
            int reloads = 0;
            Assert.Throws<System.InvalidOperationException>(() =>
                run.Request(null, () => throw new System.InvalidOperationException()));
            Assert.False(run.Pending);
            run.Request(null, () => reloads++);
            Assert.Equal(1, reloads);
        }

        [Fact]
        public void RejectedFallbackExcludesNestedRequestsAndReleasesBothGuards()
        {
            var run = new RunRestart();
            var timer = new DownedRestart();
            int calls = 0;
            bool Load()
            {
                calls++;
                Assert.True(timer.Pending);
                Assert.True(run.Pending);
                Assert.False(run.Request(null, () => true));
                Assert.False(timer.Tick(10, true, true, request: () => true));
                return false;
            }

            Assert.False(timer.Tick(4, true, false, request: () => run.Request(() => false, Load)));
            Assert.False(run.Pending);
            Assert.False(timer.Pending);
            Assert.True(timer.Failed);
            Assert.Equal(1, calls);
            Assert.True(timer.Tick(.01, true, true, request: () => run.Request(null, () => true)));
            Assert.True(run.Pending);
            Assert.True(timer.Pending);
            Assert.False(timer.Tick(10, true, true, request: Load));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void ExceptionReleasesBothGuardsAndDoesNotAttemptAnotherLoadInTheSameFrame(bool checkpointThrows)
        {
            var timer = new DownedRestart();
            var run = new RunRestart();
            int fallbacks = 0;
            bool Checkpoint() => checkpointThrows ? throw new System.IO.IOException() : false;
            bool Fallback()
            {
                fallbacks++;
                throw new System.IO.IOException();
            }

            Assert.Throws<System.IO.IOException>(() =>
                timer.Tick(1, true, true, request: () => run.Request(Checkpoint, Fallback)));
            Assert.Equal(checkpointThrows ? 0 : 1, fallbacks);
            Assert.False(run.Pending);
            Assert.False(timer.Pending);
            Assert.True(timer.Failed);
            Assert.True(timer.Tick(.02, true, true, request: () => run.Request(() => true, Fallback)));
            Assert.Equal(checkpointThrows ? 0 : 1, fallbacks);
        }

        [Fact]
        public void OnlyOneDelayedRetryThenManualUntilAnotherDeath()
        {
            var timer = new DownedRestart();
            int attempts = 0;
            bool Reject() { attempts++; return false; }
            Assert.False(timer.Tick(10, true, false, request: Reject));
            Assert.Equal(4, timer.Remaining);
            Assert.False(timer.Tick(500, true, true, false, Reject));
            Assert.False(timer.Tick(3, true, true, request: Reject));
            Assert.Equal(1, attempts);
            Assert.False(timer.Tick(1, true, false, request: Reject));
            Assert.True(timer.ManualOnly);
            for (int i = 0; i < 100; i++) Assert.False(timer.Tick(60, true, false, request: Reject));
            Assert.Equal(2, attempts);
            Assert.False(timer.Tick(.01, true, true, request: Reject));
            Assert.Equal(3, attempts);
            Assert.True(timer.Tick(.01, true, true, request: () => true));
            Assert.False(timer.Failed);
            Assert.False(timer.ManualOnly);
            Assert.False(timer.Tick(0, false, false));
            Assert.False(timer.Failed);
            Assert.False(timer.ManualOnly);
            Assert.True(timer.Tick(4, true, false, request: () => true));
        }

        [Fact]
        public void MissingCheckpointFallsBackOnce()
        {
            var run = new RunRestart();
            int reloads = 0;
            run.Request(null, () => reloads++);
            run.Request(null, () => reloads++);
            Assert.Equal(1, reloads);
        }

        [Fact]
        public void DamageListenerCannotDownPlayerTwice()
        {
            var health = new PlayerHealth();
            int deaths = 0, hits = 0;
            health.Downed += () => deaths++;
            health.Damaged += amount =>
            {
                if (++hits == 1) health.Damage(3, Vec3.Zero);
            };
            health.Shake = true;
            health.Damage(150, Vec3.PositiveInfinity);
            Assert.Equal(1, hits);
            Assert.Equal(1, deaths);
            Assert.True(health.IsDowned);
            Assert.Equal(Vec3.Zero, health.HitDirection);
            health.Revive();
            Assert.Equal(0, health.HurtKick);
            health.Damage(100, Vec3.Zero);
            Assert.Equal(2, deaths);
        }

        [Fact]
        public void NestedLethalHitRaisesOnlyOneDeath()
        {
            var health = new PlayerHealth();
            int deaths = 0;
            health.Downed += () => deaths++;
            health.Damaged += amount =>
            {
                if (amount == 10) health.Damage(100, Vec3.Zero);
            };
            health.Damage(10, Vec3.Zero);
            Assert.Equal(1, deaths);
        }

        [Fact]
        public void InvalidDamagePreservesHealthAndDirection()
        {
            var health = new PlayerHealth();
            health.Damage(double.NaN, new Vec3(1, 0, 0));
            Assert.Equal(PlayerHealth.MaxHp, health.Hp);
            Assert.Equal(Vec3.Zero, health.HitDirection);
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
            CheckArrow();
            overlay.Reset();
            health.Position = new Vec3(19, 2, -51);
            health.BulletHit(new BulletHitInfo {
                Source = "police", Position = health.Position + new Vec3(0, 1, 0), Damage = 12,
                Velocity = new Vec3((float)-unityX * 120, -5, (float)unityZ * 120)
            });

            CheckArrow();

            void CheckArrow()
            {
                var impact = Assert.Single(overlay.Impacts);
                var (x, y) = DamageOverlay.ScreenDirection(impact.Direction, -eulerY * System.Math.PI / 180.0);
                Assert.Equal(screenX, x, 3);
                Assert.Equal(screenY, y, 3);
            }
        }
    }
}
