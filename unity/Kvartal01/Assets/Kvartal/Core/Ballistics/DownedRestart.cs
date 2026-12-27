using System;

namespace Kvartal.Core.Ballistics
{
    /// <summary>Time from the player going down to one fight restart. The HUD draws it.</summary>
    public sealed class DownedRestart
    {
        /// <summary>Seconds before a key press counts, so a held or late key cannot skip the death screen.</summary>
        public const double ManualDelay = 1.0;
        /// <summary>Seconds before the fight restarts without input.</summary>
        public const double AutoDelay = 4.0;

        public double Elapsed { get; private set; }
        public double Remaining => Math.Max(0.0, AutoDelay - Elapsed);
        bool fired, suspended;

        /// <summary>Return true once per death, when the restart is due. Scaled dt keeps a paused game waiting.</summary>
        public bool Tick(double dt, bool downed, bool pressed, bool active = true)
        {
            if (!downed)
            {
                Elapsed = 0.0;
                fired = suspended = false;
                return false;
            }
            if (fired) return false;
            // Discard the resume edge too. Focus changes can synthesize a key press.
            if (!active || !(dt > 0.0) || double.IsInfinity(dt))
            {
                suspended = true;
                return false;
            }
            if (suspended) pressed = false;
            suspended = false;
            Elapsed += dt;
            if (Elapsed < AutoDelay && !(pressed && Elapsed >= ManualDelay)) return false;
            fired = true;
            return true;
        }
    }

    /// <summary>One scene transition shared by manual and death restarts.</summary>
    public sealed class RunRestart
    {
        public bool Pending { get; private set; }

        public void Request(Func<bool> checkpoint, Action reload)
        {
            if (Pending) return;
            // The callback may synchronously request another restart.
            Pending = true;
            if (checkpoint?.Invoke() != true) reload();
        }
    }
}
