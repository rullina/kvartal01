using System;

namespace Kvartal.DemoReactions
{
    // Per encounter. A permit spans the .13 s gaps in one burst. An officer
    // losing sight stops renewing even if the individual peek has not ended.
    public sealed class SquadFireControl
    {
        public const int Capacity = 4;
        const int MaxShooters = 2;
        const double PermitSeconds = .25, ReportInterval = .6;
        readonly double[] expires = new double[Capacity], nextReport = new double[Capacity];

        public void Reset()
        {
            Array.Clear(expires, 0, Capacity);
            Array.Clear(nextReport, 0, Capacity);
        }

        public bool TryReserve(int slot, double now, int eligibleMask, out bool report)
        {
            report = false;
            if ((uint)slot >= Capacity || !double.IsFinite(now) || now < 0) return false;
            int others = 0;
            for (int i = 0; i < Capacity; ++i)
            {
                if ((eligibleMask & (1 << i)) == 0) expires[i] = 0;
                if (i != slot && expires[i] > now) ++others;
            }
            if ((eligibleMask & (1 << slot)) == 0 || others >= MaxShooters) return false;
            expires[slot] = now + PermitSeconds;
            report = now >= nextReport[slot];
            if (report) nextReport[slot] = now + ReportInterval;
            return true;
        }
    }
}
