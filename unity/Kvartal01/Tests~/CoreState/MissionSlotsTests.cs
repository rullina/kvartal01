using System;
using System.IO;
using System.Security.Cryptography;
using Kvartal.Core.State;
using Xunit;

public sealed class MissionSlotsTests : IDisposable
{
    readonly string root = Path.Combine(Path.GetTempPath(), "kv-slots-" + Guid.NewGuid().ToString("N"));
    MissionSlots Slots => new MissionSlots(root);
    string PathOf(string name) => Path.Combine(root, name + ".mission");

    public void Dispose()
    {
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }

    static MissionSnapshot Data(int checkpoint, int selected = 4) =>
        new MissionSnapshot(checkpoint, selected, 2, 17, 19, 203, 5, 4, true, 41.125);

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void ContinueCarriesTheSourceSlotAcrossColdLaunch(int chosen)
    {
        var before = Data(1);
        if (chosen != 1)
        {
            Assert.True(Slots.SaveManual(1, before));
            File.SetLastWriteTimeUtc(PathOf("courtyard"), DateTime.UtcNow.AddMinutes(-5));
        }
        var latest = Data(2);
        Assert.True(chosen == 0 ? Slots.Autosave(latest) : Slots.SaveManual(chosen, latest));
        var reopened = Slots;
        Assert.True(reopened.Latest(out var value, out bool recovered, out int slot));
        Assert.Equal(chosen, slot);
        Assert.Equal(latest, value);
        Assert.False(recovered);
        Assert.Equal(chosen != 0, reopened.SaveManual(slot, Data(3)));
        Assert.True(Slots.Read(1, out var first, out _));
        Assert.Equal(chosen == 1 ? Data(3) : before, first);
    }

    [Fact]
    public void LaunchIsReadOnlyAndAutosaveNeverConsumesManualOne()
    {
        Assert.False(Slots.Latest(out _, out _));
        Assert.False(Slots.Autosave(Data(0)));
        Assert.False(Directory.Exists(root));
        Assert.True(Slots.Autosave(Data(1)));
        Assert.False(Slots.Read(1, out _, out _));
        for (int i = 1; i <= 3; i++) Assert.True(Slots.SaveManual(i, Data(i, i)));
        Assert.True(Slots.Autosave(Data(2)));
        var bytes = File.ReadAllBytes(PathOf("courtyard-auto"));
        var fresh = Slots;
        Assert.True(fresh.Latest(out _, out _));
        Assert.False(fresh.Autosave(Data(0)));
        Assert.False(fresh.SaveManual(0, Data(0)));
        Assert.Equal(bytes, File.ReadAllBytes(PathOf("courtyard-auto")));
        for (int i = 0; i <= 3; i++)
        {
            Assert.True(fresh.Read(i, out var value, out bool backup));
            Assert.False(backup);
            Assert.Equal(i == 0 ? Data(2) : Data(i, i), value);
        }
        Assert.False(File.Exists(PathOf("courtyard") + ".bak"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void EachWeaponAndCommittedCountsSurviveReopen(int slot)
    {
        var data = Data(2, slot);
        Assert.True(Slots.SaveManual(3, data));
        Assert.True(Slots.Read(3, out var restored, out _));
        Assert.Equal(data, restored);
    }

    [Fact]
    public void ContinueUsesTheNewestValidGenerationWithoutRepairingOrTouchingOtherSlots()
    {
        Assert.True(Slots.SaveManual(1, Data(1)));
        Assert.True(Slots.SaveManual(1, Data(3)));
        Assert.True(Slots.Autosave(Data(2)));
        string first = PathOf("courtyard");
        File.WriteAllText(first, "broken");
        DateTime t = DateTime.UtcNow.AddDays(-1);
        File.SetLastWriteTimeUtc(first + ".bak", t);
        File.SetLastWriteTimeUtc(PathOf("courtyard-auto"), t.AddMinutes(5));
        Assert.True(Slots.Latest(out var value, out bool backup));
        Assert.Equal(Data(2), value);
        Assert.False(backup);
        Assert.Contains("backup", Slots.Label(1));
        File.WriteAllText(PathOf("courtyard-auto"), "invalid");
        Assert.True(Slots.Latest(out value, out backup, out int recoveredSlot));
        Assert.Equal(1, recoveredSlot);
        Assert.True(backup);
        Assert.Equal(Data(1), value);
        Assert.Equal("broken", File.ReadAllText(first));
        File.WriteAllText(first + ".bak", "bad");
        Assert.False(Slots.Latest(out _, out _));
        Assert.Contains("damaged", Slots.Label(1));
        Assert.Contains("empty", Slots.Label(2));
    }

    [Fact]
    public void LegacyCheckpointSurvivesUpgradeAndRecovery()
    {
        Directory.CreateDirectory(root);
        string first = PathOf("courtyard");
        using (var writer = new BinaryWriter(File.Create(first)))
        {
            writer.Write(0x314D564B);
            writer.Write(2);
            writer.Write(~2);
        }
        var bytes = File.ReadAllBytes(first);
        Assert.True(Slots.Read(1, out var old, out _));
        Assert.Equal(new MissionSnapshot(2), old);
        Assert.Equal(bytes, File.ReadAllBytes(first));
        Assert.True(Slots.SaveManual(1, Data(3)));
        Assert.Equal(bytes, File.ReadAllBytes(first + ".bak"));
        File.WriteAllText(first, "bad");
        Assert.True(Slots.Read(1, out old, out bool recovered));
        Assert.True(recovered);
        Assert.Equal(new MissionSnapshot(2), old);
    }

    [Fact]
    public void ValidDigestCannotAuthorizeImpossibleResources()
    {
        Assert.True(Slots.SaveManual(1, Data(2)));
        var first = PathOf("courtyard");
        var original = File.ReadAllBytes(first);
        void Reject(int offset, byte[] bytes)
        {
            var damaged = (byte[])original.Clone();
            bytes.CopyTo(damaged, offset);
            using (var sha = SHA256.Create()) sha.ComputeHash(damaged, 0, 21).CopyTo(damaged, 21);
            File.WriteAllBytes(first, damaged);
            Assert.False(Slots.Read(1, out _, out _));
        }
        byte[] invalid = { 4, 5, 9, 41, 31, 241, 13, 8, 2 };
        for (int i = 0; i < invalid.Length; i++) Reject(4 + i, new[] { invalid[i] });
        foreach (double hp in new[] { double.NaN, double.PositiveInfinity, -1, 0, 100.001 })
            Reject(13, BitConverter.GetBytes(hp));
    }

    [Fact]
    public void GuardInvalidIndicesAndDisabledProfiles()
    {
        var disabled = new MissionSlots(null);
        Assert.False(disabled.Autosave(Data(1)));
        Assert.False(disabled.SaveManual(1, Data(1)));
        Assert.False(disabled.Latest(out _, out _));
        foreach (int index in new[] { -1, 4, int.MaxValue })
        {
            Assert.False(Slots.SaveManual(index, Data(2)));
            Assert.False(Slots.Read(index, out _, out _));
            Assert.Equal("Unavailable", Slots.Label(index));
        }
        Assert.False(Slots.SaveManual(1, default));
        Assert.False(Slots.SaveManual(1, Data(1, -1)));
        Assert.False(Directory.Exists(root));
    }
}
