using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.Story.Cutscenes.UnityAdapters
{
    /// <summary>
    /// Convert coordinates and volume between Kvartal.Story logic (Godot axes, right-handed, −Z forward)
    /// and Unity (left-handed, +Z forward). Negate Z as in Kvartal.Contracts.UnityAxes.
    /// </summary>
    public static class StoryAxes
    {
        public static Vector3 ToUnity(Vec3 v) => new Vector3(v.X, v.Y, -v.Z);
        public static Vec3 ToStory(Vector3 v) => new Vec3(v.x, v.y, -v.z);

        /// <summary>Convert dB (Godot AudioStreamPlayer.volume_db) to linear gain (Unity AudioSource.volume).</summary>
        public static float DbToLinear(float db) => Mathf.Clamp01(Mathf.Pow(10f, db / 20f));
    }
}
