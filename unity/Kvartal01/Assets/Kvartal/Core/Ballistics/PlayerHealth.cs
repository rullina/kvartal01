using System;
using Kvartal.Contracts;

namespace Kvartal.Core.Ballistics
{
    /// <summary>
    /// Здоровье игрока и приём урона (scripts/player.gd: damage, bullet_hit, apply_blast).
    /// Звук боли, дрожь камеры и экран подписываются на события. Управление и движение сюда не входят (U-11).
    /// </summary>
    public sealed class PlayerHealth
    {
        public const double MaxHp = 100.0;
        public const double CrouchDrop = 0.58;
        /// <summary>Высота головы лёжа: на 1.25 м ниже стоячей (глаза лёжа на 0.41 м).</summary>
        public const double ProneHeadDrop = 1.75 - 0.5;
        public const double StandingHeadHeight = 1.75;
        public const double MaxHurtKick = 0.048;

        public double Hp { get; set; } = MaxHp;
        public bool IsDowned { get; private set; }
        public bool Invulnerable { get; set; }
        /// <summary>Настройка «тряска камеры» (Settings.shake).</summary>
        public bool Shake { get; set; }
        public double HurtKick { get; set; }
        /// <summary>Единичный вектор от игрока к источнику удара; ноль, если источник неизвестен.</summary>
        public Vec3 HitDirection { get; private set; } = Vec3.Zero;

        /// <summary>Положение ног. Crouch и Prone от 0 (стоя) до 1 (присед до конца, лёжа), как поля игрока.</summary>
        public Vec3 Position { get; set; }
        public double Crouch { get; set; }
        public double Prone { get; set; }

        /// <summary>Игрок получил урон (signal damaged), параметр — сколько hp снято.</summary>
        public event Action<double> Damaged;
        /// <summary>Игрок упал (signal downed).</summary>
        public event Action Downed;
        /// <summary>Звук боли: Sfx.hurt(amount).</summary>
        public event Action<double> Hurt;

        public void Revive()
        {
            Hp = MaxHp; IsDowned = false; HitDirection = Vec3.Zero;
        }

        /// <summary>Урон игроку; origin — откуда пришёл удар (Vec3.PositiveInfinity, если неизвестно).</summary>
        public void Damage(double amount, Vec3 origin)
        {
            if (Invulnerable || IsDowned || amount <= 0.0) return;
            amount = Math.Min(Hp, amount);
            Hp -= amount;
            HitDirection = origin.IsFinite ? (origin - Position).Normalized() : Vec3.Zero;
            if (Shake) HurtKick = Math.Min(MaxHurtKick, HurtKick + 0.009 + Math.Min(amount, 40.0) * 0.0009);
            Hurt?.Invoke(amount);
            Damaged?.Invoke(amount);
            if (Hp <= 0.0)
            {
                IsDowned = true;
                Downed?.Invoke();
            }
        }

        /// <summary>Высота головы над землёй: стоя 1.75 м, в приседе ниже на 0.58, лёжа ещё ниже.</summary>
        public double HeadY => Position.Y + StandingHeadHeight - CrouchDrop * Crouch - ProneHeadDrop * Prone;

        /// <summary>
        /// Пуля противника. Свои пули игрока не ранят; в приседе и лёжа пули выше головы пролетают мимо (как в оригинале).
        /// Всегда true: пуля поглощена.
        /// </summary>
        public bool BulletHit(BulletHitInfo info)
        {
            if (Array.IndexOf(BulletSimulator.PlayerSources, info.Source) >= 0) return true;
            if (info.Position.Y > HeadY) return true;
            Damage(info.Damage, Position - info.Velocity);
            return true;
        }

        /// <summary>Ударная волна: 35·power·(1−d/r), радиус 9.5·power (не меньше 0.95 м), расстояние от точки на 1 м выше ног.</summary>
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
