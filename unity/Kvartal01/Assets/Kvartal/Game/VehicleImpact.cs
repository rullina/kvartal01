using System;
using System.Collections.Generic;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;

namespace Kvartal.Game
{
    internal readonly struct VehicleImpact
    {
        public readonly DamageInfo Damage;
        public readonly Vec3 Impulse;

        VehicleImpact(Vec3 origin, Vec3 impulse, double amount)
        {
            // One whole-body collision. The first limb callback must not select a bullet multiplier.
            Damage = new DamageInfo(amount, DamageKind.Collision, origin, "vehicle");
            Impulse = impulse;
        }

        // SI units. The normal points out of the car towards the person.
        public static VehicleImpact Estimate(float carKg, Vec3 origin, Vec3 carVelocity,
            Vec3 personVelocity, Vec3 outward)
        {
            if (!(carKg > 0) || !float.IsFinite(carKg) || !origin.IsFinite ||
                !carVelocity.IsFinite || !personVelocity.IsFinite || !outward.IsFinite) return default;

            var direction = outward.Normalized();
            float advance = carVelocity.Dot(direction);
            float closing = advance - personVelocity.Dot(direction);
            // An approaching runner cannot turn a parked car into a damage source.
            float speed = Math.Min(advance, closing);
            if (!(speed >= 2.5f) || !float.IsFinite(speed)) return default;

            const float adultKg = 75f;
            float reducedKg = adultKg / (1f + adultKg / carKg);
            float impulse = Math.Min(220f, .32f * reducedKg * speed);
            double damage = Math.Min(350d, reducedKg * (speed * speed - 4d) / 35d);
            return new VehicleImpact(origin, direction * impulse, damage);
        }
    }

    // One book per vehicle. Keep only the fixed cast (actor roots and shared player health).
    internal sealed class VehicleContactBook
    {
        const double Cooldown = .65, Separation = .1;
        readonly Dictionary<object, (double Seen, double Ready)> contacts = new();

        public void Reset() => contacts.Clear();

        // Stay callbacks refresh contact even if the original impact has cooled down.
        // No dependence on Exit, which Unity can omit when a collider is disabled.
        public void Stay(object person, double now)
        {
            if (contacts.TryGetValue(person, out var state))
                contacts[person] = (now, state.Ready);
        }

        bool Accept(object person, double now, in VehicleImpact hit)
        {
            if (contacts.TryGetValue(person, out var state) &&
                (now < state.Ready || now - state.Seen < Separation))
            {
                Stay(person, now);
                return false;
            }
            if (!(hit.Damage.Amount > 0)) return false;
            // Reserve before health events can re-enter.
            contacts[person] = (now, now + Cooldown);
            return true;
        }

        public bool Strike(IActor adult, double now, in VehicleImpact hit)
        {
            if (!adult.IsAlive || !(adult.Kind is "swat" or "police" or "civilian") ||
                !Accept(adult, now, hit)) return false;
            adult.TakeDamage(hit.Damage);
            return true;
        }

        public bool Strike(PlayerHealth player, bool seated, double now, in VehicleImpact hit)
        {
            if (seated || player.IsDowned || player.Invulnerable || !Accept(player, now, hit)) return false;
            player.Damage(hit.Damage.Amount, hit.Damage.Origin);
            return true;
        }
    }
}
