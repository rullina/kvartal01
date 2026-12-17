using System;
using System.Collections.Generic;
using Kvartal.Contracts;

namespace Kvartal.Core.Ballistics
{
    /// <summary>
    /// Здоровье человека от пуль (scripts/actors/actor.gd: on_bullet и apply_fire, hitbox.gd).
    /// Анимации, регдолл, кровь и паника остаются в модуле актёров (U-30, U-31): они реагируют на результат.
    /// </summary>
    public sealed class ActorHealth
    {
        public static readonly IReadOnlyDictionary<string, double> HpByKind = new Dictionary<string, double>
        {
            ["civilian"] = 100.0, ["police"] = 100.0, ["swat"] = 300.0,
        };

        /// <summary>Множители зон: голова ×4, торс ×1, рука ×0.45, нога ×0.6. Незнакомая зона — ×1.</summary>
        public static readonly IReadOnlyDictionary<string, double> ZoneMult = new Dictionary<string, double>
        {
            ["head"] = 4.0, ["torso"] = 1.0, ["arm"] = 0.45, ["leg"] = 0.6,
        };

        /// <summary>Бронеплита SWAT на торсе: ×0.75 вместо ×1.</summary>
        public const double PlateMult = 0.75;

        public string Kind { get; }
        public double Hp { get; private set; }
        public bool Alive { get; private set; } = true;
        /// <summary>Сумма нанесённого урона для порога падения (knock_acc).</summary>
        public double KnockAcc { get; private set; }
        public int Wounds { get; private set; }

        public ActorHealth(string kind)
        {
            Kind = kind;
            Hp = HpByKind.TryGetValue(kind, out double hp) ? hp : 100.0;
        }

        /// <summary>
        /// Пуля в кость зоны zone. Всегда true (цель приняла попадание). Дописывает в info зону, признак цели и убийства.
        /// У мёртвого информация о цели не дописывается: HUD не рисует метку, но дырки и кровь остаются за модулем тел.
        /// </summary>
        public bool ApplyBullet(string zone, BulletHitInfo info)
        {
            info.Zone = zone;
            Wounds++;
            if (!Alive) return true;
            info.IsTarget = true;
            double mult = ZoneMult.TryGetValue(zone, out double m) ? m : 1.0;
            if (Kind == "swat" && zone == "torso") mult = PlateMult;
            double dealt = info.Damage * mult;
            Hp -= dealt;
            KnockAcc += dealt;
            info.Killed = Hp <= 0.0;
            if (Hp <= 0.0) Alive = false;
            return true;
        }

        /// <summary>Периодический урон (огонь): без импульса, hp не ниже нуля. Возвращает true, если убило.</summary>
        public bool ApplyFire(double amount)
        {
            if (!Alive || amount <= 0.0) return false;
            Hp = Math.Max(0.0, Hp - amount);
            if (Hp <= 0.0) { Alive = false; return true; }
            return false;
        }
    }
}
