using System;
using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.Vehicles.Police.UnityAdapters
{
    /// <summary>
    /// Перевод координат, углов и слоёв коллизии между ядром <see cref="Kvartal.Vehicles.Police"/> (оси Godot, −Z вперёд)
    /// и Unity (левая система, +Z вперёд).
    /// </summary>
    public static class PoliceAxes
    {
        public const float Rad2Deg = (float)(180.0 / Math.PI);
        public const float Deg2Rad = (float)(Math.PI / 180.0);

        /// <summary>Слои Unity из Kvartal.Contracts.CollisionLayers (слой Unity = слой Godot + 7).</summary>
        public static int WorldLayer => CollisionLayers.World;
        public static int HitboxLayer => CollisionLayers.Hitbox;
        public static int VehicleLayer => CollisionLayers.Vehicle;
        public static int DebrisLayer => CollisionLayers.Debris;
        public static int WorldMask => 1 << CollisionLayers.World;

        public static Vector3 ToUnity(Vec3 g) => new Vector3(g.X, g.Y, -g.Z);
        public static Vec3 ToGodot(Vector3 u) => new Vec3(u.x, u.y, -u.z);

        /// <summary>
        /// Перевод углов Эйлера Godot (YXZ, радианы) в углы Эйлера Unity (градусы):
        /// отражение оси Z инвертирует знаки вращения вокруг X и Y и сохраняет знак вокруг Z.
        /// </summary>
        public static Vector3 GodotEulerRadToUnityDeg(double rx, double ry, double rz) =>
            new Vector3((float)(-rx * Rad2Deg), (float)(-ry * Rad2Deg), (float)(rz * Rad2Deg));

        /// <summary>Поворот полицейской машины в Unity по Yaw, Pitch, WreckPitch и WreckRoll ядра.</summary>
        public static Quaternion CarRotationUnity(PoliceCar car)
        {
            if (car == null) return Quaternion.identity;
            Vector3 deg = GodotEulerRadToUnityDeg(car.Pitch + car.WreckPitch, car.Yaw, car.WreckRoll);
            return Quaternion.Euler(deg.x, deg.y, deg.z);
        }

        /// <summary>Поворот вертолёта в Unity по <see cref="PoliceHeli.Rotation"/> (в радианах Godot).</summary>
        public static Quaternion HeliRotationUnity(PoliceHeli heli)
        {
            if (heli == null) return Quaternion.identity;
            var rot = heli.Rotation;
            Vector3 deg = GodotEulerRadToUnityDeg(rot.X, rot.Y, rot.Z);
            return Quaternion.Euler(deg.x, deg.y, deg.z);
        }

        /// <summary>Угол курса (yaw) из градусов Unity в радианы Godot (0 = вперёд).</summary>
        public static double UnityYawDegToGodotRad(float unityYawDeg) => -unityYawDeg * Deg2Rad;

        /// <summary>Собирает <see cref="BulletHitInfo"/> в осях ядра из попадания в координатах Unity.</summary>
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
