using System;
using Kvartal.Contracts;

namespace Kvartal.Core.Ballistics
{
    /// <summary>
    /// Player health and damage from scripts/player.gd (damage, bullet_hit, apply_blast).
    /// Pain audio, camera shake and screen effects subscribe to events. Controls and movement are separate (U-11).
    /// </summary>
    public sealed class PlayerHealth
    {
        public const double MaxHp = 100.0;
        public const double CrouchDrop = 0.58;
        /// <summary>Prone head height is 1.25 m below standing (eyes at 0.41 m).</summary>
        public const double ProneHeadDrop = 1.75 - 0.5;
        public const double StandingHeadHeight = 1.75;
        public const double MaxHurtKick = 0.048;

        public double Hp { get; set; } = MaxHp;
        public bool IsDowned { get; private set; }
        public bool Invulnerable { get; set; }
        /// <summary>Camera shake setting (Settings.shake).</summary>
        public bool Shake { get; set; }
        public double HurtKick { get; set; }
        /// <summary>Unit vector from player to hit source, or zero if unknown.</summary>
        public Vec3 HitDirection { get; private set; } = Vec3.Zero;

        /// <summary>Foot position. Crouch and Prone range from 0 (standing) to 1 (fully crouched or prone).</summary>
        public Vec3 Position { get; set; }
        public double Crouch { get; set; }
        public double Prone { get; set; }

        /// <summary>Player damage event (damaged signal) reports hp lost.</summary>
        public event Action<double> Damaged;
        /// <summary>Player went down (downed signal).</summary>
        public event Action Downed;
        public event Action Revived;
        /// <summary>Pain audio via Sfx.hurt(amount).</summary>
        public event Action<double> Hurt;

        public void Revive()
        {
            Hp = MaxHp; IsDowned = false; HitDirection = Vec3.Zero; HurtKick = 0.0;
            Revived?.Invoke();
        }

        /// <summary>Damage the player. origin is the hit source (Vec3.PositiveInfinity if unknown).</summary>
        public void Damage(double amount, Vec3 origin)
        {
            if (Invulnerable || IsDowned || !(amount > 0.0) || double.IsInfinity(amount)) return;
            amount = Math.Min(Hp, amount);
            Hp -= amount;
            // A listener may apply another hit. Only this transition owns the death event.
            bool lethal = Hp <= 0.0;
            if (lethal) IsDowned = true;
            HitDirection = origin.IsFinite ? (origin - Position).Normalized() : Vec3.Zero;
            if (Shake) HurtKick = Math.Min(MaxHurtKick, HurtKick + 0.009 + Math.Min(amount, 40.0) * 0.0009);
            Hurt?.Invoke(amount);
            Damaged?.Invoke(amount);
            if (lethal) Downed?.Invoke();
        }

        /// <summary>Head height is 1.75 m standing, 0.58 m lower crouching and lower still when prone.</summary>
        public double HeadY => Position.Y + StandingHeadHeight -
            Math.Min(ProneHeadDrop, CrouchDrop * Crouch + ProneHeadDrop * Prone);

        /// <summary>
        /// Enemy bullet. Own shots cause no damage. Shots above a crouched or prone player's head miss as in the original.
        /// Always return true (bullet absorbed).
        /// </summary>
        public bool BulletHit(BulletHitInfo info)
        {
            if (Array.IndexOf(BulletSimulator.PlayerSources, info.Source) >= 0) return true;
            if (info.Position.Y > HeadY) return true;
            Damage(info.Damage, Position - info.Velocity);
            return true;
        }

        /// <summary>Blast damage = 35·power·(1−d/r), radius = 9.5·power (minimum 0.95 m). Measure from 1 m above the feet.</summary>
        public void ApplyBlast(Vec3 pos, double power)
        {
            double r = 9.5 * Math.Max(power, 0.1);
            double d = (Position + new Vec3(0f, 1f, 0f)).DistanceTo(pos);
            if (d < r) Damage(Math.Round(35.0 * power * (1.0 - d / r), MidpointRounding.AwayFromZero), pos);
            if (Shake)
                HurtKick = Math.Min(MaxHurtKick, HurtKick + 0.02 * Math.Clamp(1.0 - d / (r * 2.0), 0.0, 1.0));
        }
    }
}
