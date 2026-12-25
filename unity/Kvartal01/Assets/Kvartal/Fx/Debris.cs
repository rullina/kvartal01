using System;
using System.Numerics;
using Kvartal.Contracts;

namespace Kvartal.Fx
{
    /// <summary>
    /// Debris physics and lifetime (<c>scripts/fx/debris.gd</c>). Mass depends on volume.
    /// Box thickness is at least 6 cm. Layer 5 collides with world and vehicles. Burn for the configured duration (burn seconds).
    /// When life expires, shrink over 1.5 s and remove.
    /// </summary>
    public static class DebrisModel
    {
        public const double Bounce = 0.25, Friction = 0.8;
        public const double ShrinkTime = 1.5, MinScale = 0.01;
        public const double FireFreeDelay = 3.0;      // Keep the fire trail for 3 s after extinction.
        public static readonly int CollisionLayer = CollisionLayers.Bit(CollisionLayers.Debris);
        public static readonly int CollisionMask = LayerMasks.WorldAndVehicle;

        public static double Mass(Vector3 size)
        {
            double m = (double)size.X * size.Y * size.Z * 300.0;
            return m < 2.0 ? 2.0 : (m > 60.0 ? 60.0 : m);
        }

        public static double Mass(Vec3 size) => Mass(FxLib.FromContract(size));
        public static Vec3 ShapeSize(Vec3 size) => FxLib.ToContract(ShapeSize(FxLib.FromContract(size)));

        public static Vector3 ShapeSize(Vector3 size)
        {
            return new Vector3(Math.Max(size.X, 0.06f), Math.Max(size.Y, 0.06f), Math.Max(size.Z, 0.06f));
        }

        /// <summary>Burning debris uses 14 particles with a 0.45 s lifetime and 0.6 quad size.</summary>
        public static EmitterSpec FireEmitter()
        {
            return new EmitterSpec
            {
                Amount = 14, Lifetime = 0.45, Rand = 0.0, QuadSize = 0.6, Spread = 20, VelMin = 0.6, VelMax = 1.6,
                Gravity = new Vector3(0, 2.5f, 0), ScaleCurve = new FxCurve((0.0, 0.5), (0.3, 1.0), (1.0, 0.2)),
                Mat = FxMat.Fire,
                Ramp = ColorRamp.Of((0f, new Rgba(1, 0.85f, 0.5f, 0.9f)), (0.4f, new Rgba(1, 0.45f, 0.12f, 0.7f)), (1f, new Rgba(0.6f, 0.15f, 0.05f, 0f))),
            };
        }
    }

    /// <summary>Debris state over time (<c>VehDebris._physics_process</c>).</summary>
    public sealed class DebrisState
    {
        public readonly double Life, Burn;
        public double T;
        public double Scale = 1.0;
        public bool HasFire, FireEmitting, Freed;
        /// <summary>Time T to remove the extinguished fire. -1 until scheduled.</summary>
        public double FireFreeAt = -1.0;

        public DebrisState(double life, double burn)
        {
            Life = life; Burn = burn;
            HasFire = burn > 0.0;
            FireEmitting = HasFire;
        }

        public void Step(double dt)
        {
            T += dt;
            if (HasFire && T > Burn)
            {
                FireEmitting = false;
                HasFire = false;
                FireFreeAt = T + DebrisModel.FireFreeDelay;
            }
            if (T > Life)
            {
                double k = 1.0 - (T - Life) / DebrisModel.ShrinkTime;
                k = k < 0.0 ? 0.0 : (k > 1.0 ? 1.0 : k);
                Scale = Math.Max(k, DebrisModel.MinScale);
                if (k <= 0.0) Freed = true;
            }
        }
    }
}
