#if KVARTAL_ONE_MAP
using System;
using Kvartal.DemoCompare.ActorView;
using Kvartal.DemoCompare.Contracts;

namespace Kvartal.Game
{
    // One lifetime of a fitted adult. The backend remains the sole owner of HP and Down.
    internal sealed class SchoolInjuryControl
    {
        readonly SchoolInjury limbs = new SchoolInjury();
        internal bool Adult { get; private set; }
        internal bool RecoveryBlocked { get; private set; }
        internal bool CanWalk => Adult && limbs.CanWalk;
        internal bool CanGripLeft => Adult && limbs.CanGripLeft;
        internal bool CanGripRight => Adult && limbs.CanGripRight;
        internal SchoolLimbInjury Limb(SchoolLimb limb) => limbs.GetLimb(limb);

        // These two vetted DemoCompareModels resources are the entire target list.
        // Do not infer eligibility from age, height, clothing or an arbitrary renderer.
        internal void BindAdultRig(string resourceName, bool civilian)
        {
            if (Adult || resourceName != (civilian ? "Civilian" : "Tactical"))
                throw new InvalidOperationException("Unrecognized or duplicate school adult rig");
            Adult = true;
        }

        internal SeveranceRequest Record(PoseSource source, int id, float amount, float life, bool detach)
        {
            if (!Adult || !(life > SandboxRules.DownHealth) || float.IsInfinity(life) ||
                !(amount > 0) || float.IsInfinity(amount) || !NativePoseMap.TrySlot(source, id, out var slot))
                return null;
            var request = limbs.ApplyHit(slot, amount, detach);
            RecoveryBlocked |= !limbs.CanRise || life <= 35f;
            return request;
        }

        internal void Complete(SeveranceRequest request, bool detached)
        {
            if (!limbs.CompleteSeverance(request, detached))
                throw new InvalidOperationException("Mismatched school detachment");
        }

        internal bool CanGrip(PoseSource source, int hand)
        {
            if (!Adult || !NativePoseMap.TrySlot(source, hand, out var slot)) return false;
            return slot == VisualSlot.LeftHand ? CanGripLeft : slot == VisualSlot.RightHand && CanGripRight;
        }

        // Preserve one-handed fire and the original grounded delay. Never report a
        // standing recovery, or start a new standing attack, while recovery is blocked.
        internal bool StandingGuard(bool standing, bool hostile, bool ready) =>
            standing && hostile && ready && !RecoveryBlocked && CanGripRight;

        internal bool GroundFire(long proneTicks) => RecoveryBlocked && CanGripRight && proneTicks >= 35;

        internal void Reset()
        {
            limbs.Reset();
            Adult = RecoveryBlocked = false;
        }
    }
}
#endif
