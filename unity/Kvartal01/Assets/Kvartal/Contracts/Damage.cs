namespace Kvartal.Contracts
{
    public enum DamageKind
    {
        Bullet,
        Blast,
        Fire,
        Collision,
        Fall,
        Other,
    }

    /// <summary>Damage to a living target (Godot player.damage(amount, origin := Vector3.INF), actor.apply_fire(amount)).</summary>
    public readonly struct DamageInfo
    {
        public readonly double Amount;
        public readonly DamageKind Kind;
        /// <summary>Hit origin for on-screen arrows. Use Vec3.PositiveInfinity if unknown.</summary>
        public readonly Vec3 Origin;
        /// <summary>Source ("rifle", "mg", "police", "fire", etc.) or null if irrelevant.</summary>
        public readonly string Source;
        /// <summary>head, torso, arm, leg or null.</summary>
        public readonly string Zone;

        public DamageInfo(double amount, DamageKind kind = DamageKind.Other, Vec3? origin = null, string source = null, string zone = null)
        {
            Amount = amount; Kind = kind; Origin = origin ?? Vec3.PositiveInfinity; Source = source; Zone = zone;
        }

        public bool HasOrigin => Origin.IsFinite;
    }

    /// <summary>Any damageable target, including the player, officers, crowd and vehicles.</summary>
    public interface IDamageable
    {
        bool IsAlive { get; }

        /// <summary>Apply damage. The object reports death or knockdown via GameEvents (ActorDied, PlayerDowned).</summary>
        void TakeDamage(in DamageInfo damage);
    }

    /// <summary>Blast response for the player, officers, school and breakable objects (apply_blast(pos, power)).</summary>
    public interface IBlastable
    {
        void ApplyBlast(Vec3 position, double power);
    }

    /// <summary>Fire damage (actor.apply_fire(amount)). True on death from fire.</summary>
    public interface IFlammable
    {
        bool ApplyFire(double amount);
    }

    /// <summary>Living officers and civilians. Excludes the player, who has a separate health contract.</summary>
    public interface IActor : IDamageable
    {
        /// <summary>"police", "swat", "civilian", "yarik"...</summary>
        string Kind { get; }
        Vec3 Position { get; }
    }

    /// <summary>Cover node in the "cover" group with cover_radius metadata (Godot default 0.9).</summary>
    public interface ICover
    {
        Vec3 Position { get; }
        float Radius { get; }
        /// <summary>Node exists, is not marked for deletion and remains in "cover". WorldBreaker removes it from the group immediately.</summary>
        bool IsValid { get; }
    }

    /// <summary>Position source to follow (target node, vehicle body, marker).</summary>
    public interface IPositionSource
    {
        Vec3 Position { get; }
        bool IsValid { get; }
    }
}
