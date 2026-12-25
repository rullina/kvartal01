using System;

namespace Kvartal.Sound
{
    /// <summary>Mix bus output volume and low-pass filter (Buses.apply_mix).</summary>
    public struct MixOutput
    {
        public double VolumeDb;
        public bool LowpassEnabled;
        /// <summary>Low-pass cutoff. Use 20000 when disabled (Godot keeps the previous value, which is inaudible).</summary>
        public double CutoffHz;
    }

    /// <summary>
    /// Voice ducking (duck) and concussion with ringing ears (muffle, ring) from sound.gd and buses.gd.
    /// The adapter calls Update once per frame and writes results to exposed AudioMixer parameters.
    /// </summary>
    public sealed class MixController
    {
        public const double RingSeconds = 2.5;
        public const double DuckAttackPerSecond = 32.0;
        public const double DuckReleasePerSecond = 2.5;
        public const double DuckDb = -16.0;
        public const double MuffleDb = -12.0;
        public const double LowpassThreshold = 0.01;
        public const double LowpassMaxHz = 20000.0;
        public const double LowpassMuffleBase = 0.02;
        public const double MinConcussion = 0.05;

        double ringStrength;
        double ringLeft;

        /// <summary>World audio ducking during speech, 0..1.</summary>
        public double Duck { get; private set; }

        /// <summary>Concussion intensity, 0..1 (world only).</summary>
        public double Muffle { get; private set; }

        /// <summary>While ringing, the adapter loops "tinnitus" on the UI bus.</summary>
        public bool RingActive { get { return ringLeft > 0.0; } }

        /// <summary>Ringing loop volume in dB. Valid only while RingActive.</summary>
        public double RingVolumeDb
        {
            get { return LinearToDb(Math.Max(0.0001, Muffle)) - 16.0 - 8.0 * Duck; }
        }

        /// <summary>Apply concussion of strength k. Ignore values below 0.05. Return true to start or restart ringing.</summary>
        public bool Concussion(double k)
        {
            if (k < MinConcussion) return false;
            ringStrength = Math.Max(Muffle, Clamp(k, 0.0, 1.0));
            ringLeft = RingSeconds;
            UpdateRing(0.0);
            return true;
        }

        /// <summary>Reset state for a new attempt.</summary>
        public void Reset()
        {
            Duck = 0.0; Muffle = 0.0; ringStrength = 0.0; ringLeft = 0.0;
        }

        /// <param name="dt">Game frame duration in seconds, scaled by time_scale.</param>
        /// <param name="timeScale">Game time scale. Audio runs in real time.</param>
        /// <param name="talking">Yarik's voice is playing.</param>
        public MixOutput Update(double dt, double timeScale, bool talking)
        {
            double seconds = dt / Math.Max(timeScale, 0.001);
            Duck = MoveToward(Duck, talking ? 1.0 : 0.0, seconds * (talking ? DuckAttackPerSecond : DuckReleasePerSecond));
            UpdateRing(seconds);
            return Apply(Duck, Muffle);
        }

        /// <summary>Buses.apply_mix sets Mix volume to −16·duck − 12·muffle and enables the low-pass filter when muffle > 0.01.</summary>
        public static MixOutput Apply(double duck, double muffle)
        {
            bool on = muffle > LowpassThreshold;
            return new MixOutput
            {
                VolumeDb = DuckDb * duck + MuffleDb * muffle,
                LowpassEnabled = on,
                CutoffHz = on ? LowpassMaxHz * Math.Pow(LowpassMuffleBase, muffle) : LowpassMaxHz,
            };
        }

        void UpdateRing(double dt)
        {
            if (ringLeft <= 0.0) return;
            ringLeft = Math.Max(0.0, ringLeft - dt);
            Muffle = ringStrength * SmoothStep(0.0, 2.0, ringLeft);
        }

        public static double SmoothStep(double a, double b, double x)
        {
            double t = Clamp((x - a) / (b - a), 0.0, 1.0);
            return t * t * (3.0 - 2.0 * t);
        }

        static double MoveToward(double from, double to, double delta)
        {
            if (Math.Abs(to - from) <= delta) return to;
            return from + Math.Sign(to - from) * delta;
        }

        static double LinearToDb(double lin) { return 20.0 * Math.Log10(lin); }
        static double Clamp(double v, double lo, double hi) { return v < lo ? lo : (v > hi ? hi : v); }
    }
}
