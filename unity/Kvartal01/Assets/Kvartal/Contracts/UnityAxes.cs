#if UNITY_5_3_OR_NEWER
using System;
using UnityEngine;

namespace Kvartal.Contracts
{
    /// <summary>
    /// Convert between Unity and core axes. The core uses the Godot test vectors' right-handed system
    /// with −Z forward. Unity is left-handed with +Z forward. Negate Z to convert.
    /// Player rotation runs in opposite directions, so yawGodot = −(Euler Y in radians).
    /// </summary>
    public static class UnityAxes
    {
        public static Vec3 ToCore(Vector3 v) => new Vec3(v.x, v.y, -v.z);
        public static Vector3 ToUnity(Vec3 v) => new Vector3(v.X, v.Y, -v.Z);
        public static double YawToCore(float eulerYDegrees) => -eulerYDegrees * Math.PI / 180.0;
    }
}
#endif
