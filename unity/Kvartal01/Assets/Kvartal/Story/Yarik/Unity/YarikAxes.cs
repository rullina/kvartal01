using System;
using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.Story.Yarik.UnityAdapters
{
    /// <summary>
    /// Перевод координат, рыскания и 12-числового локального трансформа кисти между
    /// осями Godot (правая система, вперёд −Z) в Kvartal.Story.Yarik и Unity (левая система, вперёд +Z).
    /// </summary>
    public static class YarikAxes
    {
        public static Vector3 ToUnity(Vec3 v) => new Vector3(v.X, v.Y, -v.Z);
        public static Vec3 ToStory(Vector3 v) => new Vec3(v.x, v.y, -v.z);

        /// <summary>Godot atan2(x, z) в радианах → угол Y в градусах для Unity (направление вращения противоположное).</summary>
        public static float YawToUnityDegrees(float godotYawRad) => -godotYawRad * Mathf.Rad2Deg;

        /// <summary>Угол Y Unity (градусы) → Godot yaw в радианах.</summary>
        public static float YawToStoryRadians(float unityEulerYDeg) => -unityEulerYDeg * Mathf.Deg2Rad;

        /// <summary>
        /// Преобразует 12-числовой локальный трансформ из <see cref="YarikActions.CarryTransform"/>
        /// [ox, oy, oz, xx, xy, xz, yx, yy, yz, zx, zy, zz] (Godot) в Unity localPosition и localRotation
        /// через сопряжение S·M·S, где S = diag(1, 1, −1).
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
            // Столбец Y базиса в Unity: (yx, yy, -yz), столбец Z (forward): (-zx, -zy, zz)
            Vector3 up = new Vector3(pose[6], pose[7], -pose[8]);
            Vector3 forward = new Vector3(-pose[9], -pose[10], pose[11]);
            localRotation = forward.sqrMagnitude > 1e-8f && up.sqrMagnitude > 1e-8f
                ? Quaternion.LookRotation(forward, up)
                : Quaternion.identity;
        }
    }
}
