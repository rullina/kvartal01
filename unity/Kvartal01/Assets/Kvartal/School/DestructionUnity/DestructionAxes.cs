using System;
using Kvartal.Contracts;
using UnityEngine;
using NumVec3 = System.Numerics.Vector3;

namespace Kvartal.School.Destruction.UnityAdapters
{
    /// <summary>
    /// Converts coordinates and layers between U-23 logic (Godot, right-handed, forward −Z),
    /// <see cref="Kvartal.School.Fracture"/> data (<see cref="NumVec3"/>) and Unity (left-handed, forward +Z).
    /// </summary>
    public static class DestructionAxes
    {
        public const float Rad2Deg = 57.2957795f;

        public const string ExteriorWallMaterialId = "brick_exterior";
        public const string PartitionWallMaterialId = "partition";
        public const string GlassWindowMaterialId = "glass_window";
        public const string FurnitureMaterialId = "wood_furniture";
        public const string BarricadeItemId = "barricade_desk";

        public static int WorldLayer => CollisionLayers.ToUnityLayer(CollisionLayers.World);
        public static int DebrisLayer => CollisionLayers.ToUnityLayer(CollisionLayers.Debris);

        public static Vector3 ToUnity(Vec3 g) => new Vector3(g.X, g.Y, -g.Z);
        public static Vec3 ToGodot(Vector3 u) => new Vec3(u.x, u.y, -u.z);

        public static Vector3 ToUnity(NumVec3 g) => new Vector3(g.X, g.Y, -g.Z);
        public static NumVec3 ToNum(Vec3 g) => new NumVec3(g.X, g.Y, g.Z);

        /// <summary>Dimensions (width, height, thickness) stay positive. Never flip Z.</summary>
        public static Vector3 SizeToUnity(Vec3 size) => new Vector3(Math.Abs(size.X), Math.Abs(size.Y), Math.Abs(size.Z));
        public static Vector3 SizeToUnity(NumVec3 size) => new Vector3(Math.Abs(size.X), Math.Abs(size.Y), Math.Abs(size.Z));

        /// <summary>Converts Godot angular velocity or Euler angles from radians to Unity degrees. Flipping Z negates X and Y.</summary>
        public static Quaternion EulerRadToUnity(Vec3 eulerRad) =>
            Quaternion.Euler(-eulerRad.X * Rad2Deg, -eulerRad.Y * Rad2Deg, eulerRad.Z * Rad2Deg);

        public static Vector3 AngularVelToUnity(Vec3 w) => new Vector3(-w.X, -w.Y, w.Z);
        public static Vector3 AngularVelToUnity(NumVec3 w) => new Vector3(-w.X, -w.Y, w.Z);

        /// <summary>
        /// Rotation for a <see cref="SchoolWall"/> frame or chunk: local +X stays along the wall after the Z flip.
        /// <see cref="BasisToUnity"/> would mirror a wall built from right-handed Godot axes.
        /// </summary>
        public static Quaternion WallRotation(Basis3 basis) =>
            Quaternion.LookRotation(-ToUnity(basis.Z).normalized, ToUnity(basis.Y).normalized);

        /// <summary>Wall or chunk orientation in the Godot basis (X along wall, Y up, Z normal).</summary>
        public static Quaternion BasisToUnity(Basis3 basis)
        {
            Vector3 forward = ToUnity(basis.Z);
            Vector3 up = ToUnity(basis.Y);
            if (forward.sqrMagnitude < 1e-6f) forward = Vector3.forward;
            if (up.sqrMagnitude < 1e-6f) up = Vector3.up;
            return Quaternion.LookRotation(forward.normalized, up.normalized);
        }
    }
}
