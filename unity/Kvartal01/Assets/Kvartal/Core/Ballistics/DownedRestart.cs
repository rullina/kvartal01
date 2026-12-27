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
        public double Remaining => Math.Max(0.0, nextAuto - Elapsed);
        public bool Failed { get; private set; }
        public bool ManualOnly { get; private set; }
        public bool Pending { get; private set; }
        double nextAuto = AutoDelay;
        bool suspended;

        /// <summary>Use scaled game time. A rejected load gets one delayed retry, then fresh presses only.</summary>
        public bool Tick(double dt, bool downed, bool pressed, bool active = true, Func<bool> request = null)
        {
            if (!downed)
            {
                Elapsed = 0.0;
                nextAuto = AutoDelay;
                Pending = Failed = ManualOnly = suspended = false;
                return false;
            }
            if (Pending) return false;
            // Discard the resume edge too. Focus changes can synthesize a key press.
            if (!active || !(dt > 0.0) || double.IsInfinity(dt))
            {
                suspended = true;
                return false;
            }
            if (suspended) pressed = false;
            suspended = false;
            Elapsed += dt;
            if ((ManualOnly || Elapsed < nextAuto) && !(pressed && Elapsed >= ManualDelay)) return false;
            Pending = true;
            bool accepted = false;
            try
            {
                // With no callback, the caller consumes the one-shot signal directly.
                return accepted = request?.Invoke() ?? true;
            }
            finally
            {
                Pending = accepted;
                if (accepted) Failed = ManualOnly = false;
                else
                {
                    ManualOnly = Failed;
                    Failed = true;
                    nextAuto = Elapsed + AutoDelay;
                }
            }
        }
    }

    /// <summary>One scene transition shared by manual and death restarts.</summary>
    public sealed class RunRestart
    {
        public bool Pending { get; private set; }

        // Callers with synchronous, non-rejecting reloads signal failure by throwing.
        public void Request(Func<bool> checkpoint, Action reload) =>
            Request(checkpoint, () => { reload(); return true; });

        public bool Request(Func<bool> checkpoint, Func<bool> reload)
        {
            if (Pending) return false;
            // A callback can reenter before its outcome is known.
            Pending = true;
            bool accepted = false;
            try
            {
                return accepted = checkpoint?.Invoke() == true || reload();
            }
            finally
            {
                Pending = accepted;
            }
        }
    }
}
