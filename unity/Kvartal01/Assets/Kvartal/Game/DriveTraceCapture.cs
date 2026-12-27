using System;
using System.Globalization;
using System.IO;

namespace Kvartal.Game
{
    // Paired with the aggregate F7 log. Preserve the order of every sample and physics step,
    // including multiple steps in one render frame and cancellations between frames.
    internal sealed class DriveTraceCapture : IDisposable
    {
        readonly Action<string> warn;
        readonly string revision;
        readonly char[] digits = new char[64];
        StreamWriter log;
        double nextFlush;

        public string PathLabel { get; private set; }

        public DriveTraceCapture(string framesPath, string revision, Action<string> warn)
        {
            this.warn = warn;
            this.revision = revision;
            try
            {
                if (!Path.IsPathRooted(framesPath)) return; // FrameTimeCapture already reported the error.
                PathLabel = Path.ChangeExtension(framesPath, ".drive.csv");
                log = new StreamWriter(new FileStream(PathLabel, FileMode.CreateNew, FileAccess.Write, FileShare.Read));
                log.WriteLine("revision,event,frame,sample_frame,real_ms,fixed_ms,dt_ms,focus,locked,menu,paused,seated,accepted,steer,pedal,brake,speed_mps,cx,cy,cz,car_id");
                log.Flush();
            }
            catch (Exception e) when (FileError(e)) { Stop(e); }
        }

        public void Record(string kind, int frame, int sampleFrame, double realMs, double fixedMs, double deltaMs,
            bool focus, bool locked, bool menu, bool paused, bool seated, bool accepted,
            float steer, float pedal, bool brake, float speed, float x, float y, float z, int carId)
        {
            if (log == null) return;
            try
            {
                log.Write(revision);
                log.Write(',');
                log.Write(kind);
                Number(frame, "F0");
                Number(sampleFrame, "F0");
                Number(realMs);
                Number(fixedMs);
                Number(deltaMs);
                Flag(focus);
                Flag(locked);
                Flag(menu);
                Flag(paused);
                Flag(seated);
                Flag(accepted);
                Number(steer);
                Number(pedal);
                Flag(brake);
                Number(speed);
                Number(x);
                Number(y);
                Number(z);
                Number(carId, "F0");
                log.WriteLine();
                if (realMs >= nextFlush)
                {
                    log.Flush();
                    nextFlush = realMs + 1000d;
                }
            }
            catch (Exception e) when (FileError(e)) { Stop(e); }
        }

        // Avoid boxing and per-row strings while measuring frame times.
        void Number(double value, string format = "F3")
        {
            log.Write(',');
            if (value.TryFormat(digits, out int length, format, CultureInfo.InvariantCulture))
                log.Write(digits, 0, length);
            else log.Write(value.ToString(format, CultureInfo.InvariantCulture));
        }

        void Flag(bool value) => log.Write(value ? ",1" : ",0");

        static bool FileError(Exception e) =>
            e is IOException || e is UnauthorizedAccessException || e is System.Security.SecurityException ||
            e is ArgumentException || e is NotSupportedException;

        void Stop(Exception e)
        {
            PathLabel = null;
            warn("KV-DRIVE " + e.Message);
            Dispose();
        }

        public void Dispose()
        {
            var writer = log;
            log = null;
            try { writer?.Dispose(); }
            catch (Exception e) when (FileError(e)) { warn("KV-DRIVE " + e.Message); }
        }
    }
}
