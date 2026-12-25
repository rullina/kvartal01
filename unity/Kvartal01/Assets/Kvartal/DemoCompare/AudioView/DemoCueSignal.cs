using System;

namespace Kvartal.DemoCompare.AudioView
{
    /// <summary>Original short mono cues; no external recordings, samples or file loads.</summary>
    public static class DemoCueSignal
    {
        public const int SampleRate = 24000;

        public static float[] Render(AudioTone tone)
        {
            double ms, frequency, overtone;
            switch (tone)
            {
                case AudioTone.Action: ms = 75; frequency = 540; overtone = 1.5; break;
                case AudioTone.ContactWood: ms = 95; frequency = 170; overtone = 2.7; break;
                case AudioTone.ContactMetal: ms = 145; frequency = 760; overtone = 2.13; break;
                case AudioTone.ContactDefault: ms = 82; frequency = 275; overtone = 2.4; break;
                default: throw new ArgumentOutOfRangeException(nameof(tone));
            }
            var pcm = new float[(int)(SampleRate * ms / 1000)];
            for (int i = 1; i < pcm.Length - 1; i++)
            {
                double t = (double)i / SampleRate;
                double u = (double)i / (pcm.Length - 1);
                double envelope = Math.Min(1, t / 0.002) * Math.Exp(-4.0 * u) * (1 - u);
                double phase = 2 * Math.PI * frequency * t;
                pcm[i] = (float)(envelope * (0.50 * Math.Sin(phase) + 0.15 * Math.Sin(overtone * phase)));
            }
            return pcm;
        }
    }
}
