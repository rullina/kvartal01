using System;

namespace Kvartal.DemoReactions
{
    // One instance per standing actor. SwatBody owns falling, recovery and death.
    internal sealed class SwatBalance
    {
        const float StaggerSeconds = .35f, BurstSeconds = 2f;
        const float HeavyDamage = 50f, HeavyImpulseNs = 80f;
        float staggerLeft, penalty, burstLeft;
        int hits;

        public bool Staggered => staggerLeft > 0;
        public float AimFactor => 1f - penalty * (staggerLeft / StaggerSeconds);

        // Use the stronger signal from one impact. Armor modifies HP separately.
        public bool Hit(double damage, float impulseNs = 0f)
        {
            double strength = Math.Max(
                damage > 0 && !double.IsInfinity(damage) ? damage / HeavyDamage : 0,
                impulseNs > 0 && !float.IsInfinity(impulseNs) ? impulseNs / HeavyImpulseNs : 0);
            if (strength <= 0) return false;

            // Preserve the D2 three-hit window measured from the first hit.
            if (burstLeft <= 0)
            {
                burstLeft = BurstSeconds;
                hits = 0;
            }
            if (++hits >= 3 || strength >= 1)
            {
                Reset();
                return true;
            }

            // Successive light hits add to the unrecovered error. Never gate fire.
            penalty = Math.Min(.8f, 1f - AimFactor + .8f * (float)strength);
            staggerLeft = StaggerSeconds;
            return false;
        }

        public void Tick(float dt)
        {
            if (!(dt > 0) || float.IsInfinity(dt)) return;
            burstLeft = Remaining(burstLeft, dt);
            staggerLeft = Remaining(staggerLeft, dt);
        }

        // A hundred 20 ms ticks must expire a two-second window.
        static float Remaining(float left, float dt) => left - dt > .00001f ? left - dt : 0f;

        public void Reset()
        {
            staggerLeft = penalty = burstLeft = 0;
            hits = 0;
        }
    }
}
