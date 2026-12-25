using System;
using UnityEngine;

namespace Kvartal.DemoCompare.ActorView
{
    // Round bullet wound painted in code, so it needs no licence. To swap the art, add a
    // square texture named Wound next to the shader: hole in the centre, drips downward.
    public static class WoundArt
    {
        // Painting takes long enough to freeze a frame, so every fighter shares one of each.
        static Texture2D wound, mist;

        public static Texture2D Texture()
        {
            if (wound) return wound;
            var supplied = Resources.Load<Texture2D>("DemoCompareActor319/Wound");
            return wound = supplied ? supplied : Paint(256);
        }

        // A soft broken cloud of droplets for the moment of impact.
        public static Texture2D Mist() => mist ? mist : mist = PaintMist();

        static Texture2D PaintMist()
        {
            const int size = 128;
            var random = new System.Random(45);
            var pixels = new Color32[size * size];
            var blots = new Vector3[70];
            for (int i = 0; i < blots.Length; i++)
            {
                float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                float reach = .62f * (float)random.NextDouble();
                blots[i] = new Vector3(Mathf.Cos(angle) * reach, Mathf.Sin(angle) * reach,
                    .03f + .13f * (float)random.NextDouble() * (1f - reach));
            }
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var p = new Vector2((x + .5f) / size * 2f - 1f, (y + .5f) / size * 2f - 1f);
                    float alpha = .45f * (1f - Smooth(.05f, .5f, p.magnitude));
                    foreach (var blot in blots)
                    {
                        float d = (p - new Vector2(blot.x, blot.y)).magnitude;
                        alpha = Mathf.Max(alpha, .85f * (1f - Smooth(blot.z * .5f, blot.z, d)));
                    }
                    var color = new Color(.38f, .01f, .008f);
                    color.a = x == 0 || y == 0 || x == size - 1 || y == size - 1 ? 0f : alpha;
                    pixels[y * size + x] = color;
                }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply(true, false);
            return texture;
        }

        public static Material Material(Texture2D texture)
        {
            var shader = Resources.Load<Shader>("DemoCompareActor319/Wound");
            if (!shader) throw new InvalidOperationException("DemoCompare: отсутствует шейдер раны.");
            var material = new Material(shader);
            material.SetTexture("_BaseMap", texture);
            return material;
        }

        // Like the shader function: 0 below from, 1 above to. Mathf.SmoothStep means something else.
        static float Smooth(float from, float to, float value)
        {
            float t = Mathf.Clamp01((value - from) / (to - from));
            return t * t * (3f - 2f * t);
        }

        static Texture2D Paint(int size)
        {
            var random = new System.Random(1911);
            var pixels = new Color32[size * size];
            // Drips start under the hole and run down (towards -v).
            var drips = new Vector3[4];
            for (int i = 0; i < drips.Length; i++)
                drips[i] = new Vector3((float)(random.NextDouble() - .5) * .42f,
                    .28f + (float)random.NextDouble() * .5f, .022f + (float)random.NextDouble() * .03f);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var p = new Vector2((x + .5f) / size * 2f - 1f, (y + .5f) / size * 2f - 1f);
                    float angle = Mathf.Atan2(p.y, p.x);
                    float noise = Mathf.PerlinNoise(x * .045f, y * .045f);
                    float edge = .42f + .03f * Mathf.Sin(5 * angle + 1) + .02f * Mathf.Sin(11 * angle) + .2f * (noise - .5f);
                    float r = p.magnitude;
                    float stain = 1f - Smooth(edge * .7f, edge, r);
                    foreach (var drip in drips)
                    {
                        if (p.y > 0f || -p.y > drip.y) continue;
                        float width = drip.z * (1f - .5f * (-p.y / drip.y));
                        float across = Mathf.Abs(p.x - drip.x - .025f * Mathf.Sin(p.y * 14f));
                        float run = 1f - Smooth(width * .6f, width, across);
                        float bead = 1f - Smooth(drip.z * .9f, drip.z * 1.4f,
                            (p - new Vector2(drip.x, -drip.y)).magnitude);
                        stain = Mathf.Max(stain, Mathf.Max(run, bead));
                    }
                    var color = Color.Lerp(new Color(.20f, .004f, .004f), new Color(.46f, .012f, .008f),
                        Smooth(.1f, edge, r + .3f * (noise - .5f)));
                    float rim = 1f - Smooth(.11f, .17f, r);
                    color = Color.Lerp(color, new Color(.09f, .002f, .002f), rim);
                    float hole = 1f - Smooth(.065f, .095f, r);
                    color = Color.Lerp(color, new Color(.012f, 0f, 0f), hole);
                    color.a = Mathf.Max(stain * .93f, hole);
                    if (x == 0 || y == 0 || x == size - 1 || y == size - 1) color.a = 0f;
                    pixels[y * size + x] = color;
                }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply(true, false);
            return texture;
        }
    }
}
