using UnityEngine;

namespace Kvartal.Core.State.UnityAdapters
{
    /// <summary>Convert between Core.State (Godot, −Z forward) and Unity (+Z forward).</summary>
    public static class CoreStateAxes
    {
        public static Vector3 ToUnity(Vec3 v) => new Vector3(v.X, v.Y, -v.Z);
        public static Vec3 ToCore(Vector3 v) => new Vec3(v.x, v.y, -v.z);
    }
}
