using System;
using Kvartal.Contracts;
using System.Collections.Generic;

namespace Kvartal.School.Destruction
{
    public sealed class BoardSpec
    {
        public const float Mass = 1.5f;
        public static readonly Vec3 Size = new Vec3(0.08f, 0.04f, 0.38f);
        public const float Lifetime = 20f;
        public Vec3 Position, Rotation, LinearVelocity;
    }

    public sealed class BarricadeHit
    {
        public bool Handled;
        /// <summary>Splinters per hit (8) and on breakage (40).</summary>
        public int Splinters;
        public Vec3 SplinterAt;
        public Vec3 Impulse, ImpulseAt;
        public bool Broke;
        public List<BoardSpec> Boards = new List<BoardSpec>();
    }

    /// <summary>
    /// Port of scripts/school/barricade_desk.gd. A barricade desk withstands several bursts before breaking into boards.
    /// While intact, it belongs to the "cover" group (AI cover, 0.65 m radius).
    /// </summary>
    public sealed class BarricadeDesk : ICover, ISurface, IBulletTarget
    {
        public const float MaxHp = 330f;
        public const float Mass = 16f;
        public const float CoverRadius = 0.65f;
        public const float DefaultDamage = 30f;
        public const int BoardCount = 6;

        public float Hp = MaxHp;
        public bool Broken { get; private set; }
        public bool IsCover => !Broken;
        Vec3 ICover.Position => Position;
        float ICover.Radius => CoverRadius;
        bool ICover.IsValid => !Broken;
        public string SurfaceMeta => SurfaceKinds.Wood;
        public bool IsVehicle => false;
        public Vec3 Position;
        public float Yaw;

        readonly IRandom _rnd;
        public BarricadeDesk(Vec3 position, IRandom random) { Position = position; _rnd = random; }

        /// <param name="damage">info.damage, default 30.</param>
        public bool BulletHit(BulletHitInfo info)
        {
            if (info == null) return false;
            float dmg = info.Damage > 0.0 ? (float)info.Damage : DefaultDamage;
            return BulletHit(info.Position, info.Velocity, dmg).Handled;
        }

        public BarricadeHit BulletHit(Vec3 position, Vec3 velocity, float damage = DefaultDamage)
        {
            var hit = new BarricadeHit();
            if (Broken) return hit;
            hit.Handled = true;
            Hp -= damage;
            hit.Splinters = 8;
            hit.SplinterAt = position;
            hit.Impulse = velocity.Normalized() * (Math.Min(damage, 80f) * 0.12f);
            hit.ImpulseAt = position - Position;
            if (Hp <= 0f) Break(velocity, hit);
            return hit;
        }

        void Break(Vec3 vel, BarricadeHit hit)
        {
            Broken = true;
            hit.Broke = true;
            hit.Splinters = 40;
            hit.SplinterAt = Position + new Vec3(0, 0.7f, 0);
            for (int i = 0; i < BoardCount; i++)
            {
                var b = new BoardSpec();
                float px = _rnd.Range(-0.2f, 0.2f), py = 0.5f + _rnd.Next() * 0.4f, pz = _rnd.Range(-0.5f, 0.5f);
                b.Position = Position + new Vec3(px, py, pz);
                float rx = _rnd.Next() * 3f, ry = _rnd.Next() * 3f, rz = _rnd.Next() * 3f;
                b.Rotation = new Vec3(rx, ry, rz);
                float vx = _rnd.Range(-2f, 2f), vy = _rnd.Range(1f, 3f), vz = _rnd.Range(-2f, 2f);
                b.LinearVelocity = vel.Normalized() * 2f + new Vec3(vx, vy, vz);
                hit.Boards.Add(b);
            }
        }
    }
}
