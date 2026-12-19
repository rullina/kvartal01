using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.Story.Cutscenes.UnityAdapters
{
    /// <summary>
    /// Перевод координат и громкости между чистой логикой Kvartal.Story (оси Godot: правая система, вперёд −Z)
    /// и Unity (левая система, вперёд +Z). Смена знака Z совпадает с Kvartal.Contracts.UnityAxes.
    /// </summary>
    public static class StoryAxes
    {
        public static Vector3 ToUnity(Vec3 v) => new Vector3(v.X, v.Y, -v.Z);
        public static Vec3 ToStory(Vector3 v) => new Vec3(v.x, v.y, -v.z);

        /// <summary>Перевод дБ (Godot AudioStreamPlayer.volume_db) в линейный коэффициент Unity AudioSource.volume.</summary>
        public static float DbToLinear(float db) => Mathf.Clamp01(Mathf.Pow(10f, db / 20f));
    }
}
