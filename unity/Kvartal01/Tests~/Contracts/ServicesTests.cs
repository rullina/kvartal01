using Kvartal.Contracts;
using Xunit;

namespace Kvartal.Contracts.Tests
{
    public class ServicesTests
    {
        sealed class Counting : IBallisticsService
        {
            public int Fired, Cleared;
            public void Fire(Vec3 origin, Vec3 velocity, double gravity, double drag, double damage, string source, bool tracer = false) => Fired++;
            public void Clear() => Cleared++;
        }

        sealed class Surface : ISurface
        {
            public string SurfaceMeta { get; set; }
            public bool IsVehicle { get; set; }
        }

        [Fact]
        public void DefaultsAreSilentAndMatchSettingsGd()
        {
            Services.Reset();
            Assert.Null(Services.Sfx.Play("x"));
            Services.Sfx.Explosion(Vec3.Zero);
            Services.Ballistics.Fire(Vec3.Zero, Vec3.Zero, 0, 0, 0, "rifle");
            Assert.Equal(94, Services.Settings.Fov);
            Assert.True(Services.Settings.Subtitles);       // правило владельца: субтитры по умолчанию включены
            Assert.True(Services.Objectives.Current.IsEmpty);
        }

        [Fact]
        public void InstallAndResetSwapImplementations()
        {
            Services.Reset();
            var c = new Counting();
            Services.Install(c);
            Services.Ballistics.Fire(Vec3.Zero, Vec3.Zero, 0, 0, 0, "rifle");
            Services.Ballistics.Clear();
            Assert.Equal(1, c.Fired);
            Assert.Equal(1, c.Cleared);
            Services.Reset();
            Assert.Same(NullBallistics.Instance, Services.Ballistics);
        }

        [Fact]
        public void ImpactSurfaceFollowsBallisticsRules()
        {
            Assert.Equal("stone", SurfaceKinds.ForImpact(null));
            Assert.Equal("stone", SurfaceKinds.ForImpact(new Surface()));
            Assert.Equal("wood", SurfaceKinds.ForImpact(new Surface { SurfaceMeta = "wood" }));
            Assert.Equal("metal", SurfaceKinds.ForImpact(new Surface { IsVehicle = true }));
            Assert.Equal("glass", SurfaceKinds.ForImpact(new Surface { SurfaceMeta = "glass", IsVehicle = true }));
        }

        [Fact]
        public void DamageOriginIsOptional()
        {
            Assert.False(new DamageInfo(10).HasOrigin);
            Assert.True(new DamageInfo(10, DamageKind.Bullet, new Vec3(1, 2, 3)).HasOrigin);
        }

        [Fact]
        public void Vec3Basics()
        {
            var a = new Vec3(1, 2, 3);
            Assert.True(a == new Vec3(1, 2, 3));
            Assert.Equal(new Vec3(2, 4, 6), a * 2f);
            Assert.Equal(new Vec3(0.5f, 1, 1.5f), a / 2f);
            Assert.Equal(Vec3.Zero, Vec3.Zero.Normalized());
            Assert.False(Vec3.PositiveInfinity.IsFinite);
            Assert.Equal(new Vec3(2f, 4f, 6f), Vec3.Lerp(new Vec3(1f, 2f, 3f), new Vec3(3f, 6f, 9f), 0.5f));
        }
    }
}
