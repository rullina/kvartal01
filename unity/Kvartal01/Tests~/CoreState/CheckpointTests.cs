using System.Collections.Generic;
using System.IO;
using Kvartal.Core.State;
using Xunit;

namespace Kvartal.Core.State.Tests
{
    /// <summary>Covers tests/checkpoint.gd for slot reads, writes, corruption and validation.</summary>
    public class CheckpointTests
    {
        public static CheckpointData Sample(string id = "stairs")
        {
            var d = new CheckpointData
            {
                Id = id,
                Phase = id == "yard" || id == "stairs" ? "sandbox" : id == "roof" ? "intro" : id == "call" ? "wave1" :
                        id == "heli" ? "heli1" : id == "hatch" ? "heli2" : "school",
                Stage = id == "run" || id == "defense" ? id : "none",
                Wave = id == "defense" ? 1 : 0,
                Stats = new ChapterStats { Seconds = 12.5, Distance = 5.0, Damage = 27.0, Deaths = 1 },
                Sky = 0.25, Position = new Vec3(10f, 1.85f, 6.5f), Yaw = 0.4, Pitch = -0.1, Hp = 73.0,
                Crouch = 0.0, Prone = 0.0,
                Selected = "pm",
                Hatch = false, Lid = true,
                Yarik = Xform.At(new Vec3(1, 2, 3)), Car = Xform.Identity,
            };
            d.Inventory["ak"] = new Vec2i(13, 90);
            d.Inventory["pm"] = new Vec2i(4, 11);
            d.Doors[new Vec3(3, 1, 2)] = new Vec2(0f, 85f);
            d.Doors[new Vec3(-4, 1, 2)] = new Vec2(-1.5f, 40f);
            return d;
        }

        static string Slot() => Path.Combine(Path.GetTempPath(), "kv-slot-" + Path.GetRandomFileName());

        [Fact]
        public void Write_then_read_returns_every_field()
        {
            string path = Slot();
            var data = Sample();
            Assert.Equal(StoreResult.Ok, CheckpointStore.Write(data, path));
            var saved = CheckpointStore.Read(path);
            Assert.NotNull(saved);
            Assert.Equal(data, saved);
            data.Stats.Deaths = 2;                              // slot stats are independent
            Assert.Equal(1, saved.Stats.Deaths);
            File.Delete(path);
        }

        [Fact]
        public void Bad_update_keeps_old_slot_and_damaged_slot_is_rejected()
        {
            string path = Slot();
            var good = Sample();
            Assert.Equal(StoreResult.Ok, CheckpointStore.Write(good, path));
            var broken = Sample(); broken.Doors.Clear(); broken.Lid = false;
            Assert.Equal(StoreResult.Ok, CheckpointStore.Write(broken, path));   // replace slot
            var invalid = Sample(); invalid.Hp = double.NaN;
            Assert.Equal(StoreResult.InvalidData, CheckpointStore.Write(invalid, path));
            Assert.Equal(broken, CheckpointStore.Read(path));                    // invalid update preserves slot
            Assert.False(File.Exists(path + ".tmp"));

            byte[] bytes = File.ReadAllBytes(path);
            bytes[36] ^= 1;                                                       // flip a data bit as in the Godot test
            File.WriteAllBytes(path, bytes);
            Assert.Null(CheckpointStore.Read(path));
            File.Delete(path);
        }

        [Fact]
        public void Missing_short_and_oversized_files_are_rejected()
        {
            string path = Slot();
            Assert.Null(CheckpointStore.Read(path));
            File.WriteAllBytes(path, new byte[10]);
            Assert.Null(CheckpointStore.Read(path));
            File.WriteAllBytes(path, new byte[CheckpointStore.Limit + 1]);
            Assert.Null(CheckpointStore.Read(path));
            File.Delete(path);
        }

        [Fact]
        public void Truncated_payload_with_valid_hash_is_rejected()
        {
            byte[] full = CheckpointStore.Encode(Sample());
            using (var sha = System.Security.Cryptography.SHA256.Create())
            {
                var payload = new byte[full.Length - 32 - 5];
                System.Array.Copy(full, 32, payload, 0, payload.Length);
                var cut = new byte[32 + payload.Length];
                System.Array.Copy(sha.ComputeHash(payload), cut, 32);
                System.Array.Copy(payload, 0, cut, 32, payload.Length);
                Assert.Null(CheckpointStore.Decode(cut));
            }
        }

        [Theory]
        [InlineData("yard"), InlineData("stairs"), InlineData("roof"), InlineData("call"), InlineData("heli"),
         InlineData("hatch"), InlineData("run"), InlineData("defense")]
        public void Every_chapter_point_validates_and_roundtrips(string id)
        {
            var d = Sample(id);
            Assert.True(CheckpointStore.Valid(d));
            Assert.Equal(d, CheckpointStore.Decode(CheckpointStore.Encode(d)));
            Assert.True(CheckpointStore.Names.ContainsKey(id));
        }

        public static IEnumerable<object[]> Breakers()
        {
            yield return new object[] { "version", (System.Action<CheckpointData>)(d => d.Version = 2) };
            yield return new object[] { "unknown id", (System.Action<CheckpointData>)(d => d.Id = "nowhere") };
            yield return new object[] { "wrong phase", (System.Action<CheckpointData>)(d => d.Phase = "intro") };
            yield return new object[] { "wrong stage", (System.Action<CheckpointData>)(d => d.Stage = "run") };
            yield return new object[] { "hp zero", (System.Action<CheckpointData>)(d => d.Hp = 0) };
            yield return new object[] { "hp over", (System.Action<CheckpointData>)(d => d.Hp = 100.5) };
            yield return new object[] { "pitch", (System.Action<CheckpointData>)(d => d.Pitch = 3.5) };
            yield return new object[] { "wave on non-defense", (System.Action<CheckpointData>)(d => d.Wave = 1) };
            yield return new object[] { "wave out of range", (System.Action<CheckpointData>)(d => d.Wave = 4) };
            yield return new object[] { "crouch", (System.Action<CheckpointData>)(d => d.Crouch = 1.5) };
            yield return new object[] { "sky", (System.Action<CheckpointData>)(d => d.Sky = -0.1) };
            yield return new object[] { "crate", (System.Action<CheckpointData>)(d => d.Crate = "broken") };
            yield return new object[] { "position nan", (System.Action<CheckpointData>)(d => d.Position = new Vec3(float.NaN, 0, 0)) };
            yield return new object[] { "yarik inf", (System.Action<CheckpointData>)(d => d.Yarik = Xform.At(new Vec3(float.PositiveInfinity, 0, 0))) };
            yield return new object[] { "negative stat", (System.Action<CheckpointData>)(d => d.Stats.Damage = -1) };
            yield return new object[] { "negative deaths", (System.Action<CheckpointData>)(d => d.Stats.Deaths = -1) };
            yield return new object[] { "door nan", (System.Action<CheckpointData>)(d => d.Doors[new Vec3(1, 1, 1)] = new Vec2(float.NaN, 0)) };
            yield return new object[] { "unknown weapon", (System.Action<CheckpointData>)(d => d.Inventory["bazooka"] = new Vec2i(1, 1)) };
            yield return new object[] { "negative ammo", (System.Action<CheckpointData>)(d => d.Inventory["ak"] = new Vec2i(-1, 5)) };
            yield return new object[] { "selected missing", (System.Action<CheckpointData>)(d => d.Selected = "rifle") };
        }

        [Theory]
        [MemberData(nameof(Breakers))]
        public void Invalid_slots_are_rejected(string label, System.Action<CheckpointData> breakIt)
        {
            var d = Sample();
            breakIt(d);
            Assert.False(CheckpointStore.Valid(d), label);
            Assert.Equal(StoreResult.InvalidData, CheckpointStore.Write(d, Slot()));
        }

        [Fact]
        public void Defense_requires_wave_and_empty_selection_is_allowed()
        {
            var d = Sample("defense");
            Assert.True(CheckpointStore.Valid(d));
            d.Wave = 0;
            Assert.False(CheckpointStore.Valid(d));
            var e = Sample(); e.Selected = ""; e.Inventory.Clear();
            Assert.True(CheckpointStore.Valid(e));
        }

        [Fact]
        public void Clone_is_deep()
        {
            var a = Sample();
            var b = a.Clone();
            b.Inventory["ak"] = new Vec2i(0, 0);
            b.Doors.Clear();
            b.Stats.Deaths = 9;
            Assert.Equal(13, a.Inventory["ak"].X);
            Assert.Equal(2, a.Doors.Count);
            Assert.Equal(1, a.Stats.Deaths);
        }
    }
}
