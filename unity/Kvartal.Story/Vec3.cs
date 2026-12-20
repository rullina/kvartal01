using System;

namespace Kvartal.Story
{
    // Дубль Vec3 удалён: модуль использует Kvartal.Contracts.Vec3.

    /// <summary>Те же smoothstep и inverse_lerp, что в Godot, чтобы кривые камеры совпадали.</summary>
    public static class Mathx
    {
        public static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);

        /// <summary>smoothstep(0, 1, t): с ограничением t в 0..1.</summary>
        public static float Smoothstep01(float t)
        {
            t = Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        public static float InverseLerp(float from, float to, float value) =>
            from == to ? 0f : (value - from) / (to - from);

        /// <summary>Как roundi в Godot: половинки от нуля.</summary>
        public static int RoundI(float v) => (int)Math.Round(v, MidpointRounding.AwayFromZero);
    }
}
