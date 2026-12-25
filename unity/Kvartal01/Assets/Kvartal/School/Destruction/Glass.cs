using System;
using Kvartal.Contracts;
using System.Collections.Generic;

namespace Kvartal.School.Destruction
{
    public readonly struct GlassParticleSpec
    {
        public readonly int Amount;
        public readonly float Lifetime, QuadW, QuadH, VelMinBase, VelMax, Spread, Alpha;
        public GlassParticleSpec(int amount, float life, float qw, float qh, float velMinBase, float velMax, float spread, float alpha)
        { Amount = amount; Lifetime = life; QuadW = qw; QuadH = qh; VelMinBase = velMinBase; VelMax = velMax; Spread = spread; Alpha = alpha; }
        public float VelMin => VelMinBase * 0.4f;
    }

    public sealed class GlassShatter
    {
        /// <summary>World-space direction of flying shards.</summary>
        public Vec3 Direction;
        public GlassParticleSpec[] Particles;
        /// <summary>Dust cloud with 18 particles lasting 2.2 s.</summary>
        public int DustAmount = 18;
        public float DustLifetime = 2.2f;
        /// <summary>Floor shards as world-space triangles (3 vertices each).</summary>
        public List<Vec3> FloorTriangles = new List<Vec3>();
    }

    /// <summary>
    /// Port of scripts/school/glass.gd. A bullet or blast breaks a window only once.
    /// The Unity adapter uses the data here to render particles and floor shards.
    /// </summary>
    public sealed class GlassPane : ISurface, IBulletTarget
    {
        /// <summary>Remove particles 3 s after the glass breaks.</summary>
        public const float ParticleCleanup = 3.0f;

        public bool Broken { get; private set; }
        public string SurfaceMeta => SurfaceKinds.Glass;
        public bool IsVehicle => false;
        public Vec2 Size = new Vec2(1.5f, 1.8f);
        /// <summary>Inward direction set by School. Zero means unspecified.</summary>
        public Vec3 Inward = Vec3.Zero;
        public float FloorY;
        public Vec3 Position;
        public Basis3 Basis = Basis3.Identity;

        public event Action<GlassPane> Shattered;

        static readonly GlassParticleSpec[] Specs =
        {
            new GlassParticleSpec(130, 2.4f, 0.075f, 0.05f, 1.5f, 7.0f, 40.0f, 0.4f),   // large
            new GlassParticleSpec(90, 1.8f, 0.035f, 0.025f, 2.0f, 9.0f, 55.0f, 0.8f),   // small
        };

        /// <summary>A bullet hit returns true (handled). Shards follow bullet velocity.</summary>
        public bool BulletHit(BulletHitInfo info)
        {
            if (info == null) return false;
            return BulletHit(info.Velocity, out _);
        }

        public bool BulletHit(Vec3 velocity, out GlassShatter result)
        {
            result = Shatter(velocity);
            return true;
        }

        /// <summary>Null if already broken.</summary>
        public GlassShatter Shatter(Vec3 push)
        {
            if (Broken) return null;
            Broken = true;
            Vec3 d = push.Length > 0.1f ? push.Normalized() : (Inward != Vec3.Zero ? Inward : -Basis.Z);
            var result = new GlassShatter { Direction = d, Particles = Specs };
            FloorShards(result.FloorTriangles);
            Shattered?.Invoke(this);
            return result;
        }

        /// <summary>Shards stay on the floor under the window. As in Godot, only window position seeds the layout.
        /// The values differ because this port uses a different RNG.</summary>
        void FloorShards(List<Vec3> output)
        {
            if (Inward == Vec3.Zero) return;
            Vec3 side = Inward.Cross(Vec3.Up).Normalized();
            var baseP = new Vec3(Position.X, FloorY + 0.012f, Position.Z);
            var rng = new SeededRandom((ulong)(uint)((int)(Position.X * 100.0f) ^ (int)(Position.Z * 31.0f)));
            const int n = 34;
            for (int i = 0; i < n; i++)
            {
                float u = rng.Range(-Size.X * 0.5f, Size.X * 0.5f);
                float depth = (float)Math.Pow(rng.Next(), 1.6) * 1.9f + 0.15f;
                Vec3 c = baseP + side * u + Inward * depth;
                float a = rng.Next() * (float)(Math.PI * 2);
                float r = rng.Range(0.03f, 0.12f);
                for (int k = 0; k < 3; k++)
                {
                    float ang = a + k * (float)(Math.PI * 2) / 3f + rng.Range(-0.5f, 0.5f);
                    output.Add(c + side * ((float)Math.Cos(ang) * r * 1.3f) + Inward * ((float)Math.Sin(ang) * r * 0.8f));
                }
            }
        }
    }
}
