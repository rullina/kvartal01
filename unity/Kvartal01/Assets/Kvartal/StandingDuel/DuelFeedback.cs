using System;

namespace Kvartal.Duel
{
    // Both the interactive player and offline mix take the same signal and gain at contact.
    internal readonly struct DuelFeedback
    {
        public readonly float Angle, Volume;
        public readonly int Sound;
        public const int Rate = 24000;

        public DuelFeedback(Notice n)
        {
            bool incoming = n.Actor == 1, block = n.Impact.Result == Result.Block;
            Angle = incoming ? (block ? .38f : Math.Min(1.8f, n.Impact.Force * 1.5f)) : -.25f;
            Sound = (block ? 0 : n.Impact.Zone == Zone.Head ? 2 : 4) + (incoming ? 1 : 0);
            Volume = .18f + .33f * Math.Clamp(n.Impact.Force, 0, 1);
        }

        public static float[] Samples(int type)
        {
            var samples = new float[4320];
            var random = new Random(721 + type);
            float hz = type < 2 ? 216 : type < 4 ? 128 : 84;
            if (type % 2 != 0) hz *= .75f;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)Rate;
                float grit = (float)(random.NextDouble() * 2 - 1);
                samples[i] = .53f * MathF.Exp(-t * 29) * MathF.Sin(6.283f * t * hz * (1.4f - 2.3f * t))
                    + .33f * grit * MathF.Exp(-t * (type < 2 ? 92 : 154));
            }
            return samples;
        }
    }
}
