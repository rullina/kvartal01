using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Kvartal.Core.State
{
    public enum StoreResult { Ok, InvalidData, TooLarge, IoError, Corrupt }

    /// <summary>
    /// Port of scripts/core/checkpoint_store.gd. Validate the slot, prefix data with SHA-256,
    /// write via a temporary file and verify by reading back. The custom format cannot read old Godot var_to_bytes saves.
    /// </summary>
    public static class CheckpointStore
    {
        public const int Version = 1;
        public const int Limit = 1024 * 1024;
        public const string DefaultFile = "checkpoint.save";

        public static readonly IReadOnlyDictionary<string, string> Names = new Dictionary<string, string>
        {
            { "yard", "Block A" }, { "stairs", "Main stairs" }, { "roof", "Roof" },
            { "call", "Reply from the stadium" }, { "heli", "Above the district" }, { "hatch", "Hatch" },
            { "run", "Corridor" }, { "defense", "Room 203" },
            // The courtyard errand of the game build, one id per resumable step.
            { "court-start", "Courtyard" }, { "court-out", "Out of the Niva" },
            { "court-203", "Yarik in Room 203" }, { "court-done", "Errand complete" },
        };

        static readonly Dictionary<string, string> Phase = new Dictionary<string, string>
        {
            { "yard", "sandbox" }, { "stairs", "sandbox" }, { "roof", "intro" }, { "call", "wave1" },
            { "heli", "heli1" }, { "hatch", "heli2" }, { "run", "school" }, { "defense", "school" },
            { "court-start", "sandbox" }, { "court-out", "sandbox" }, { "court-203", "sandbox" }, { "court-done", "sandbox" },
        };

        static readonly string[] Crates = { "none", "falling", "landed", "taken" };
        static readonly string[] Weapons = { "ak", "pm", "rifle", "mg", "rpg" };

        public static string SlotPath = DefaultFile;

        // ---------- Validation ----------

        public static bool Valid(CheckpointData d)
        {
            if (d == null || d.Version != Version || d.Id == null || !Names.ContainsKey(d.Id)) return false;
            if (d.Phase != Phase[d.Id]) return false;
            if (d.Stage != (d.Id == "run" || d.Id == "defense" ? d.Id : "none")) return false;
            if (!d.Yarik.IsFinite || !d.Car.IsFinite) return false;
            if (Array.IndexOf(Crates, d.Crate) < 0) return false;
            if (!d.Position.IsFinite) return false;
            if (d.Stats == null || d.Doors == null || d.Inventory == null) return false;
            foreach (double v in new[] { d.Hp, d.Yaw, d.Pitch, d.Sky, d.Prone, d.Crouch })
                if (!double.IsFinite(v)) return false;
            if (d.Hp <= 0.0 || d.Hp > 100.0 || Math.Abs(d.Pitch) > Math.PI) return false;
            if (d.Wave < 0 || d.Wave > 3) return false;
            if ((d.Id == "defense") != (d.Wave > 0)) return false;
            foreach (double v in new[] { d.Crouch, d.Prone, d.Sky })
                if (v < 0.0 || v > 1.0) return false;
            foreach (double v in new[] { d.Stats.Seconds, d.Stats.Distance, d.Stats.Damage })
                if (!double.IsFinite(v) || v < 0) return false;
            if (d.Stats.Deaths < 0) return false;
            foreach (var door in d.Doors)
                if (!door.Key.IsFinite || !door.Value.IsFinite) return false;
            if (d.Extra == null || d.Extra.Count > 64) return false;
            foreach (var item in d.Extra)
                if (!double.IsFinite(item.Value)) return false;
            foreach (var item in d.Inventory)
            {
                if (Array.IndexOf(Weapons, item.Key) < 0) return false;
                if (item.Value.X < 0 || item.Value.Y < 0) return false;
            }
            return d.Selected != null && (d.Selected == "" || d.Inventory.ContainsKey(d.Selected));
        }

        // ---------- Bytes ----------

        static byte[] Hash(byte[] data, int offset, int count)
        {
            using (var sha = SHA256.Create()) return sha.ComputeHash(data, offset, count);
        }

        public static byte[] Encode(CheckpointData d)
        {
            byte[] payload;
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms, Encoding.UTF8))
            {
                w.Write(d.Version);
                w.Write(d.Id); w.Write(d.Phase); w.Write(d.Stage); w.Write(d.Wave);
                w.Write(d.Stats.Seconds); w.Write(d.Stats.Distance); w.Write(d.Stats.Damage); w.Write(d.Stats.Deaths);
                w.Write(d.Sky); w.Write(d.FreeLayout);
                Put(w, d.Position);
                w.Write(d.Yaw); w.Write(d.Pitch); w.Write(d.Hp); w.Write(d.Crouch); w.Write(d.Prone); w.Write(d.ProneWanted);
                w.Write(d.Inventory.Count);
                foreach (var kv in d.Inventory) { w.Write(kv.Key); w.Write(kv.Value.X); w.Write(kv.Value.Y); }
                w.Write(d.Selected);
                w.Write(d.Doors.Count);
                foreach (var kv in d.Doors) { Put(w, kv.Key); w.Write(kv.Value.X); w.Write(kv.Value.Y); }
                w.Write(d.Hatch); w.Write(d.Lid);
                Put(w, d.Yarik); Put(w, d.Car);
                w.Write(d.Crate);
                if (d.Extra.Count > 0)
                {
                    w.Write(d.Extra.Count);
                    foreach (var kv in d.Extra) { w.Write(kv.Key); w.Write(kv.Value); }
                }
                w.Flush();
                payload = ms.ToArray();
            }
            var result = new byte[32 + payload.Length];
            Array.Copy(Hash(payload, 0, payload.Length), result, 32);
            Array.Copy(payload, 0, result, 32, payload.Length);
            return result;
        }

        /// <summary>Null on length, hash, parsing or validation failure.</summary>
        public static CheckpointData Decode(byte[] bytes)
        {
            if (bytes == null || bytes.Length < 40 || bytes.Length > Limit) return null;
            byte[] digest = Hash(bytes, 32, bytes.Length - 32);
            for (int i = 0; i < 32; i++) if (digest[i] != bytes[i]) return null;
            try
            {
                using (var ms = new MemoryStream(bytes, 32, bytes.Length - 32))
                using (var r = new BinaryReader(ms, Encoding.UTF8))
                {
                    var d = new CheckpointData();
                    d.Version = r.ReadInt32();
                    d.Id = r.ReadString(); d.Phase = r.ReadString(); d.Stage = r.ReadString(); d.Wave = r.ReadInt32();
                    d.Stats = new ChapterStats { Seconds = r.ReadDouble(), Distance = r.ReadDouble(), Damage = r.ReadDouble(), Deaths = r.ReadInt32() };
                    d.Sky = r.ReadDouble(); d.FreeLayout = r.ReadBoolean();
                    d.Position = GetVec3(r);
                    d.Yaw = r.ReadDouble(); d.Pitch = r.ReadDouble(); d.Hp = r.ReadDouble(); d.Crouch = r.ReadDouble();
                    d.Prone = r.ReadDouble(); d.ProneWanted = r.ReadBoolean();
                    int n = r.ReadInt32();
                    if (n < 0 || n > 64) return null;
                    for (int i = 0; i < n; i++) d.Inventory[r.ReadString()] = new Vec2i(r.ReadInt32(), r.ReadInt32());
                    d.Selected = r.ReadString();
                    n = r.ReadInt32();
                    if (n < 0 || n > 4096) return null;
                    for (int i = 0; i < n; i++) d.Doors[GetVec3(r)] = new Vec2(r.ReadSingle(), r.ReadSingle());
                    d.Hatch = r.ReadBoolean(); d.Lid = r.ReadBoolean();
                    d.Yarik = GetXform(r); d.Car = GetXform(r);
                    d.Crate = r.ReadString();
                    if (ms.Position < ms.Length)
                    {
                        n = r.ReadInt32();
                        if (n < 0 || n > 64) return null;
                        for (int i = 0; i < n; i++) d.Extra[r.ReadString()] = r.ReadDouble();
                    }
                    if (ms.Position != ms.Length) return null;
                    return Valid(d) ? d : null;
                }
            }
            catch (Exception) { return null; }
        }

        static void Put(BinaryWriter w, Vec3 v) { w.Write(v.X); w.Write(v.Y); w.Write(v.Z); }
        static Vec3 GetVec3(BinaryReader r) => new Vec3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        static void Put(BinaryWriter w, Xform x) { foreach (float f in x.Basis()) w.Write(f); Put(w, x.Origin); }
        static Xform GetXform(BinaryReader r)
        {
            float[] b = new float[9];
            for (int i = 0; i < 9; i++) b[i] = r.ReadSingle();
            return new Xform(b[0], b[1], b[2], b[3], b[4], b[5], b[6], b[7], b[8], GetVec3(r));
        }

        // ---------- File ----------

        /// <summary>Null for missing, corrupt or invalid slots.</summary>
        public static CheckpointData Read(string path = null)
        {
            path = path ?? SlotPath;
            try
            {
                if (!File.Exists(path)) return null;
                var info = new FileInfo(path);
                if (info.Length < 40 || info.Length > Limit) return null;
                return Decode(File.ReadAllBytes(path));
            }
            catch (Exception) { return null; }
        }

        public static StoreResult Write(CheckpointData data, string path = null)
        {
            path = path ?? SlotPath;
            if (!Valid(data)) return StoreResult.InvalidData;
            byte[] bytes = Encode(data);
            if (bytes.Length > Limit) return StoreResult.TooLarge;
            string tmp = path + ".tmp";
            try
            {
                File.WriteAllBytes(tmp, bytes);
                if (Read(tmp) == null) { File.Delete(tmp); return StoreResult.Corrupt; }
                FileUtil.Replace(tmp, path);
                return StoreResult.Ok;
            }
            catch (Exception) { return StoreResult.IoError; }
        }
    }
}
