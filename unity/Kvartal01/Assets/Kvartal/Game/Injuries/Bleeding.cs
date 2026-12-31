using System;

namespace Kvartal.Game.Injuries
{
    // Per life. Each hit adds up to eight one-second pulses on the existing clock.
    public sealed class Bleeding
    {
        const int Duration = 8;
        const double MaxPending = 20;
        readonly double[] pulses = new double[Duration];
        int count;
        double elapsed;
        double stain;

        public bool Active => count > 0;
        public double RemainingDamage { get; private set; }
        public double SecondsLeft => count - elapsed;
        public float Severity01 => (float)(RemainingDamage / MaxPending);
        public float Stain01 => (float)stain;

        public void Hit(double lostHp)
        {
            if (!(lostHp > 0) || double.IsInfinity(lostHp)) return;
            stain = Math.Min(1, stain + lostHp / 150);
            double added = Math.Min(lostHp * 0.2, MaxPending - RemainingDamage);
            double share = added / Duration;
            if (share <= 0) return;

            // Preserve every earlier deadline even if another hit arrives each frame.
            for (int i = 0; i < Duration; i++) pulses[i] += share;
            RemainingDamage += added;
            count = Duration;
        }

        // Returns one combined HP loss, even across a long frame.
        public double Advance(double seconds)
        {
            if (!Active || !(seconds > 0) || double.IsInfinity(seconds)) return 0;
            elapsed += seconds;
            double due = 0;
            while (Active && elapsed >= 1 - 1e-10)
            {
                elapsed = Math.Max(0, elapsed - 1);
                due += pulses[0];
                Array.Copy(pulses, 1, pulses, 0, --count);
                pulses[count] = 0;
            }
            if (!Active) elapsed = 0;
            RemainingDamage = Active ? Math.Max(0, RemainingDamage - due) : 0;
            stain = Math.Min(1, stain + due / 40);
            return due;
        }

        public bool Clot()
        {
            if (!Active) return false;
            Array.Clear(pulses, 0, Duration);
            count = 0;
            RemainingDamage = elapsed = 0;
            return true;
        }

        public void Reset()
        {
            Clot();
            stain = 0;
        }
    }
}
