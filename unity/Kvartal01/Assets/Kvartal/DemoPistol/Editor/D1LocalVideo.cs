using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
#endif

namespace Kvartal.DemoPistol.Editor
{
    // One MJPEG frame per captured PNG, millisecond timecodes, no network or external tools.
    public static class D1LocalVideo
    {
#if UNITY_EDITOR
        [MenuItem("Kvartal/D1/Encode local evidence (no upload)")]
        public static void ChooseEvidence()
        {
            string folder = EditorUtility.OpenFolderPanel("Select local D1Evidence folder", Application.dataPath, "D1Evidence");
            if (string.IsNullOrEmpty(folder)) return;
            foreach (string prefix in new[] { "shot", "reload" })
                if (File.Exists(Path.Combine(folder, prefix + ".ffconcat"))) Encode(folder, prefix);
        }

        public static void Encode(string folder, string prefix)
        {
            var times = Durations(folder, prefix);
            var frames = new List<byte[]>();
            int width = 0, height = 0;
            for (int i = 0; i < times.Length; ++i)
            {
                var tex = new Texture2D(2, 2, TextureFormat.RGB24, false);
                try
                {
                    if (!ImageConversion.LoadImage(tex, File.ReadAllBytes(Path.Combine(folder, $"{prefix}-{i:000}.png"))))
                        throw new InvalidDataException("D1 PNG did not decode.");
                    if (i == 0) { width = tex.width; height = tex.height; }
                    if (tex.width != width || tex.height != height) throw new InvalidDataException("D1 frame size changed.");
                    frames.Add(ImageConversion.EncodeToJPG(tex, 92));
                }
                finally { UnityEngine.Object.DestroyImmediate(tex); }
            }
            byte[] video = Mux(width, height, frames, times);
            string path = Path.Combine(folder, prefix + ".mkv");
            using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write)) stream.Write(video, 0, video.Length);
            byte[] written = File.ReadAllBytes(path);
            int decoded = Verify(written, width, height, times, (jpg, w, h) =>
            {
                var tex = new Texture2D(2, 2, TextureFormat.RGB24, false);
                try { return ImageConversion.LoadImage(tex, jpg) && tex.width == w && tex.height == h; }
                finally { UnityEngine.Object.DestroyImmediate(tex); }
            });
            using (var sha = System.Security.Cryptography.SHA256.Create())
            {
                string hash = BitConverter.ToString(sha.ComputeHash(written)).Replace("-", "").ToLowerInvariant();
                Debug.Log($"KV-D1 LOCAL VIDEO prefix={prefix} codec=mjpeg frames={decoded} duration_ms={Total(times)} decoded={decoded} size={width}x{height} sha256={hash} readback=unity-imageconversion ffprobe={Probe(folder, prefix, width, height, decoded, Total(times))}");
            }
        }
        // Supplement the on-disk parser/decoder only when this computer already has ffprobe.
        // Fixed local executable and allowlisted basename; no shell, downloads, URLs, or uploads.
        static string Probe(string folder, string prefix, int width, int height, int frames, int durationMs)
        {
            if (Application.platform != RuntimePlatform.LinuxEditor || !File.Exists("/usr/bin/ffprobe")) return "not-installed";
            var start = new System.Diagnostics.ProcessStartInfo {
                FileName = "/usr/bin/ffprobe", WorkingDirectory = folder,
                UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true,
                Arguments = "-v error -select_streams v:0 -count_frames -show_entries stream=codec_name,width,height,nb_read_frames:format=duration -of default=nw=1 " + prefix + ".mkv"
            };
            using (var proc = System.Diagnostics.Process.Start(start))
            {
                if (!proc.WaitForExit(20000)) { proc.Kill(); throw new IOException("D1 ffprobe timed out."); }
                var values = new Dictionary<string,string>();
                foreach (var line in proc.StandardOutput.ReadToEnd().Split('\n'))
                {
                    int eq = line.IndexOf('=');
                    if (eq > 0) values[line.Substring(0, eq)] = line.Substring(eq + 1).Trim();
                }
                if (proc.ExitCode != 0 || values["codec_name"] != "mjpeg" ||
                    int.Parse(values["width"], CultureInfo.InvariantCulture) != width ||
                    int.Parse(values["height"], CultureInfo.InvariantCulture) != height ||
                    int.Parse(values["nb_read_frames"], CultureInfo.InvariantCulture) != frames ||
                    Math.Abs(1000 * double.Parse(values["duration"], CultureInfo.InvariantCulture) - durationMs) > 2)
                    throw new InvalidDataException("D1 ffprobe disagrees with saved local clip.");
            }
            return "pass";
        }

#endif
        public static int[] Durations(string folder, string prefix)
        {
            if (prefix != "shot" && prefix != "reload") throw new ArgumentException("Expected shot or reload.", nameof(prefix));
            var lines = File.ReadAllLines(Path.Combine(folder, prefix + ".ffconcat"));
            if (lines.Length != 34 || lines[0] != "ffconcat version 1.0" || lines[33] != $"file {prefix}-015.png")
                throw new InvalidDataException("Expected a complete 16-frame D1 concat manifest.");
            var times = new int[16];
            double clock = 0;
            int previous = 0;
            for (int i = 0; i < 16; ++i)
            {
                var duration = lines[2 + 2 * i];
                if (lines[1 + 2 * i] != $"file {prefix}-{i:000}.png" ||
                    !duration.StartsWith("duration ", StringComparison.Ordinal) ||
                    !double.TryParse(duration.Substring(9), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double sec) ||
                    !(sec >= .001 && sec <= 10))
                    throw new InvalidDataException("Invalid D1 manifest frame or duration.");
                clock += sec * 1000;
                int next = (int)Math.Round(clock, MidpointRounding.AwayFromZero);
                times[i] = next - previous;
                previous = next;
            }
            return times;
        }

        static int Total(IReadOnlyList<int> values)
        {
            int sum = 0;
            foreach (int i in values) sum = checked(sum + i);
            return sum;
        }

        public static byte[] Mux(int width, int height, IReadOnlyList<byte[]> frames, IReadOnlyList<int> milliseconds)
        {
            if (width <= 0 || height <= 0 || width > 4096 || height > 4096 || frames.Count != 16 || milliseconds.Count != frames.Count)
                throw new ArgumentException("Expected sixteen equal-sized D1 frames.");
            byte[] header = Box(0x1A45DFA3, Num(0x4286, 1), Num(0x42F7, 1), Num(0x42F2, 4), Num(0x42F3, 8),
                Str(0x4282, "matroska"), Num(0x4287, 4), Num(0x4285, 2));
            byte[] duration = BitConverter.GetBytes((double)Total(milliseconds));
            if (BitConverter.IsLittleEndian) Array.Reverse(duration);
            byte[] info = Box(0x1549A966, Num(0x2AD7B1, 1000000), Box(0x4489, duration), Str(0x4D80, "Kvartal D1"), Str(0x5741, "Kvartal D1"));
            byte[] video = Box(0xE0, Num(0xB0, width), Num(0xBA, height));
            // Matroska V_MS/VFW/FOURCC with BITMAPINFOHEADER.
            byte[] codec;
            using (var ms = new MemoryStream())
            using (var writer = new BinaryWriter(ms))
            {
                writer.Write(40); writer.Write(width); writer.Write(height);
                writer.Write((short)1); writer.Write((short)24);
                writer.Write(Encoding.ASCII.GetBytes("MJPG"));
                for (int n = 0; n < 5; n++) writer.Write(0);
                codec = ms.ToArray();
            }
            byte[] tracks = Box(0x1654AE6B, Box(0xAE, Num(0xD7, 1), Num(0x73C5, 1), Num(0x83, 1), Num(0x9C, 0),
                Str(0x86, "V_MS/VFW/FOURCC"), Box(0x63A2, codec), video));
            var segment = new List<byte[]> { info, tracks };
            int clock = 0;
            for (int i = 0; i < frames.Count; ++i)
            {
                byte[] jpg = frames[i];
                int ms = milliseconds[i];
                if (jpg == null || jpg.Length < 4 || jpg.Length > 4000000 || jpg[0] != 255 || jpg[1] != 216 ||
                    jpg[jpg.Length - 2] != 255 || jpg[jpg.Length - 1] != 217 || ms < 1 || ms > 10000)
                    throw new InvalidDataException("Invalid D1 JPG frame or timecode.");
                byte[] block = Box(0xA1, new byte[] { 0x81, 0, 0, 0 }, jpg);
                segment.Add(Box(0x1F43B675, Num(0xE7, clock), Box(0xA0, block, Num(0x9B, ms))));
                clock += ms;
            }
            byte[] body = Box(0x18538067, segment.ToArray());
            using (var ms = new MemoryStream(header.Length + body.Length))
            {
                ms.Write(header, 0, header.Length); ms.Write(body, 0, body.Length);
                return ms.ToArray();
            }
        }

        // A separate readback parser traverses the actual container from disk.
        public static int Verify(byte[] file, int width, int height, IReadOnlyList<int> milliseconds,
            Func<byte[], int, int, bool> decode)
        {
            var top = Read(file, 0, file.Length);
            if (top.Count != 2 || top[0].Id != 0x1A45DFA3 || top[1].Id != 0x18538067)
                throw new InvalidDataException("Invalid D1 Matroska header.");
            var segment = Read(file, top[1].Start, top[1].End);
            if (segment.Count != 2 + milliseconds.Count || milliseconds.Count != 16)
                throw new InvalidDataException("D1 video frame count mismatch.");
            var info = Children(file, segment[0], 0x1549A966);
            var duration = Find(info, 0x4489);
            if (duration.End - duration.Start != 8 || UInt(file, Find(info, 0x2AD7B1)) != 1000000 ||
                BitConverter.Int64BitsToDouble(UInt(file, duration)) != Total(milliseconds))
                throw new InvalidDataException("D1 video container duration mismatch.");
            var tracks = Children(file, segment[1], 0x1654AE6B);
            var track = Children(file, Find(tracks, 0xAE), 0xAE);
            var video = Children(file, Find(track, 0xE0), 0xE0);
            if (UInt(file, Find(video, 0xB0)) != width || UInt(file, Find(video, 0xBA)) != height)
                throw new InvalidDataException("D1 video dimensions mismatch.");
            int clock = 0;
            for (int i = 0; i < milliseconds.Count; ++i)
            {
                var cluster = Children(file, segment[2 + i], 0x1F43B675);
                var group = Children(file, Find(cluster, 0xA0), 0xA0);
                if (cluster.Count != 2 || group.Count != 2 || UInt(file, Find(cluster, 0xE7)) != clock ||
                    UInt(file, Find(group, 0x9B)) != milliseconds[i])
                    throw new InvalidDataException($"D1 frame {i} timing mismatch.");
                var block = Find(group, 0xA1);
                int length = block.End - block.Start;
                if (length < 8 || file[block.Start] != 0x81 || file[block.Start + 1] != 0 ||
                    file[block.Start + 2] != 0 || file[block.Start + 3] != 0)
                    throw new InvalidDataException($"D1 frame {i} invalid block.");
                var jpg = new byte[length - 4];
                Buffer.BlockCopy(file, block.Start + 4, jpg, 0, jpg.Length);
                if (!decode(jpg, width, height)) throw new InvalidDataException($"D1 frame {i} did not decode.");
                clock += milliseconds[i];
            }
            return milliseconds.Count;
        }

        readonly struct Element
        {
            public readonly long Id;
            public readonly int Start, End;
            public Element(long id, int start, int end) { Id = id; Start = start; End = end; }
        }

        static List<Element> Children(byte[] file, Element parent, long id)
        {
            if (parent.Id != id) throw new InvalidDataException("Unexpected Matroska element.");
            return Read(file, parent.Start, parent.End);
        }

        static Element Find(List<Element> elements, long id)
        {
            Element match = default;
            foreach (var e in elements)
                if (e.Id == id)
                {
                    if (match.Id == id) throw new InvalidDataException("Duplicate Matroska element.");
                    match = e;
                }
            if (match.Id != id) throw new InvalidDataException("Missing Matroska element.");
            return match;
        }

        static long UInt(byte[] bytes, Element e)
        {
            if (e.End - e.Start > 8) throw new InvalidDataException("Matroska integer too long.");
            long v = 0;
            for (int i = e.Start; i < e.End; ++i) v = (v << 8) | bytes[i];
            return v;
        }

        static List<Element> Read(byte[] file, int offset, int end)
        {
            var elements = new List<Element>();
            while (offset < end)
            {
                long id = Var(file, ref offset, end, false);
                long length = Var(file, ref offset, end, true);
                if (length > end - offset) throw new InvalidDataException("Truncated Matroska element.");
                int next = offset + (int)length;
                elements.Add(new Element(id, offset, next));
                offset = next;
            }
            return elements;
        }

        static long Var(byte[] bytes, ref int index, int end, bool removeMarker)
        {
            if (index >= end) throw new InvalidDataException("Truncated Matroska integer.");
            int first = bytes[index++];
            int mask = 128, len = 1;
            while (mask != 0 && (first & mask) == 0) { mask >>= 1; ++len; }
            if (mask == 0 || len - 1 > end - index || (!removeMarker && len > 4))
                throw new InvalidDataException("Invalid Matroska integer.");
            long value = removeMarker ? (first & (mask - 1)) : first;
            for (int i = 1; i < len; ++i) value = (value << 8) | bytes[index++];
            if (removeMarker && value == (1L << (7 * len)) - 1)
                throw new InvalidDataException("Indefinite Matroska element size not expected.");
            return value;
        }

        static byte[] Big(long n, int len)
        {
            var bytes = new byte[len];
            for (int i = len - 1; i >= 0; --i) { bytes[i] = (byte)n; n >>= 8; }
            return bytes;
        }

        static int Bytes(long n)
        {
            int len = 1;
            while ((n >>= 8) > 0) ++len;
            return len;
        }

        static byte[] Num(long id, int n) => Box(id, Big(n, Bytes(n)));
        static byte[] Str(long id, string s) => Box(id, Encoding.UTF8.GetBytes(s));
        static byte[] Box(long id, params byte[][] parts)
        {
            int size = 0;
            foreach (var part in parts) size = checked(size + part.Length);
            int len = 1;
            while (size >= (1L << (7 * len)) - 1) ++len;
            byte[] tag = Big(id, Bytes(id)), length = Big(size + (1L << (7 * len)), len);
            using (var memory = new MemoryStream(tag.Length + len + size))
            {
                memory.Write(tag, 0, tag.Length); memory.Write(length, 0, len);
                foreach (var part in parts) memory.Write(part, 0, part.Length);
                return memory.ToArray();
            }
        }
    }
}
