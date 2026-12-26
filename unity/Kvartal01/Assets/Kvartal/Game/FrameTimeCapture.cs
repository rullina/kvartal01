using System;
using System.IO;
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("Kvartal.Game.Tests")]

namespace Kvartal.Game
{
    // One row per second of gameplay, or sooner at the buffer limit and on stop.
    internal sealed class FrameTimeCapture : IDisposable
    {
        readonly float[] samples = new float[2048];
        readonly Action<string> warn;
        readonly string revision;
        StreamWriter log;
        bool ready;
        int count;
        double elapsedMs, totalMs;

        public string Display { get; private set; }
        public string PathLabel { get; private set; }

        public FrameTimeCapture(string directory, string revision, Action<string> warn)
        {
            this.warn = warn;
            this.revision = revision;
            try
            {
                Directory.CreateDirectory(directory);
                PathLabel = Path.Combine(directory, $"frames-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.csv");
                log = new StreamWriter(new FileStream(PathLabel, FileMode.CreateNew, FileAccess.Write, FileShare.Read));
                log.WriteLine("revision,active_ms,frames,fps,mean_ms,p95_ms,max_ms");
                log.Flush();
            }
            catch (Exception e) when (FileError(e)) { DisableLog(e); }
            Display = "F7  |  Measuring...\n" + PathLabel;
        }

        // The interval spans two frames. Both ends must be in active gameplay.
        public void Interrupt() => ready = false;

        public void Sample(float seconds, bool playing)
        {
            bool include = ready && playing;
            ready = playing;
            if (!include || !(seconds > 0) || float.IsInfinity(seconds)) return;

            float ms = seconds * 1000f;
            samples[count++] = ms;
            elapsedMs += ms;
            if (elapsedMs >= 1000 || count == samples.Length) Publish();
        }

        void Publish()
        {
            Array.Sort(samples, 0, count);
            double mean = elapsedMs / count;
            double fps = 1000 / mean;
            float p95 = samples[(count * 95 - 1) / 100];
            float max = samples[count - 1];
            totalMs += elapsedMs;
            if (log != null)
            {
                try
                {
                    log.WriteLine(FormattableString.Invariant(
                        $"{revision},{totalMs:F3},{count},{fps:F2},{mean:F3},{p95:F3},{max:F3}"));
                    log.Flush();
                }
                catch (Exception e) when (FileError(e)) { DisableLog(e); }
            }
            Display = FormattableString.Invariant(
                $"F7  |  {mean:F2} ms avg   {p95:F2} p95   {max:F2} max   {fps:F1} FPS\n{PathLabel}");
            count = 0;
            elapsedMs = 0;
        }

        static bool FileError(Exception e) =>
            e is IOException || e is UnauthorizedAccessException || e is System.Security.SecurityException ||
            e is ArgumentException || e is NotSupportedException;

        void DisableLog(Exception error)
        {
            PathLabel = "CSV unavailable. See Player.log";
            warn("KV-FRAMES " + error.Message);
            CloseLog();
        }

        void CloseLog()
        {
            var writer = log;
            log = null;
            try { writer?.Dispose(); }
            catch (Exception e) when (FileError(e)) { warn("KV-FRAMES " + e.Message); }
        }

        public void Dispose()
        {
            if (count > 0) Publish();
            CloseLog();
        }
    }
}
