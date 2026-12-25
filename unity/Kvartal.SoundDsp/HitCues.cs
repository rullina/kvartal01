using System;
using System.Collections.Generic;

namespace Kvartal.SoundDsp
{
    /// <summary>16-bit mono PCM, as in Godot's AudioStreamWAV.</summary>
    public sealed class WavData
    {
        public int MixRate;
        public byte[] Data;   // little-endian int16
    }

    /// <summary>
    /// Synthesize hit and damage cues from scripts/sound/hit_cues.gd (rules 6.5 and 12.9) without external files.
    /// Compare each sample with Godot. Allow ±1 LSB for differences between libm implementations of sin and pow.
    /// </summary>
    public static class HitCues
    {
        public const int Rate = 44100;

        /// <summary>Tone component with start and end frequencies, duration, volume and delay.</summary>
        struct Part
        {
            public double F0, F1, Length, Volume, Delay;
            public Part(double f0, double f1, double length, double volume, double delay = 0.0)
            { F0 = f0; F1 = f1; Length = length; Volume = volume; Delay = delay; }
        }

        public static IReadOnlyDictionary<string, WavData> Build()
        {
            return new Dictionary<string, WavData>
            {
                { "hit_tick", Tone(new[] { new Part(2600.0, 2600.0, 0.045, 0.55) }, 0.0, 0.1) },
                { "hit_head", Tone(new[] { new Part(3300.0, 3300.0, 0.04, 0.55), new Part(4400.0, 4400.0, 0.05, 0.5, 0.045) }, 0.0, 0.1) },
                { "hit_kill", Tone(new[] { new Part(2100.0, 2100.0, 0.05, 0.5), new Part(190.0, 70.0, 0.16, 0.9, 0.02) }, 0.0, 0.1) },
                { "hurt_player", Tone(new[] { new Part(110.0, 48.0, 0.22, 0.95) }, 0.35, 0.2) },
            };
        }

        static WavData Tone(Part[] parts, double noise, double noiseLen)
        {
            double total = 0.0;
            foreach (Part p in parts)
                total = Math.Max(total, p.Delay + p.Length);
            total = Math.Max(total, noise > 0.0 ? noiseLen : 0.0);
            int n = (int)(total * Rate) + 64;
            var buf = new float[n];
            foreach (Part p in parts)
            {
                int off = (int)(p.Delay * Rate);
                int len = (int)(p.Length * Rate);
                double ph = 0.0;
                for (int i = 0; i < len; i++)
                {
                    double t = (double)i / len;
                    double f = GdMath.Lerp(p.F0, p.F1, t);
                    ph += 2.0 * Math.PI * f / Rate;
                    double env = Math.Pow(1.0 - t, 2.2) * Math.Min(1.0, i / 24.0);
                    buf[off + i] = (float)(buf[off + i] + Math.Sin(ph) * env * p.Volume);
                }
            }
            if (noise > 0.0)
            {
                var rng = new GodotRandom(7UL);
                double lp = 0.0;
                int len = (int)(noiseLen * Rate);
                for (int i = 0; i < len; i++)
                {
                    double t = (double)i / len;
                    lp += (rng.RandfRange(-1.0f, 1.0f) - lp) * 0.12;
                    buf[i] = (float)(buf[i] + lp * Math.Pow(1.0 - t, 1.6) * noise * 3.0);
                }
            }
            var bytes = new byte[n * 2];
            for (int i = 0; i < n; i++)
            {
                short s = (short)(int)(GdMath.Clamp(buf[i], -1.0, 1.0) * 30000.0);
                bytes[i * 2] = (byte)(s & 0xFF);
                bytes[i * 2 + 1] = (byte)((s >> 8) & 0xFF);
            }
            return new WavData { MixRate = Rate, Data = bytes };
        }
    }
}
