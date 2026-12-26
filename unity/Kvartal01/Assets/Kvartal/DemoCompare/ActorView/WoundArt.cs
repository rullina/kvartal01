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

        // A haze of fine specks, thin towards the rim; no blots with edges.
        static Texture2D PaintMist()
        {
            const int size = 128;
            var random = new System.Random(45);
            var specks = new float[size * size];
            for (int i = 0; i < 700; i++)
            {
                float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                float reach = (float)random.NextDouble() * .46f * size;
                int x = (int)(size * .5f + Mathf.Cos(angle) * reach), y = (int)(size * .5f + Mathf.Sin(angle) * reach);
                float strength = .25f + .6f * (float)random.NextDouble();
                int wide = random.Next(3) == 0 ? 1 : 0;
                for (int dy = -wide; dy <= wide; dy++)
                    for (int dx = -wide; dx <= wide; dx++)
                    {
                        int at = Mathf.Clamp(y + dy, 1, size - 2) * size + Mathf.Clamp(x + dx, 1, size - 2);
                        specks[at] = Mathf.Max(specks[at], strength * (dx == 0 && dy == 0 ? 1f : .5f));
                    }
            }
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var p = new Vector2((x + .5f) / size * 2f - 1f, (y + .5f) / size * 2f - 1f);
                    float soft = .38f * (1f - Smooth(0f, .85f, p.magnitude));
                    var color = new Color(.3f, .006f, .005f);
                    color.a = x == 0 || y == 0 || x == size - 1 || y == size - 1 ? 0f
                        : Mathf.Max(soft, specks[y * size + x] * (1f - Smooth(.5f, 1f, p.magnitude)));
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
            if (!shader) throw new InvalidOperationException("DemoCompare: Missing wound shader.");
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
