using System;
using Kvartal.Contracts;
using UnityEngine;
using NumVec3 = System.Numerics.Vector3;

namespace Kvartal.Vehicles.Niva.UnityAdapters
{
    /// <summary>
    /// Перевод координат, базисов и слоёв между моделью повреждений Нивы U-52 (оси Godot, нос −Z)
    /// и Unity (левосторонняя система, нос +Z).
    /// </summary>
    public static class NivaAxes
    {
        public const float Rad2Deg = 57.2957795f;
        public const float Deg2Rad = 0.0174532925f;

        public static int VehicleLayer => CollisionLayers.ToUnityLayer(CollisionLayers.Vehicle);
        public static int DebrisLayer => CollisionLayers.ToUnityLayer(CollisionLayers.Debris);

        public static Vector3 ToUnity(NumVec3 g) => new Vector3(g.X, g.Y, -g.Z);
        public static NumVec3 ToGodot(Vector3 u) => new NumVec3(u.x, u.y, -u.z);

        public static Quaternion BasisToUnity(Basis b)
        {
            Vector3 forward = ToUnity(-b.ColZ);
            Vector3 up = ToUnity(b.ColY);
            if (forward.sqrMagnitude < 1e-6f) forward = Vector3.forward;
            if (up.sqrMagnitude < 1e-6f) up = Vector3.up;
            return Quaternion.LookRotation(forward.normalized, up.normalized);
        }

        public static Basis BasisFromTransform(Transform t, bool local = false)
        {
            if (t == null) return Basis.Identity;
            if (local)
            {
                Vector3 r = t.localRotation * Vector3.right;
                Vector3 u = t.localRotation * Vector3.up;
                Vector3 f = t.localRotation * Vector3.forward;
                return Basis.FromColumns(ToGodot(r), ToGodot(u), -ToGodot(f));
            }
            return Basis.FromColumns(ToGodot(t.right), ToGodot(t.up), -ToGodot(t.forward));
        }

        public static Xf GlobalXf(Transform t)
        {
            if (t == null) return Xf.Identity;
            return new Xf(BasisFromTransform(t, local: false), ToGodot(t.position));
        }

        public static Xf LocalXf(Transform t)
        {
            if (t == null) return Xf.Identity;
            return new Xf(BasisFromTransform(t, local: true), ToGodot(t.localPosition));
        }

        public static void ApplyLocalXf(Transform t, Xf xf)
        {
            if (t == null) return;
            t.localPosition = ToUnity(xf.Origin);
            t.localRotation = BasisToUnity(xf.Basis);
        }

        public static void ApplyLocalBasis(Transform t, Basis b)
        {
            if (t == null) return;
            t.localRotation = BasisToUnity(b);
        }

        public static double RotationXRad(Transform t)
        {
            if (t == null) return 0.0;
            float deg = t.localEulerAngles.x;
            if (deg > 180f) deg -= 360f;
            return -deg * Deg2Rad;
        }
    }
}
