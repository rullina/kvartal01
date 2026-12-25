using System;
using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.Vehicles.Police.UnityAdapters
{
    /// <summary>
    /// Converts coordinates, angles and collision layers between <see cref="Kvartal.Vehicles.Police"/> (Godot axes, −Z forward)
    /// and Unity (left-handed, +Z forward).
    /// </summary>
    public static class PoliceAxes
    {
        public const float Rad2Deg = (float)(180.0 / Math.PI);
        public const float Deg2Rad = (float)(Math.PI / 180.0);

        /// <summary>Maps Kvartal.Contracts.CollisionLayers to Unity layers (Godot layer + 7).</summary>
        public static int WorldLayer => CollisionLayers.World;
        public static int HitboxLayer => CollisionLayers.Hitbox;
        public static int VehicleLayer => CollisionLayers.Vehicle;
        public static int DebrisLayer => CollisionLayers.Debris;
        public static int WorldMask => 1 << CollisionLayers.World;

        public static Vector3 ToUnity(Vec3 g) => new Vector3(g.X, g.Y, -g.Z);
        public static Vec3 ToGodot(Vector3 u) => new Vec3(u.x, u.y, -u.z);

        /// <summary>
        /// Converts Godot Euler angles (YXZ, radians) to Unity Euler angles (degrees).
        /// Reflecting Z reverses rotations about X and Y and preserves rotation about Z.
        /// </summary>
        public static Vector3 GodotEulerRadToUnityDeg(double rx, double ry, double rz) =>
            new Vector3((float)(-rx * Rad2Deg), (float)(-ry * Rad2Deg), (float)(rz * Rad2Deg));

        /// <summary>Unity police car rotation from the core model's Yaw, Pitch, WreckPitch and WreckRoll.</summary>
        public static Quaternion CarRotationUnity(PoliceCar car)
        {
            if (car == null) return Quaternion.identity;
            Vector3 deg = GodotEulerRadToUnityDeg(car.Pitch + car.WreckPitch, car.Yaw, car.WreckRoll);
            return Quaternion.Euler(deg.x, deg.y, deg.z);
        }

        /// <summary>Unity helicopter rotation from <see cref="PoliceHeli.Rotation"/> in Godot radians.</summary>
        public static Quaternion HeliRotationUnity(PoliceHeli heli)
        {
            if (heli == null) return Quaternion.identity;
            var rot = heli.Rotation;
            Vector3 deg = GodotEulerRadToUnityDeg(rot.X, rot.Y, rot.Z);
            return Quaternion.Euler(deg.x, deg.y, deg.z);
        }

        /// <summary>Heading (yaw) from Unity degrees to Godot radians (0 = forward).</summary>
        public static double UnityYawDegToGodotRad(float unityYawDeg) => -unityYawDeg * Deg2Rad;

        /// <summary>Builds <see cref="BulletHitInfo"/> in core axes from a Unity hit.</summary>
        public static BulletHitInfo MakeBulletHit(
            Vector3 unityPos,
            Vector3 unityNormal,
            Vector3 unityVelocity,
            double damage,
            string source,
            int shapeIndex = 1,
            string zone = null,
            IBulletCollider collider = null)
        {
            return new BulletHitInfo
            {
                Position = ToGodot(unityPos),
                Normal = ToGodot(unityNormal),
                Velocity = ToGodot(unityVelocity),
                Damage = damage,
                Source = source ?? "",
                ShapeIndex = shapeIndex,
                Zone = zone,
                Collider = collider,
            };
        }
    }
}
