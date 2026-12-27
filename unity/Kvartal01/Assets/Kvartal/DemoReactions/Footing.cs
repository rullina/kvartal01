using System;
using Kvartal.Contracts;

namespace Kvartal.DemoReactions
{
    public enum HitReaction { Flinch, Stumble, Fall }

    // Engine-free footing: hits add load, time removes it after a short hold. 0 is steady, 1 loses it.
    // Any body (PhysX, ARSA, Open Delirium++) feeds it and reads the reaction, drift and aim sway.
    public sealed class Footing
    {
        public const double StumbleAt = .55, SteadyAt = .3, Shaken = .45, HeavyDamage = 50;
        public const double RoundDamage = 25, SwayDegrees = 9;
        const double HoldSeconds = .4, Recovery = .6, Drag = 2.5;
        const float MaxDrift = 1.6f;

        double hold, clock;

        public double Load { get; private set; }
        public bool Stumbling { get; private set; }
        /// <summary>Horizontal velocity of the recovery steps, m/s.</summary>
        public Vec3 Drift { get; private set; }
        public double SwayYaw => SwayDegrees * Load * Math.Sin(clock * 7.3);
        public double SwayPitch => SwayDegrees * Load * Math.Sin(clock * 5.1 + 1.7);

        /// <summary>Damage is the raw round, before zone scaling. Plate covers the torso only.</summary>
        public HitReaction Hit(string zone, double damage, bool plate, Vec3 direction)
        {
            if (!(damage > 0)) return Stumbling ? HitReaction.Stumble : HitReaction.Flinch;
            // A plated torso needs a long series. One head hit or one heavy hit drops.
            double share = zone switch
            {
                "head" => 1, "leg" => .42, "torso" => plate ? .24 : .4, "arm" => .16, _ => .3
            };
            double rounds = damage / RoundDamage;
            Load = Math.Min(1, Load + share * rounds);
            hold = HoldSeconds;
            if (damage >= HeavyDamage || Load >= 1)
            {
                Lose();
                return HitReaction.Fall;
            }
            Stumbling |= Load >= StumbleAt;
            if (!Stumbling) return HitReaction.Flinch;
            // The plate stops the round, so more of its push reaches the body.
            float push = (float)((plate && zone == "torso" ? 1.1 : .7) * rounds);
            var drift = Drift + direction.WithY(0).Normalized() * push;
            if (drift.Length > MaxDrift) drift = drift.Normalized() * MaxDrift;
            Drift = drift;
            return HitReaction.Stumble;
        }

        public void Step(double dt)
        {
            if (!(dt > 0)) return;
            clock += dt;
            double recovering = Math.Max(0, dt - hold);
            hold = Math.Max(0, hold - dt);
            Load = Math.Max(0, Load - Recovery * recovering);
            Drift *= (float)Math.Max(0, 1 - Drag * dt);
            if (Load <= SteadyAt)
            {
                Stumbling = false;
                Drift = Vec3.Zero;
            }
        }

        /// <summary>A wall took the step.</summary>
        public void Brace() => Drift = Vec3.Zero;

        public void Lose()
        {
            Load = 1;
            Stumbling = false;
            Drift = Vec3.Zero;
        }

        /// <summary>Back on the feet, still shaken.</summary>
        public void Stand()
        {
            Load = Shaken;
            hold = 0;
        }

        public void Reset()
        {
            Load = hold = clock = 0;
            Stumbling = false;
            Drift = Vec3.Zero;
        }
    }
}
