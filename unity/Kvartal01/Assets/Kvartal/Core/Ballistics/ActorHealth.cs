using System;
using System.Collections.Generic;
using Kvartal.Contracts;

namespace Kvartal.Core.Ballistics
{
    /// <summary>
    /// Actor health and bullet damage (scripts/actors/actor.gd on_bullet and apply_fire, hitbox.gd).
    /// The actor module handles animation, ragdoll, blood and panic in response to the result (U-30, U-31).
    /// </summary>
    public sealed class ActorHealth
    {
        public static readonly IReadOnlyDictionary<string, double> HpByKind = new Dictionary<string, double>
        {
            ["civilian"] = 100.0, ["police"] = 100.0, ["swat"] = 300.0,
        };

        /// <summary>Zone multipliers are head ×4, torso ×1, arm ×0.45, leg ×0.6 and unknown ×1.</summary>
        public static readonly IReadOnlyDictionary<string, double> ZoneMult = new Dictionary<string, double>
        {
            ["head"] = 4.0, ["torso"] = 1.0, ["arm"] = 0.45, ["leg"] = 0.6,
        };

        /// <summary>SWAT torso armor changes ×1 to ×0.75.</summary>
        public const double PlateMult = 0.75;

        public string Kind { get; }
        public double Hp { get; private set; }
        public bool Alive { get; private set; } = true;
        /// <summary>Accumulated damage toward knockdown (knock_acc).</summary>
        public double KnockAcc { get; private set; }
        public int Wounds { get; private set; }

        public ActorHealth(string kind)
        {
            Kind = kind;
            Hp = HpByKind.TryGetValue(kind, out double hp) ? hp : 100.0;
        }

        /// <summary>
        /// Bullet hit a bone in zone. Always return true (hit accepted). Add zone, target and kill flags to info.
        /// Dead targets add no target data. The HUD skips the marker. The bodies module still handles holes and blood.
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

        /// <summary>Periodic fire damage applies no impulse and clamps hp at zero. Return true on death.</summary>
        public bool ApplyFire(double amount)
        {
            if (!Alive || amount <= 0.0) return false;
            Hp = Math.Max(0.0, Hp - amount);
            if (Hp <= 0.0) { Alive = false; return true; }
            return false;
        }
    }
}
