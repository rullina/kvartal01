using System;
using System.Numerics;
using Kvartal.Contracts;

namespace Kvartal.Fx
{
    /// <summary>Particle material settings from <c>VehFx.particle_mat</c>. Mode values match Godot.</summary>
    public readonly struct ParticleMaterialSpec
    {
        public readonly bool Additive;          // BLEND_MODE_ADD
        public readonly bool Unshaded;          // all types unlit
        public readonly int Billboard;          // 3 = BILLBOARD_PARTICLES, 1 = BILLBOARD_ENABLED (halo)
        public readonly Rgba Albedo;
        public readonly bool GlowTexture;       // otherwise use the puff texture

        public ParticleMaterialSpec(bool additive, int billboard, Rgba albedo, bool glowTexture)
        {
            Additive = additive; Unshaded = true; Billboard = billboard; Albedo = albedo; GlowTexture = glowTexture;
        }
    }

    /// <summary>
    /// Engine-independent effect resources from <c>scripts/fx/fx_lib.gd</c> include collision layers,
    /// particle materials, procedural texture pixel formulas and shake calculations.
    /// The Unity adapter builds textures. FastNoiseLite for smoke puffs and scorch marks
    /// is not bit-exact here, so only the pixel formula for a given noise sample is provided.
    /// </summary>
    public static class FxLib
    {
        public static readonly int LayerWorld = CollisionLayers.Bit(CollisionLayers.World);
        public static readonly int LayerVehicle = CollisionLayers.Bit(CollisionLayers.Vehicle);      // layer 3
        public static readonly int LayerDebris = CollisionLayers.Bit(CollisionLayers.Debris);        // layer 5

        /// <summary>Convert between System.Numerics.Vector3 and Kvartal.Contracts.Vec3 at the module boundary.</summary>
        public static Vec3 ToContract(Vector3 v) => new Vec3(v.X, v.Y, v.Z);
        public static Vector3 FromContract(Vec3 v) => new Vector3(v.X, v.Y, v.Z);

        public const int PuffSize = 96, GlowSize = 64, RingSize = 128, ScorchSize = 128;
        public const int PuffSeed = 11, ScorchSeed = 5;

        public static ParticleMaterialSpec Material(FxMat kind)
        {
            switch (kind)
            {
                case FxMat.Fire: return new ParticleMaterialSpec(true, 3, new Rgba(1.1f, 1.0f, 0.95f), false);
                case FxMat.Smoke: return new ParticleMaterialSpec(false, 3, new Rgba(1, 1, 1), false);
                case FxMat.Dust: return new ParticleMaterialSpec(false, 3, new Rgba(1, 1, 1), false);
                case FxMat.Spark: return new ParticleMaterialSpec(true, 3, new Rgba(3.0f, 2.2f, 1.2f), true);
                default: return new ParticleMaterialSpec(true, 1, new Rgba(1, 1, 1), true);
            }
        }

        private static double Dist(int x, int y, int size)
        {
            double dx = x - size / 2.0 + 0.5, dy = y - size / 2.0 + 0.5;
            return Math.Sqrt(dx * dx + dy * dy) / (size / 2.0);
        }

        private static double Clamp01(double v) { return v < 0 ? 0 : (v > 1 ? 1 : v); }

        /// <summary>Glow pixel alpha (glow_tex, 64×64).</summary>
        public static double GlowAlpha(int x, int y)
        {
            double a = Clamp01(1.0 - Dist(x, y, GlowSize));
            return a * a * (0.4 + 0.6 * a);
        }

        /// <summary>Shock ring pixel alpha (ring_tex, 128×128).</summary>
        public static double RingAlpha(int x, int y)
        {
            double d = Dist(x, y, RingSize);
            double a = Math.Exp(-Math.Pow((d - 0.82) / 0.09, 2.0)) + 0.25 * Math.Exp(-Math.Pow((d - 0.6) / 0.25, 2.0));
            if (d > 1.0) a = 0.0;
            return Clamp01(a);
        }

        /// <summary>Smoke puff pixel (puff_tex, 96×96). noise in [-1, 1] with seed 11, frequency 0.09, 4 octaves.</summary>
        public static (double c, double a) PuffPixel(int x, int y, double noise)
        {
            double d = Dist(x, y, PuffSize);
            double nv = noise * 0.5 + 0.5;
            double a = Clamp01(1.0 - d);
            a = Math.Pow(a, 1.2) * (0.55 + 0.75 * nv);
            a = Clamp01(a * 1.25);
            return (0.75 + 0.25 * nv, a);
        }

        /// <summary>Scorch pixel (scorch_tex, 128×128). Noise uses seed 5, frequency 0.05, 3 octaves.</summary>
        public static (double c, double a) ScorchPixel(int x, int y, double noise)
        {
            double d = Dist(x, y, ScorchSize);
            double nv = noise * 0.5 + 0.5;
            double a = Clamp01((1.0 - d) * 1.6 + (nv - 0.5) * 0.9) * 0.92;
            return (0.02 + 0.05 * nv, a);
        }

        /// <summary>Explosion camera shake = 1.4·power / (1 + distance·0.06), clamped to 0..1.</summary>
        public static double ExplosionShake(double power, double cameraDistance)
        {
            double v = 1.4 * power / (1.0 + cameraDistance * 0.06);
            return v < 0 ? 0 : (v > 1 ? 1 : v);
        }

        /// <summary>Fallback distance when no camera is active (as in Explosion).</summary>
        public const double NoCameraDistance = 30.0;
    }

    /// <summary>Soft round dust and smoke texture (<c>SoftDust</c>) with a 128×128 radial gradient.</summary>
    public static class SoftDust
    {
        public const int Size = 128;
        public static readonly ColorRamp Ramp = ColorRamp.Of(
            (0.0f, new Rgba(1, 1, 1, 1f)), (0.45f, new Rgba(1, 1, 1, 0.55f)), (1.0f, new Rgba(1, 1, 1, 0f)));
        public static readonly Vector2 FillFrom = new Vector2(0.5f, 0.5f);
        public static readonly Vector2 FillTo = new Vector2(1.0f, 0.5f);
        public const int Billboard = 1;         // BILLBOARD_ENABLED, unlit, alpha, no face culling
    }
}
