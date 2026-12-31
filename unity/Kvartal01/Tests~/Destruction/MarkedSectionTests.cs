using Kvartal.Contracts;
using Kvartal.School.Destruction;
using Xunit;

public sealed class MarkedSectionTests
{
    [Fact]
    public void WallOpensForShotsThenPeople()
    {
        var wall = new MarkedSection(false);
        Assert.False(wall.Apply(new DamageInfo(900, DamageKind.Fire)));
        foreach (var stage in new[] { SectionStage.Cracked, SectionStage.Cracked,
            SectionStage.UpperGone, SectionStage.UpperGone, SectionStage.Destroyed })
        {
            Assert.True(wall.Apply(new DamageInfo(25, DamageKind.Bullet)));
            Assert.Equal(stage, wall.Stage);
        }
        Assert.False(wall.IsAlive);
        Assert.False(wall.Apply(new DamageInfo(25)));
        wall.Reset();
        Assert.True(wall.IsAlive);
        Assert.Equal(125, wall.Health);
        Assert.Equal(SectionStage.Intact, wall.Stage);
        Assert.True(wall.Apply(new DamageInfo(999, DamageKind.Blast)));
        Assert.Equal(SectionStage.Destroyed, wall.Stage);
    }

    [Fact]
    public void VehicleContactsShareOneGateAcrossCoursesAndReset()
    {
        var wall = new MarkedSection(false);
        var origin = new Vec3(3, 1, -4);
        Assert.False(new MarkedSection(true).TryRam(1200, 16, 0, origin, out _));
        Assert.False(wall.TryRam(300, 16, 0, origin, out _));
        foreach (double speed in new[] { 0, -10, 4, double.NaN, double.PositiveInfinity })
            Assert.False(wall.TryRam(1200, speed, 0, origin, out _));
        Assert.True(wall.TryRam(1200, 4.01, 0, origin, out var hit));
        Assert.Equal(DamageKind.Collision, hit.Kind);
        Assert.Equal(origin, hit.Origin);
        Assert.True(wall.Apply(hit));
        Assert.Equal(SectionStage.Cracked, wall.Stage);
        Assert.False(wall.TryRam(1200, 12, .249, origin, out _));
        Assert.True(wall.TryRam(1200, 8, .25, origin, out hit));
        Assert.True(wall.Apply(hit));
        Assert.Equal(SectionStage.UpperGone, wall.Stage);
        wall.Reset();
        Assert.True(wall.TryRam(1200, 12, 0, origin, out hit));
        Assert.True(wall.Apply(hit));
        Assert.False(wall.IsAlive);
        Assert.False(wall.TryRam(1200, 12, 1, origin, out _));
    }

    [Fact]
    public void PropsAccumulateFireAndImpactsIndependently()
    {
        var crate = new MarkedSection(true);
        var other = new MarkedSection(true);
        foreach (double bad in new[] { 0, -1, double.NaN, double.PositiveInfinity, double.NegativeInfinity })
            Assert.False(crate.Apply(new DamageInfo(bad)));
        Assert.Equal(75, crate.Health);
        Assert.True(crate.Apply(new DamageInfo(24.5, DamageKind.Fire)));
        Assert.Equal(SectionStage.Intact, crate.Stage);
        Assert.True(crate.Apply(new DamageInfo(.5, DamageKind.Fire)));
        Assert.Equal(SectionStage.Cracked, crate.Stage);
        Assert.True(crate.Apply(new DamageInfo(45, DamageKind.Collision)));
        Assert.Equal(SectionStage.Cracked, crate.Stage);
        Assert.True(crate.Apply(new DamageInfo(5, DamageKind.Fire)));
        Assert.False(crate.IsAlive);
        Assert.Equal(75, other.Health);
        Assert.False(crate.Apply(new DamageInfo(1, DamageKind.Fire)));
        crate.Reset();
        Assert.Equal(75, crate.Health);
    }
}
