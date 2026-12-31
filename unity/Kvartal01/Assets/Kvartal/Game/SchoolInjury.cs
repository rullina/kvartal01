#if KVARTAL_SCHOOL || UNITY_EDITOR || !UNITY_5_3_OR_NEWER
using System;
using Kvartal.DemoCompare.ActorView;

namespace Kvartal.Game
{
    public enum SchoolLimb { LeftArm, RightArm, LeftLeg, RightLeg }

    public enum SchoolInjurySeverity { Healthy, Mild, Impaired, Severe, Severed }

    public readonly struct SchoolLimbInjury
    {
        public float Trauma { get; }
        public bool Severed { get; }

        public SchoolInjurySeverity Severity =>
            Severed ? SchoolInjurySeverity.Severed :
            Trauma >= SchoolInjury.RiseThreshold ? SchoolInjurySeverity.Severe :
            Trauma >= SchoolInjury.FunctionThreshold ? SchoolInjurySeverity.Impaired :
            Trauma > 0f ? SchoolInjurySeverity.Mild : SchoolInjurySeverity.Healthy;

        internal SchoolLimbInjury(float trauma, bool severed)
        {
            Trauma = trauma;
            Severed = severed;
        }
    }

    public sealed class SeveranceRequest
    {
        public SchoolLimb Limb { get; }
        public VisualSlot HitSlot { get; }

        internal SeveranceRequest(SchoolLimb limb, VisualSlot hitSlot)
        {
            Limb = limb;
            HitSlot = hitSlot;
        }
    }

    public sealed class SchoolInjury
    {
        internal const float FunctionThreshold = 25f;
        internal const float RiseThreshold = 35f;
        const float SeveranceThreshold = 65f;
        const float MaximumTrauma = 100f;
        const int LimbCount = 4;

        readonly SchoolLimbInjury[] limbs = new SchoolLimbInjury[LimbCount];
        readonly SeveranceRequest[] pending = new SeveranceRequest[LimbCount];

        public SchoolLimbInjury GetLimb(SchoolLimb limb)
        {
            var index = (int)limb;
            if (index < 0 || index >= LimbCount) throw new ArgumentOutOfRangeException(nameof(limb));
            return limbs[index];
        }

        public bool CanGripLeft => GetLimb(SchoolLimb.LeftArm).Trauma < FunctionThreshold;
        public bool CanGripRight => GetLimb(SchoolLimb.RightArm).Trauma < FunctionThreshold;

        public bool CanWalk =>
            GetLimb(SchoolLimb.LeftLeg).Trauma < FunctionThreshold &&
            GetLimb(SchoolLimb.RightLeg).Trauma < FunctionThreshold;

        public bool CanRise =>
            GetLimb(SchoolLimb.LeftArm).Trauma < RiseThreshold &&
            GetLimb(SchoolLimb.RightArm).Trauma < RiseThreshold &&
            GetLimb(SchoolLimb.LeftLeg).Trauma < RiseThreshold &&
            GetLimb(SchoolLimb.RightLeg).Trauma < RiseThreshold;

        public SeveranceRequest ApplyHit(VisualSlot slot, float damage, bool allowSeverance = false)
        {
            if (damage <= 0f || float.IsNaN(damage) || float.IsInfinity(damage) ||
                !TryDamageRule(slot, out var limb, out var multiplier)) return null;

            int index = (int)limb;
            var current = limbs[index];
            if (current.Severed) return null;

            float trauma = (float)Math.Min(MaximumTrauma, current.Trauma + (double)damage * multiplier);
            limbs[index] = new SchoolLimbInjury(trauma, false);
            if (!allowSeverance || trauma < SeveranceThreshold || pending[index] != null) return null;

            var request = new SeveranceRequest(limb, slot);
            pending[index] = request;
            return request;
        }

        public bool CompleteSeverance(SeveranceRequest request, bool detached)
        {
            if (request == null) return false;

            int index = (int)request.Limb;
            if (index < 0 || index >= LimbCount || !ReferenceEquals(pending[index], request)) return false;

            pending[index] = null;
            if (detached) limbs[index] = new SchoolLimbInjury(limbs[index].Trauma, true);
            return true;
        }

        public void Reset()
        {
            Array.Clear(limbs, 0, limbs.Length);
            Array.Clear(pending, 0, pending.Length);
        }

        static bool TryDamageRule(VisualSlot slot, out SchoolLimb limb, out float multiplier)
        {
            multiplier = 1f;
            switch (slot)
            {
                case VisualSlot.LeftUpperArm:
                    multiplier = .75f;
                    limb = SchoolLimb.LeftArm;
                    return true;
                case VisualSlot.RightUpperArm:
                    multiplier = .75f;
                    limb = SchoolLimb.RightArm;
                    return true;
                case VisualSlot.LeftHand:
                    multiplier = 1.25f;
                    limb = SchoolLimb.LeftArm;
                    return true;
                case VisualSlot.RightHand:
                    multiplier = 1.25f;
                    limb = SchoolLimb.RightArm;
                    return true;
                case VisualSlot.LeftForearm:
                    limb = SchoolLimb.LeftArm;
                    return true;
                case VisualSlot.RightForearm:
                    limb = SchoolLimb.RightArm;
                    return true;
                case VisualSlot.LeftThigh:
                case VisualSlot.LeftShin:
                case VisualSlot.LeftFoot:
                    limb = SchoolLimb.LeftLeg;
                    return true;
                case VisualSlot.RightThigh:
                case VisualSlot.RightShin:
                case VisualSlot.RightFoot:
                    limb = SchoolLimb.RightLeg;
                    return true;
                default:
                    limb = default;
                    return false;
            }
        }
    }
}
#endif
