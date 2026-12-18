using System;
using Kvartal.Core.Player;

namespace Kvartal.Sandbox
{
    // Opt-in Win64 acceptance only. Observe the real pose; never move the player or synthesize input.
    internal sealed class SandboxStanceProbe
    {
        bool ready, down;
        int cycle = 1;
        float floor, standingEye, standingCapsule;

        internal string Observe(bool held, bool grounded, float feet, float eye, float capsule)
        {
            if (!grounded || cycle > 2) return null;
            if (!ready)
            {
                if (held || !Near(eye, PlayerLocomotion.StandingEyeHeight) ||
                    !Near(capsule, PlayerLocomotion.StandingHeight)) return null;
                floor = feet;
                standingEye = eye;
                standingCapsule = capsule;
                ready = true;
                return "ready";
            }
            if (!Near(feet, floor)) return null;
            if (!down && held && InCrouchRange(standingEye - eye) && InCrouchRange(standingCapsule - capsule))
            {
                down = true;
                return cycle + " down";
            }
            if (down && !held && Near(eye, standingEye) && Near(capsule, standingCapsule))
            {
                down = false;
                return cycle++ + " up";
            }
            return null;
        }

        static bool Near(float value, double target) => Math.Abs(value - target) <= .04;
        // The intended drop at rest is 0.58 m. A small tolerance allows for smoothing between frames.
        static bool InCrouchRange(float drop) => drop >= .54f && drop <= .62f;
    }
}
