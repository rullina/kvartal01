using UnityEngine;

namespace Kvartal.DemoYard.Editor
{
    // One linear URP Lit detail layer for the whole 16.8 x 24.8 m slab. Neutral = 0.5.
    // Breaks up repetition without extra floor meshes, decals, raycasts or runtime work.
    static class RoadWear
    {
        static float Fade(float distance, float radius) => Mathf.Clamp01(1 - Mathf.Abs(distance) / radius);
        static float Box(float x, float z, float w, float d) => Mathf.Max(Mathf.Abs(x) - w, Mathf.Abs(z) - d);

        internal static Texture2D Bake()
        {
            const int w = 768, h = 1152;
            var texture = new Texture2D(w, h, TextureFormat.RGB24, true, true)
                { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            var pixels = new Color32[w * h];
            for (int j = 0; j < h; ++j)
            for (int i = 0; i < w; ++i)
            {
                float x = ((i + .5f) / w - .5f) * 16.8f, z = ((j + .5f) / h - .5f) * 24.8f;
                float grain = Mathf.PerlinNoise(28 + x * 13, z * 13 + 190) - .5f;
                float mottling = Mathf.PerlinNoise(38 + x * 1.26f, z * 1.26f + 50) - .5f;
                float value = .5f + .105f * mottling + .12f * grain +
                    .20f * (Mathf.PerlinNoise(.3f * x + 16, .3f * z + 9) - .5f);
                float tracks = Mathf.Abs(x - .01f * Mathf.Pow(Mathf.Max(z, 0), 2) + .07f * mottling) - .74f;
                value -= .075f * Fade(tracks, .34f) * Mathf.Clamp01((8 - z) / 3);
                float edge = Mathf.Min(8.2f - Mathf.Abs(x), 12.2f - Mathf.Abs(z));
                edge = Mathf.Min(edge, Box(Mathf.Abs(x) - 3.5f, z - 4, .66f, 1.075f));
                edge = Mathf.Min(edge, Box(x + 7.3f, z - 2, .9f, 9.5f));
                edge = Mathf.Min(edge, Box(x - 7.55f, z - 4, .16f, 1.80f));
                edge = Mathf.Min(edge, Box(x - 4.83f, z - 7.18f, .35f, .65f));
                edge = Mathf.Min(edge, Box(x - 6, z - 7.95f, .13f, .12f));
                float bin = Box(x - 5.05f, z - 8.7f, .32f, .47f);
                value *= 1 - .51f * Fade(Mathf.Max(bin, 0), .42f);
                edge = Mathf.Min(edge, Box(x + 5.7f, z + 1, .20f, .55f));
                float grit = Fade(edge + grain * .2f, .48f);
                value *= 1 - .50f * Fade(edge, .19f) - .13f * grit;
                // Older service trench, cold patch, weathered seal at the sawcut.
                float cut = Box(x - 2.15f, z + 3.75f, 5.9f, .64f) + grain * .06f;
                if (cut < 0) value *= .79f;
                value *= 1 - .47f * Fade(cut, .046f);
                float patch = Box(x + 3.5f, z + 9.7f, 1.17f, .82f) + grain * .07f + mottling * .16f;
                if (patch < 0) value *= .81f;
                value *= 1 - .28f * Fade(patch, .055f);
                pixels[j * w + i] = new Color(value * (1 + .12f * grit), value, value * (1 - .16f * grit));
            }
            texture.SetPixels32(pixels);
            texture.Apply(true);
            return YardArt.Keep("RoadWear", texture);
        }
    }
}
