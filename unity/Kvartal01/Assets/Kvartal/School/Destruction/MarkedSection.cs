using System;
using Kvartal.Contracts;

namespace Kvartal.School.Destruction
{
    public enum SectionStage { Intact, Cracked, UpperGone, Destroyed }

    // Separate upper and lower courses let a shot pass through before a walker can.
    public sealed class MarkedSection
    {
        public bool IsProp { get; }
        public double Health { get; private set; }
        public SectionStage Stage { get; private set; }
        public bool IsAlive => Stage != SectionStage.Destroyed;

        public MarkedSection(bool isProp)
        {
            IsProp = isProp;
            Reset();
        }

        public void Reset()
        {
            Health = IsProp ? 75 : 125;
            Stage = SectionStage.Intact;
        }

        public bool Apply(in DamageInfo hit)
        {
            if (!IsAlive || !(hit.Amount > 0) || double.IsInfinity(hit.Amount) ||
                (!IsProp && hit.Kind == DamageKind.Fire)) return false;

            Health = Math.Max(0, Health - hit.Amount);
            if (Health == 0) Stage = SectionStage.Destroyed;
            else if (!IsProp && Health <= 50) Stage = SectionStage.UpperGone;
            else if (Health <= (IsProp ? 50 : 100)) Stage = SectionStage.Cracked;
            return true;
        }
    }
}
