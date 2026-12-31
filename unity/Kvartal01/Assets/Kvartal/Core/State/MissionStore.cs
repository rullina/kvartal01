using System;
using System.Diagnostics;
using System.IO;
using System.Security;
using System.Security.Cryptography;

namespace Kvartal.Core.State
{
    /// <summary>One validated courtyard save with a separate last-good generation.</summary>
    public sealed class MissionStore
    {
        const int Legacy = 0x314D564B, Current = 0x324D564B; // KVM1, KVM2
        const int Payload = 4 + 9 + 8, Digest = 32;
        readonly string path;

        public MissionStore(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            try { this.path = Path.GetFullPath(path); }
            catch (Exception e) when (FileError(e)) { }
        }

        public bool Exists => path != null && (File.Exists(path) || File.Exists(path + ".bak"));

        public bool TryLoad(out int checkpoint, out bool recovered)
        {
            bool ok = TryRead(out var value, out recovered, out _);
            checkpoint = ok ? value.Checkpoint : MissionRun.Start;
            return ok;
        }

        public bool TryRead(out MissionSnapshot value, out bool recovered, out DateTime writtenUtc)
        {
            recovered = false;
            value = default;
            writtenUtc = default;
            if (path == null) return false;
            try { if (Read(path, out value, out writtenUtc)) return true; }
            catch (Exception e) when (FileError(e)) { }
            try { recovered = Read(path + ".bak", out value, out writtenUtc); }
            catch (Exception e) when (FileError(e)) { }
            return recovered;
        }

        public bool TrySave(int checkpoint) => TrySave(new MissionSnapshot(checkpoint));

        // One synchronous save per probe. Report only completed saves.
        public sealed class SaveProbe
        {
            long last;
            public double Prepare, Encode, Hash, Write, Flush, Verify, Publish, Cleanup;

            internal double Lap()
            {
                long now = Stopwatch.GetTimestamp();
                long elapsed = now - last;
                last = now;
                return elapsed * 1000.0 / Stopwatch.Frequency;
            }
        }

        public bool TrySave(MissionSnapshot value) => TrySave(value, null);

        internal bool TrySave(MissionSnapshot value, SaveProbe probe)
        {
            if (path == null || !value.Valid) return false;
            probe?.Lap();
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                if (probe != null) probe.Prepare = probe.Lap();
                var bytes = new byte[Payload + Digest];
                using (var writer = new BinaryWriter(new MemoryStream(bytes)))
                {
                    writer.Write(Current);
                    writer.Write((byte)value.Checkpoint);
                    writer.Write((byte)value.Selected);
                    writer.Write((byte)value.Pistol);
                    writer.Write((byte)value.PistolReserve);
                    writer.Write((byte)value.Rifle);
                    writer.Write((byte)value.RifleReserve);
                    writer.Write((byte)value.Arrows);
                    writer.Write((byte)value.Bolts);
                    writer.Write(value.Loaded);
                    writer.Write(value.Hp);
                }
                if (probe != null) probe.Encode = probe.Lap();
                using (var sha = SHA256.Create()) sha.ComputeHash(bytes, 0, Payload).CopyTo(bytes, Payload);
                if (probe != null) probe.Hash = probe.Lap();
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    if (probe != null) probe.Write = probe.Lap();
                    stream.Flush(true);
                }
                if (probe != null) probe.Flush = probe.Lap();
                if (!Read(temp, out var verified, out _) || !value.Equals(verified)) return false;
                if (probe != null) probe.Verify = probe.Lap();

                // Never rotate a corrupt primary over the last usable backup.
                if (File.Exists(path))
                {
                    string backup = Read(path, out _, out _) ? path + ".bak" : null;
                    File.Replace(temp, path, backup);
                }
                else File.Move(temp, path);
                if (probe != null) probe.Publish = probe.Lap();
                return true;
            }
            catch (Exception e) when (FileError(e)) { return false; }
            finally
            {
                try { File.Delete(temp); }
                catch (Exception e) when (FileError(e)) { }
                if (probe != null) probe.Cleanup = probe.Lap();
            }
        }

        static bool Read(string file, out MissionSnapshot value, out DateTime writtenUtc)
        {
            value = default;
            writtenUtc = default;
            if (!File.Exists(file)) return false;
            using (var stream = File.OpenRead(file))
            using (var reader = new BinaryReader(stream))
            {
                MissionSnapshot decoded;
                if (stream.Length == 12)
                {
                    if (reader.ReadInt32() != Legacy) return false;
                    int checkpoint = reader.ReadInt32();
                    if (reader.ReadInt32() != ~checkpoint) return false;
                    decoded = new MissionSnapshot(checkpoint);
                }
                else
                {
                    if (stream.Length != Payload + Digest) return false;
                    byte[] bytes = reader.ReadBytes(Payload + Digest);
                    if (bytes.Length != Payload + Digest) return false;
                    using (var sha = SHA256.Create())
                    {
                        var hash = sha.ComputeHash(bytes, 0, Payload);
                        for (int i = 0; i < Digest; i++) if (hash[i] != bytes[Payload + i]) return false;
                    }
                    using (var data = new BinaryReader(new MemoryStream(bytes)))
                    {
                        if (data.ReadInt32() != Current) return false;
                        int checkpoint = data.ReadByte(), selected = data.ReadByte();
                        int pistol = data.ReadByte(), pistolReserve = data.ReadByte();
                        int rifle = data.ReadByte(), rifleReserve = data.ReadByte();
                        int arrows = data.ReadByte(), bolts = data.ReadByte(), loaded = data.ReadByte();
                        if (loaded > 1) return false;
                        decoded = new MissionSnapshot(checkpoint, selected, pistol, pistolReserve, rifle,
                            rifleReserve, arrows, bolts, loaded == 1, data.ReadDouble());
                    }
                }
                if (!decoded.Valid) return false;
                writtenUtc = File.GetLastWriteTimeUtc(file);
                value = decoded;
                return true;
            }
        }

        static bool FileError(Exception e) => e is IOException || e is UnauthorizedAccessException ||
            e is SecurityException || e is ArgumentException || e is NotSupportedException || e is CryptographicException;
    }
}
