using System;

namespace Kvartal.DemoReactions
{
    // Additive degrees and metres in actor space. Use the clip's own distance
    // phase, so a pause, pivot or reset never starts a second gait clock.
    internal readonly struct RifleCarry
    {
        public readonly float Bank, Pitch, Yaw, Roll, Lift, Tuck;

        public RifleCarry(float cycle, float travel, float running, float swivel, float aim)
        {
            // Fade out before the .95 firing threshold, even when running.
            float blend = Math.Min(1f, aim / .9f);
            float weight = travel * (1f - blend * blend * (3f - 2f * blend));
            float sprint = weight * running;
            float phase = cycle * (2f * MathF.PI);
            float sway = MathF.Sin(phase) * (weight + sprint);
            // Two heel contacts per cycle. The hands yield as the torso rises.
            float bounce = MathF.Sin(2f * phase) * (weight + sprint);
            Bank = -swivel * (3f * weight + 5f * sprint);
            Pitch = -7f * sprint + 1.25f * bounce;
            Yaw = -16f * sprint + 1.5f * sway;
            Roll = 10f * sprint + sway + .5f * Bank;
            Lift = .026f * sprint - .006f * bounce;
            Tuck = .042f * sprint;
        }
    }
}
