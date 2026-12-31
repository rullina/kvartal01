using System;
using System.Collections.Generic;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;

namespace Kvartal.Game.PredatorDamage
{
    // One state per persistent root. All time inputs are scaled gameplay seconds.
    public sealed class PredatorLife
    {
        readonly bool wolf;
        readonly Dictionary<object, double> lastCarContact = new Dictionary<object, double>();
        double nextBite;

        public double MaxHp => wolf ? 90 : 65;
        public double Hp { get; private set; }
        public bool IsDead => Hp <= 0;

        public PredatorLife(bool wolf)
        {
            this.wolf = wolf;
            Reset();
        }

        public void Reset()
        {
            Hp = MaxHp;
            nextBite = 0;
            lastCarContact.Clear();
        }

        public double Lose(double amount)
        {
            if (!(amount > 0) || double.IsInfinity(amount) || IsDead) return 0;
            double before = Hp;
            Hp = Math.Max(0, before - amount);
            return before - Hp;
        }

        public double Weapon(BulletHitInfo info, string zone)
        {
            // Impact owns one mutable record per projectile or knife stroke.
            if (info == null || info.IsTarget) return 0;
            double loss = Lose(info.Damage * (zone == "head" ? 2 : 1));
            if (loss > 0)
            {
                info.IsTarget = true;
                info.Zone = zone;
                info.Killed = IsDead;
            }
            return loss;
        }

        public double CarDamage(object chassis, double now, double closingSpeed)
        {
            if (chassis == null || IsDead) return 0;
            // Enter and Stay from every zone extend the same contact until separation.
            if (lastCarContact.TryGetValue(chassis, out double last) && now - last < .35)
            {
                lastCarContact[chassis] = now;
                return 0;
            }
            if (!(closingSpeed > 2) || double.IsInfinity(closingSpeed)) return 0;
            lastCarContact[chassis] = now;
            return (closingSpeed - 2) * 12;
        }

        public bool TryBite(PlayerHealth player, Vec3 origin, double now, bool contact)
        {
            if (!contact || IsDead || player == null || player.Invulnerable || player.IsDowned ||
                !(player.Hp > 0) || !origin.IsFinite || !(now >= nextBite) || double.IsInfinity(now))
                return false;

            nextBite = now + (wolf ? 2 : 1.6);
            player.Damage(wolf ? 24 : 16, origin);
            return true;
        }
    }
}
