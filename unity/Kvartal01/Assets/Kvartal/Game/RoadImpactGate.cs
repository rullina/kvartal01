#if KVARTAL_ONE_MAP
using Kvartal.DemoCompare.Contracts;

namespace Kvartal.Game
{
    // One continuous hull contact per adult. Wheel load never grants damage.
    internal sealed class RoadImpactGate
    {
        bool hit, rolling;

        internal void Separate() => hit = rolling = false;
        internal void UnderCar() => rolling = true;

        internal static bool Approaching(float closing, float outward) =>
            outward > .5f && closing >= SandboxRules.HarmlessCarSpeed;

        internal RoadContactOutcome Decide(bool prone, bool cooldown, float closing, float outward)
        {
            if (hit) return RoadContactOutcome.AlreadyHit;
            if (cooldown) return RoadContactOutcome.Cooldown;
            // Once the low body enters the hull envelope, keep the native boxes and tyre
            // support active even if a rising torso briefly crosses the posture threshold.
            if (prone) UnderCar();
            if (rolling) return RoadContactOutcome.WrongPose;
            if (!(outward > .5f) || closing <= 0f) return RoadContactOutcome.Separating;
            if (!Approaching(closing, outward)) return RoadContactOutcome.BelowSpeed;
            hit = true;
            return RoadContactOutcome.Accepted;
        }
    }
}
#endif
