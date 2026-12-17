using System;
using System.IO;
using System.Security.Cryptography;

namespace Kvartal.Route
{
    // Metres in source space. Convert Z only at the Unity boundary (SliceData.Flip).
    public readonly struct Feet
    {
        public readonly float X, Y, Z;
        public Feet(float x, float y, float z) { X = x; Y = y; Z = z; }

        public float DistanceXZ(float x, float z) =>
            (float)Math.Sqrt((X - x) * (X - x) + (Z - z) * (Z - z));
        public override string ToString() => FormattableString.Invariant($"({X:F3}, {Y:F3}, {Z:F3})");
    }

    public enum PointId : byte { Yard = 1, Stairs = 2 }

    public sealed class RouteSave
    {
        // Fixed-size record. No object deserialization or external asset references.
        const int Magic = 0x3152564B; // KVR1
        const int Size = 4 + 1 + 5 * 4 + 3;
        public readonly PointId Id;
        public readonly Feet At;
        public readonly float Yaw, Pitch;
        public readonly bool Visited103;
        public readonly int Door103, Door203;
        public string Name => Id == PointId.Yard ? "Блок А" : "Главная лестница";

        public RouteSave(PointId id, Feet at, float yaw, float pitch, bool visited103, int door103, int door203)
        {
            Id = id;
            At = at;
            Yaw = yaw;
            Pitch = pitch;
            Visited103 = visited103;
            Door103 = door103;
            Door203 = door203;
        }

        bool Valid()
        {
            if (!(Math.Abs(Yaw) <= 360 && Math.Abs(Pitch) <= 85 &&
                Math.Abs(Door103) <= 1 && Math.Abs(Door203) <= 1)) return false;
            if (Id == PointId.Yard)
                return !Visited103 && At.DistanceXZ(15, 20.55f) < .02f && Math.Abs(At.Y - .169f) < .02f;
            return Id == PointId.Stairs && RouteRun.OnFirstFlight(At);
        }

        static byte[] Hash(byte[] bytes)
        {
            using (var h = SHA256.Create()) return h.ComputeHash(bytes);
        }

        public static RouteSave Read(string path)
        {
            try
            {
                using (var r = new BinaryReader(File.OpenRead(path)))
                {
                    if (r.BaseStream.Length != Size + 32) return null;
                    var record = r.ReadBytes(Size);
                    foreach (byte value in Hash(record)) if (r.ReadByte() != value) return null;
                    r.BaseStream.Position = 0;
                    if (r.ReadInt32() != Magic) return null;
                    var point = new RouteSave((PointId)r.ReadByte(),
                        new Feet(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()),
                        r.ReadSingle(), r.ReadSingle(), r.ReadBoolean(), r.ReadSByte(), r.ReadSByte());
                    return point.Valid() ? point : null;
                }
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        // If writing fails the old file stays in place. Retry still uses the in-memory snapshot.
        public bool Write(string path)
        {
            if (!Valid()) return false;
            try
            {
                byte[] record;
                using (var buffer = new MemoryStream())
                using (var w = new BinaryWriter(buffer))
                {
                    w.Write(Magic);
                    w.Write((byte)Id);
                    w.Write(At.X); w.Write(At.Y); w.Write(At.Z);
                    w.Write(Yaw); w.Write(Pitch);
                    w.Write(Visited103);
                    w.Write((sbyte)Door103); w.Write((sbyte)Door203);
                    record = buffer.ToArray();
                }
                string temporary = path + ".tmp";
                using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    stream.Write(record, 0, record.Length);
                    stream.Write(Hash(record), 0, 32);
                    stream.Flush(true);
                }
                if (Read(temporary) == null) return false;
                if (File.Exists(path)) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            catch (NotSupportedException) { return false; }
        }
    }
}
