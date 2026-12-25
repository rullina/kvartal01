using System;

namespace Kvartal.Story
{
    // This module uses Kvartal.Contracts.Vec3 after removal of the duplicate Vec3.

    /// <summary>Match Godot's smoothstep and inverse_lerp so camera curves agree.</summary>
    public static class Mathx
    {
        public static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);

        /// <summary>smoothstep(0, 1, t) with t clamped to 0..1.</summary>
        public static float Smoothstep01(float t)
        {
            t = Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        public static float InverseLerp(float from, float to, float value) =>
            from == to ? 0f : (value - from) / (to - from);

        /// <summary>Round ties away from zero like Godot's roundi.</summary>
        public static int RoundI(float v) => (int)Math.Round(v, MidpointRounding.AwayFromZero);
    }
}
