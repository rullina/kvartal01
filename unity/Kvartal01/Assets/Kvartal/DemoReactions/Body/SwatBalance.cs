using System;
using Kvartal.Contracts;

namespace Kvartal.DemoReactions
{
    // Adapted from Claude's #456 Footing. Raw impacts affect balance separately from HP.
    internal sealed class SwatBalance
    {
        const double Hold = .4, Recovery = .6, StumbleAt = .55, SteadyAt = .30;
        double load, hold, clock, flinch;
        public float Balance => (float)(1 - load);
        public bool Staggered { get; private set; }
        public bool Reacting => Staggered || flinch > 0;
        public Vec3 Drift { get; private set; }
        public float SwayPitch => (float)(9 * load * Math.Sin(clock * 5.1 + 1.7));

        // True transfers control to the ragdoll. One event contributes one load.
        public bool Hit(string zone, double damage, bool armored, Vec3 push)
        {
            if (!(damage > 0) || !double.IsFinite(damage)) return false;
            if (zone == "head" || damage >= 50) return true;
            double share = zone switch
            {
                "leg" => .42, "torso" => armored ? .24 : .40, "arm" => .16, _ => .30
            };
            double rounds = damage / 25;
            return Disturb(share * rounds, push, (float)((armored && zone == "torso" ? 1.1 : .7) * rounds));
        }

        public bool Vehicle(float impulseNs, Vec3 push)
        {
            if (!(impulseNs > 0) || !float.IsFinite(impulseNs)) return false;
            return impulseNs >= 80 || Disturb(impulseNs / 80d, push, impulseNs / 75f);
        }

        bool Disturb(double amount, Vec3 push, float speed)
        {
            load = Math.Min(1, load + amount);
            if (load >= 1) return true;
            hold = Hold;
            flinch = .35;
            Staggered |= load >= StumbleAt;
            if (Staggered && push.IsFinite)
            {
                Drift += push.WithY(0).Normalized() * speed;
                if (Drift.Length > 1.6f) Drift = Drift.Normalized() * 1.6f;
            }
            return false;
        }

        public void Tick(float dt)
        {
            if (!(dt > 0) || !float.IsFinite(dt)) return;
            clock += dt;
            flinch = Math.Max(0, flinch - dt);
            load = Math.Max(0, load - Recovery * Math.Max(0, dt - hold));
            hold = Math.Max(0, hold - dt);
            Drift *= (float)Math.Exp(-2.5 * dt);
            if (load <= SteadyAt)
            {
                Staggered = false;
                Brace();
            }
        }

        public void Brace() => Drift = Vec3.Zero;

        public void Stand()
        {
            Reset();
            load = .45;
        }

        public void Reset()
        {
            load = hold = clock = flinch = 0;
            Staggered = false;
            Brace();
        }
    }
}
