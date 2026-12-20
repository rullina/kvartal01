using System;
using System.Collections.Generic;

namespace Kvartal.Sound.FootstepPreview
{
    public static class FootstepPreviewSamples
    {
        // Only the existing project-synthesized CC0 files listed in credits/sound.md.
        public static IReadOnlyList<string> Surfaces { get; } = Array.AsReadOnly(new[] { "grass", "metal", "gravel" });

        public static IEnumerable<string> ClipNames()
        {
            foreach (string surface in Surfaces)
                for (int i = 0; i < 4; i++)
                    yield return $"step_{surface}{i}";
        }

        public static float Gain(float db) => (float)Math.Pow(10, Math.Min(db, 0) / 20);
    }
}
