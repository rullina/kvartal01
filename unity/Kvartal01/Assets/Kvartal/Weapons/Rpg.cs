using System;
using Kvartal.Core.Ballistics;
using Kvartal.Contracts;

namespace Kvartal.Weapons
{
    /// <summary>Что произошло с ракетой за кадр.</summary>
    public enum RocketOutcome { Flying, Detonated }

    /// <summary>Попадание луча ракеты: точка и объект, который мог бы взорваться сам (техника).</summary>
    public readonly struct RocketHit
    {
        public readonly Vec3 Position;
        public readonly object Collider;
        public RocketHit(Vec3 position, object collider) { Position = position; Collider = collider; }
    }

    /// <summary>Физика для ракеты: луч по всем слоям, только тела (areas не учитываются, как в Godot), игрок исключён.</summary>
    public interface IRocketWorld
    {
        bool Raycast(Vec3 from, Vec3 to, out RocketHit hit);
    }

    /// <summary>Ракета РПГ (класс Rocket в rpg.gd): скорость 70 м/с, падает с ускорением 1,5, живёт до 6 с.</summary>
    public sealed class Rocket
    {
        public const double Gravity = 1.5;
        public const double Life = 6.0;
        public const double Speed = 70.0;

        public Vec3 Position;
        public Vec3 Velocity;
        public double LifeLeft = Life;

        /// <summary>Взрыв: точка (сдвинута на 0,3 м назад по траектории), мощность 1; объект, по которому попали, если был.</summary>
        public event Action<Vec3, double, object> Detonated;

        public Rocket(Vec3 position, Vec3 velocity) { Position = position; Velocity = velocity; }

        public RocketOutcome Step(double dt, IRocketWorld world)
        {
            LifeLeft -= dt;
            Velocity = new Vec3(Velocity.X, (float)(Velocity.Y - Gravity * dt), Velocity.Z);
            Vec3 a = Position;
            Vec3 b = a + Velocity * (float)dt;
            bool hit = world.Raycast(a, b, out RocketHit h);
            if (hit || LifeLeft <= 0.0)
            {
                Vec3 p = hit ? h.Position : b;
                Detonated?.Invoke(p - Velocity.Normalized() * 0.3f, 1.0, hit ? h.Collider : null);
                return RocketOutcome.Detonated;
            }
            Position = b;
            return RocketOutcome.Flying;
        }
    }

    /// <summary>РПГ-7 (scripts/weapons/rpg.gd): один выстрел, пауза 1,1 с (2,6 с с анимацией перезаряжания гранаты).</summary>
    public sealed class RpgWeapon : WeaponBase
    {
        public const double DelaySeconds = 1.1;
        public const double ViewModelDelaySeconds = 2.6;

        public double Cooldown { get; private set; }

        /// <summary>Пуск (signal launched): откуда и кто.</summary>
        public event Action<Vec3, string> Launched;
        /// <summary>Создать ракету: положение и скорость (адаптер ведёт её через Rocket.Step).</summary>
        public event Action<Vec3, Vec3> RocketSpawned;
        /// <summary>Звук взрыва пуска в точке (Sfx.play_at): имя, позиция, дБ.</summary>
        public event Action<string, Vec3, double> SfxAt;
        /// <summary>Через сколько секунд проиграть клип заряжания следующей гранаты.</summary>
        public event Action<double> ReloadClipDue;

        public RpgWeapon(IWeaponUser player, IBulletSink bullets, IRandom random, WeaponOptions options = null)
            : base(player, bullets, random, options)
        {
            Id = "rpg";
        }

        public override void Trigger()
        {
            if (Cooldown > 0.0 || DrawT < 0.75) return;
            Cooldown = options.HasViewModel ? ViewModelDelaySeconds : DelaySeconds;
            Launched?.Invoke(player.CamPosition, Id);
            Vec3 aim = player.CamForward;
            Vec3 origin = player.CamPosition + aim * 0.8f;
            RocketSpawned?.Invoke(origin, aim * (float)Rocket.Speed);
            Kick = 1.5;
            RecoilView(0.04, 0.02);
            RaiseFlash();
            SfxAt?.Invoke("boom", origin, -14.0);
            if (options.HasViewModel) ReloadClipDue?.Invoke(0.6);
        }

        public override void PhysicsStep(double dt) => Cooldown = Math.Max(0.0, Cooldown - dt);
    }
}
