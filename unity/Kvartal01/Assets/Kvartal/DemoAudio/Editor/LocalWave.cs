using System;
using System.IO;

namespace Kvartal.DemoAudio.Editor
{
    // Preflight for the exact source format shared by the six current repository clips.
    internal static class LocalWave
    {
        internal static void RequireMonoPcm16(Stream stream)
        {
            const uint Riff = 0x46464952, Wave = 0x45564157, Fmt = 0x20746D66, Data = 0x61746164;
            const long Limit = 16 * 1024 * 1024;
            if (stream.Length < 44 || stream.Length > Limit) throw Invalid();
            using (var r = new BinaryReader(stream, System.Text.Encoding.ASCII, true))
            {
                if (r.ReadUInt32() != Riff) throw Invalid();
                long end = r.ReadUInt32() + 8L;
                if (end != stream.Length || r.ReadUInt32() != Wave) throw Invalid();
                bool format = false, samples = false;
                while (stream.Position + 8 <= end)
                {
                    uint id = r.ReadUInt32(), size = r.ReadUInt32();
                    long next = stream.Position + size + (size & 1);
                    if (next > end) throw Invalid();
                    if (id == Fmt)
                    {
                        if (format || size < 16 || r.ReadUInt16() != 1 || r.ReadUInt16() != 1) throw Invalid();
                        uint rate = r.ReadUInt32(), bytesPerSecond = r.ReadUInt32();
                        if (rate < 8000 || rate > 192000 || bytesPerSecond != rate * 2 ||
                            r.ReadUInt16() != 2 || r.ReadUInt16() != 16) throw Invalid();
                        format = true;
                    }
                    else if (id == Data)
                    {
                        if (!format || samples || size == 0 || (size & 1) != 0) throw Invalid();
                        samples = true;
                    }
                    stream.Position = next;
                }
                if (!format || !samples || stream.Position != end) throw Invalid();
            }
        }

        static InvalidDataException Invalid() => new InvalidDataException("Expected a valid mono 16-bit PCM WAV file no larger than 16 MiB.");
    }
}
