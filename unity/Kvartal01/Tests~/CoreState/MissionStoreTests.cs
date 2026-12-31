using System;
using System.IO;
using Xunit;

namespace Kvartal.Core.State.Tests
{
    public sealed class MissionStoreTests : IDisposable
    {
        readonly string _root = Path.Combine(Path.GetTempPath(), "k01-" + Guid.NewGuid().ToString("N"));
        string Slot => Path.Combine(_root, "saves", "courtyard.save");
        MissionStore Store => new MissionStore(Slot);

        public void Dispose()
        {
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
        }

        void Expect(int expected, bool backup = false)
        {
            Assert.True(Store.TryLoad(out int checkpoint, out bool recovered));
            Assert.Equal(expected, checkpoint);
            Assert.Equal(backup, recovered);
        }

        void ExpectUnavailable()
        {
            Assert.False(Store.TryLoad(out int checkpoint, out bool recovered));
            Assert.Equal(0, checkpoint);
            Assert.False(recovered);
        }

        [Fact]
        public void Each_stage_and_replay_survive_a_fresh_store()
        {
            ExpectUnavailable();
            foreach (int checkpoint in new[] { 0, 1, 2, 3, 0 })
            {
                Assert.True(Store.TrySave(checkpoint));
                Expect(checkpoint);
            }
            File.Delete(Slot);
            Expect(3, true);
        }

        [Fact]
        public void Bad_updates_leave_both_generations_intact()
        {
            Assert.True(Store.TrySave(1));
            Assert.True(Store.TrySave(2));
            Assert.False(Store.TrySave(-1));
            Assert.False(Store.TrySave(4));
            using (File.Open(Slot, FileMode.Open, FileAccess.Read, FileShare.None))
                Assert.False(Store.TrySave(3));
            Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(Slot), "*.tmp"));
            Expect(2);
            File.Delete(Slot);
            Expect(1, true);
        }

        [Fact]
        public void Recovery_is_read_only_and_corrupt_primary_never_replaces_backup()
        {
            Assert.True(Store.TrySave(1));
            Assert.True(Store.TrySave(2));
            File.WriteAllText(Slot, "broken");
            Expect(1, true);
            Assert.Equal("broken", File.ReadAllText(Slot));
            Assert.True(Store.TrySave(3));
            Expect(3);
            File.WriteAllBytes(Slot, new byte[0]);
            Expect(1, true);
            File.WriteAllBytes(Slot + ".bak", new byte[0]);
            ExpectUnavailable();
        }

        [Fact]
        public void Every_single_byte_error_and_wrong_length_is_rejected()
        {
            Assert.True(Store.TrySave(1));
            var bytes = File.ReadAllBytes(Slot);
            for (int i = 0; i < bytes.Length; i++)
            {
                bytes[i] ^= 1;
                File.WriteAllBytes(Slot, bytes);
                ExpectUnavailable();
                bytes[i] ^= 1;
            }
            File.WriteAllBytes(Slot, bytes);
            using (var file = File.OpenWrite(Slot)) file.SetLength(bytes.Length - 1);
            ExpectUnavailable();
            File.WriteAllBytes(Slot, bytes);
            using (var file = File.OpenWrite(Slot)) file.SetLength(CheckpointStore.Limit + 1);
            ExpectUnavailable();
            File.WriteAllBytes(Slot, CheckpointStore.Encode(new CheckpointData { Id = "yard", Phase = "sandbox" }));
            ExpectUnavailable();
        }

        [Theory]
        [InlineData(-1)]
        [InlineData(4)]
        public void Invalid_stage_is_rejected_even_with_matching_check_word(int checkpoint)
        {
            Assert.True(Store.TrySave(2));
            using (var writer = new BinaryWriter(File.OpenWrite(Slot)))
            {
                writer.BaseStream.Position = sizeof(int);
                writer.Write(checkpoint);
                writer.Write(~checkpoint);
            }
            ExpectUnavailable();
        }

        [Fact]
        public void Invalid_paths_fail_without_using_a_default_slot()
        {
            Directory.CreateDirectory(_root);
            foreach (string path in new[] { null, "", " ", "bad\0path", _root })
            {
                var store = new MissionStore(path);
                Assert.False(store.TrySave(0));
                Assert.False(store.TryLoad(out _, out _));
            }
        }
    }
}
