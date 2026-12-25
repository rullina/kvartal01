using System;
using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.World.District.UnityAdapters
{
    /// <summary>
    /// Converts coordinates, bases, colors and layers between the U-20 district model (Godot, right-handed, −Z forward)
    /// and Unity (left-handed, +Z forward).
    /// </summary>
    public static class DistrictAxes
    {
        public const float Rad2Deg = 57.2957795f;

        public static int WorldLayer => CollisionLayers.ToUnityLayer(CollisionLayers.World);

        public static Vector3 ToUnity(V3 g) => new Vector3((float)g.X, (float)g.Y, -(float)g.Z);
        public static Color ToUnity(Rgba c) => new Color(c.R, c.G, c.B, c.A);
        public static Vector4 ToVector4(Rgba c) => new Vector4(c.R, c.G, c.B, c.A);

        /// <summary>Converts Y rotation from Godot radians to Unity degrees accounting for Z reflection.</summary>
        public static Quaternion YawRadToUnity(double godotYawRad) =>
            Quaternion.Euler(0f, (float)(-godotYawRad * Rad2Deg), 0f);

        /// <summary>Decomposes <see cref="Xf"/> (basis with scaled columns and translation) into Unity TRS.</summary>
        public static void DecomposeXf(Xf xf, out Vector3 position, out Quaternion rotation, out Vector3 scale)
        {
            position = ToUnity(xf.O);
            Basis3 b = xf.B;
            double sx = Math.Sqrt(b.X.X * b.X.X + b.X.Y * b.X.Y + b.X.Z * b.X.Z);
            double sy = Math.Sqrt(b.Y.X * b.Y.X + b.Y.Y * b.Y.Y + b.Y.Z * b.Y.Z);
            double sz = Math.Sqrt(b.Z.X * b.Z.X + b.Z.Y * b.Z.Y + b.Z.Z * b.Z.Z);
            scale = new Vector3(
                (float)(sx > 1e-6 ? sx : 1.0),
                (float)(sy > 1e-6 ? sy : 1.0),
                (float)(sz > 1e-6 ? sz : 1.0));

            V3 zAxis = sz > 1e-6 ? b.Z / sz : new V3(0, 0, 1);
            V3 yAxis = sy > 1e-6 ? b.Y / sy : new V3(0, 1, 0);
            Vector3 forward = ToUnity(zAxis);
            Vector3 up = ToUnity(yAxis);
            rotation = forward.sqrMagnitude > 1e-6f && up.sqrMagnitude > 1e-6f
                ? Quaternion.LookRotation(forward.normalized, up.normalized)
                : Quaternion.identity;
        }

        public static Matrix4x4 ToMatrix(Xf xf)
        {
            DecomposeXf(xf, out Vector3 pos, out Quaternion rot, out Vector3 scale);
            return Matrix4x4.TRS(pos, rot, scale);
        }
    }
}
