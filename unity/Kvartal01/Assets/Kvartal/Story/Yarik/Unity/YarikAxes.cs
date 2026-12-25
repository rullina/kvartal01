using System;
using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.Story.Yarik.UnityAdapters
{
    /// <summary>
    /// Convert coordinates, yaw and the 12-value local hand transform between Kvartal.Story.Yarik
    /// (Godot axes, right-handed, −Z forward) and Unity (left-handed, +Z forward).
    /// </summary>
    public static class YarikAxes
    {
        public static Vector3 ToUnity(Vec3 v) => new Vector3(v.X, v.Y, -v.Z);
        public static Vec3 ToStory(Vector3 v) => new Vec3(v.x, v.y, -v.z);

        /// <summary>Convert Godot atan2(x, z) radians to Unity Y degrees, reversing rotation direction.</summary>
        public static float YawToUnityDegrees(float godotYawRad) => -godotYawRad * Mathf.Rad2Deg;

        /// <summary>Convert Unity Y degrees to Godot yaw in radians.</summary>
        public static float YawToStoryRadians(float unityEulerYDeg) => -unityEulerYDeg * Mathf.Deg2Rad;

        /// <summary>
        /// Convert the 12-value local transform from <see cref="YarikActions.CarryTransform"/>
        /// [ox, oy, oz, xx, xy, xz, yx, yy, yz, zx, zy, zz] (Godot) to Unity localPosition and localRotation
        /// by conjugation S·M·S with S = diag(1, 1, −1).
        /// </summary>
        public static void CarryPoseToUnity(float[] pose, out Vector3 localPosition, out Quaternion localRotation)
        {
            if (pose == null || pose.Length < 12)
            {
                localPosition = Vector3.zero;
                localRotation = Quaternion.identity;
                return;
            }

            localPosition = new Vector3(pose[0], pose[1], -pose[2]);
            // Unity basis Y column (yx, yy, -yz) and Z column (forward) (-zx, -zy, zz)
            Vector3 up = new Vector3(pose[6], pose[7], -pose[8]);
            Vector3 forward = new Vector3(-pose[9], -pose[10], pose[11]);
            localRotation = forward.sqrMagnitude > 1e-8f && up.sqrMagnitude > 1e-8f
                ? Quaternion.LookRotation(forward, up)
                : Quaternion.identity;
        }
    }
}
