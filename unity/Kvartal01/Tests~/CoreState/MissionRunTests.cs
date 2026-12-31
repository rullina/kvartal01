using System;
using System.IO;
using Kvartal.Core.State;
using Xunit;

public sealed class MissionRunTests
{
    [Fact]
    public void OnlyAnExitFromTheNivaAtTheStopUnlocksTheRange()
    {
        var run = new MissionRun(0);
        run.Observe(false, true, 0, 0);
        Assert.False(run.Exit(0));
        Assert.False(run.Hit(true, 1, true, "rifle", 1));
        Assert.Equal(0, run.RestartPoint);
        run.Observe(true, false, 0, 1);
        Assert.Equal(1, run.RestartPoint);
        Assert.False(run.Exit(2.501f));
        Assert.False(run.Exit(0));
        run.Observe(false, false, 0, 1); // second car
        Assert.False(run.Exit(0));
        run.Observe(true, false, 0, 1);
        Assert.True(run.Exit(2.5f));
        Assert.Equal(2, run.RestartPoint);
        Assert.False(run.Exit(0));
        Assert.False(run.Hit(true, 2, true, "rifle", 10));
    }

    [Fact]
    public void OnlyNewPlayerGunfireAtThePracticePlateCountsOnce()
    {
        var run = new MissionRun(2);
        run.Observe(true, false, 0, 2);
        run.Observe(false, true, 1.61f, 2);
        Assert.False(run.AtLine);
        run.Observe(false, true, 1.6f, 3);
        Assert.True(run.AtLine);
        run.Observe(false, true, 1, 4);
        Assert.False(run.Hit(true, 3, true, "rifle", 1));
        Assert.False(run.Hit(false, 4, true, "rifle", 1));
        Assert.False(run.Hit(true, 4, false, "rifle", 1));
        foreach (string source in new[] { "swat", "police", "knife", "yarik", null })
            Assert.False(run.Hit(true, 4, true, source, 1));
        foreach (double damage in new[] { 0, -1, double.PositiveInfinity, double.NaN })
            Assert.False(run.Hit(true, 4, true, "rifle", damage));
        Assert.True(run.Hit(true, 4, true, "rifle", 1));
        Assert.False(run.Hit(true, 5, true, "rifle", 1));
        Assert.Equal(3, run.Checkpoint);
        Assert.Equal(0, run.RestartPoint);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(2147483647L)]
    public void FirstShotOnCrossingFrameUsesThePreInputSequence(long fired)
    {
        var run = new MissionRun(MissionRun.Range);
        run.Observe(false, true, 1.70f, fired);
        run.Observe(false, true, 1.59f, fired);
        long crossingShot = ++fired;
        run.Observe(false, true, 1.58f, fired);
        Assert.True(run.Hit(true, crossingShot, true, "rifle", 25));
        Assert.Equal(MissionRun.Complete, run.Checkpoint);
    }

    [Fact]
    public void NewerMissCannotQualifyAnEarlierAirborneHit()
    {
        var run = new MissionRun(MissionRun.Range);
        run.Observe(false, true, 1.70f, 0);
        long early = 1, miss = 2;
        run.Observe(false, true, 1.59f, early);
        run.Observe(false, true, 1.50f, miss);
        Assert.False(run.Hit(true, miss, false, "rifle", 25));
        Assert.False(run.Hit(true, early, true, "rifle", 25));
        Assert.Equal(MissionRun.Range, run.Checkpoint);
        Assert.True(run.Hit(true, 3, true, "rifle", 25));
    }

    [Fact]
    public void InvalidStagesAndDistancesCannotAdvance()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MissionRun(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MissionRun(4));
        foreach (float d in new[] { -1, float.NaN, float.PositiveInfinity })
        {
            var driver = new MissionRun(1);
            driver.Observe(true, false, 0, 0);
            Assert.False(driver.Exit(d));
            var walker = new MissionRun(2);
            walker.Observe(false, true, d, 0);
            Assert.False(walker.AtLine);
        }
    }

    [Fact]
    public void QuitContinueFinishReplayAndLoadPriorSave()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "mission.save");
        try
        {
            var run = new MissionRun(0);
            run.Observe(true, false, 15, 0);
            Assert.True(run.Exit(0));
            Assert.True(new MissionStore(path).TrySave(run.Checkpoint));
            var store = new MissionStore(path);
            Assert.True(store.TryLoad(out int checkpoint, out bool recovered));
            Assert.False(recovered);
            var restored = new MissionRun(checkpoint);
            restored.Observe(false, true, 0, 0);
            Assert.True(restored.Hit(true, 1, true, "rifle", 12));
            var replay = new MissionRun(restored.RestartPoint);
            Assert.Equal(0, replay.Checkpoint);
            Assert.True(store.TryLoad(out checkpoint, out _));
            Assert.Equal(2, checkpoint);
            Assert.True(store.TrySave(restored.Checkpoint));
            Assert.True(store.TryLoad(out checkpoint, out _));
            Assert.Equal(3, checkpoint);
            Assert.Equal(0, new MissionRun(checkpoint).RestartPoint);
        }
        finally
        {
            if (Directory.Exists(Path.GetDirectoryName(path)))
                Directory.Delete(Path.GetDirectoryName(path), true);
        }
    }
}
