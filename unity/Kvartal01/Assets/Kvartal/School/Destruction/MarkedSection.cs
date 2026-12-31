using System;
using Kvartal.Contracts;

namespace Kvartal.School.Destruction
{
    public enum SectionStage { Intact, Cracked, UpperGone, Destroyed }

    // Separate upper and lower courses let a shot pass through before a walker can.
    public sealed class MarkedSection
    {
        double nextRam;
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
            nextRam = 0;
            Health = IsProp ? 75 : 125;
            Stage = SectionStage.Intact;
        }

        // A two-course wall and a multi-collider car can report one strike several times.
        // Share the gate across both courses. Slow pushes and glancing passes consume no time.
        public bool TryRam(double mass, double normalSpeed, double time, Vec3 origin, out DamageInfo hit)
        {
            hit = default;
            if (IsProp || !IsAlive || !(time >= nextRam) || !(mass > 300) || !(normalSpeed > 4) ||
                double.IsInfinity(time) || double.IsInfinity(mass) || double.IsInfinity(normalSpeed)) return false;
            nextRam = time + .25;
            int damage = normalSpeed >= 12 ? 125 : normalSpeed >= 8 ? 75 : 25;
            hit = new DamageInfo(damage, DamageKind.Collision, origin, "vehicle");
            return true;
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
