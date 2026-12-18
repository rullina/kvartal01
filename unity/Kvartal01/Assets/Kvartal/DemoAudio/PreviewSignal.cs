using System;

namespace Kvartal.DemoAudio
{
    // Original, deliberately synthetic audition material, not field recordings.
    public enum Voice { Ambience, HardStep, GrassStep, GravelStep, Engine, Paved, Loose, Brake }

    public static class PreviewSignal
    {
        public const int Rate = 16000;
        const double Tau = 2 * Math.PI;
        static double At(int i, int seed)
        {
            uint n = unchecked((uint)(i + seed * 65537));
            unchecked { n ^= n >> 16; n *= 0x7feb352du; n ^= n >> 15; n *= 0x846ca68bu; n ^= n >> 16; }
            return (n / (double)uint.MaxValue) * 2 - 1;
        }
        static double Noise(double phase, int cycles, int seed)
        {
            double x = phase * cycles; int l = (int)x;
            double f = x - l; f *= f * (3 - 2 * f);
            double a = At(l % cycles, seed);
            return a + (At((l + 1) % cycles, seed) - a) * f;
        }

        public static float[] Render(Voice voice)
        {
            bool step = voice == Voice.HardStep || voice == Voice.GrassStep || voice == Voice.GravelStep;
            int n = step ? Rate / 5 : Rate * 2;
            var pcm = new float[n];
            int seed = (int)voice + 1;
            for (int i = 0; i < n; i++)
            {
                double p = i / (double)n, t = i / (double)Rate, v;
                if (step)
                {
                    double attack = Math.Min(1, t * 250);
                    double env = attack * Math.Exp(-p * 7) * (1 - p);
                    int colour = voice == Voice.GrassStep ? 620 : voice == Voice.GravelStep ? 970 : 260;
                    v = env * (.45 * Math.Sin(Tau * 86 * t) + .5 * Noise(p, colour, seed));
                }
                else if (voice == Voice.Engine)
                {
                    v = (.40 * Math.Sin(Tau * 43 * t) + .22 * Math.Sin(Tau * 86 * t) +
                         .10 * Math.Sin(Tau * 129 * t)) * (.87 + .13 * Math.Cos(Tau * 5 * t));
                }
                else if (voice == Voice.Ambience)
                    v = (.58 * Noise(p, 350, seed) + .18 * Noise(p, 1900, seed)) * (.76 + .24 * Noise(p, 3, seed));
                else if (voice == Voice.Brake)
                    v = .35 * Math.Sin(Tau * 648 * t + .6 * Math.Sin(Tau * 3 * t)) + .28 * Noise(p, 3900, seed);
                else
                    v = .58 * Noise(p, voice == Voice.Loose ? 1600 : 580, seed) + .18 * Noise(p, 4800, seed);
                pcm[i] = (float)v;
            }
            return pcm;
        }
    }
}
