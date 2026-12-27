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
