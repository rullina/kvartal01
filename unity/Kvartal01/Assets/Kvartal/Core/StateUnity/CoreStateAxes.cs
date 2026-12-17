using UnityEngine;

namespace Kvartal.Core.State.UnityAdapters
{
    /// <summary>Перевод координат между Core.State (оси Godot, вперёд −Z) и Unity (вперёд +Z).</summary>
    public static class CoreStateAxes
    {
        public static Vector3 ToUnity(Vec3 v) => new Vector3(v.X, v.Y, -v.Z);
        public static Vec3 ToCore(Vector3 v) => new Vec3(v.x, v.y, -v.z);
    }
}
