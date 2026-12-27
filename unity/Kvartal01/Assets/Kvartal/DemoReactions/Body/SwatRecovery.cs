using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.DemoReactions
{
    // Queries the same world that stopped the ragdoll. Hitboxes are ray-only in the
    // collision matrix, so excluding the actor layer would also hide every teammate.
    internal sealed class SwatRecovery
    {
        public System.Func<Vector3, bool> CanStandAt { get; set; }
        readonly Transform root;
        readonly int groundMask;
        readonly Collider[] nearby = new Collider[64];
        static readonly int occupants = CollisionLayers.ToUnityMask(
            CollisionLayers.Bit(CollisionLayers.Hitbox) | CollisionLayers.Bit(CollisionLayers.Player) |
            CollisionLayers.Bit(CollisionLayers.Vehicle) | CollisionLayers.Bit(CollisionLayers.MovementCapsule));

        public SwatRecovery(Transform root, int scenery)
        {
            this.root = root;
            groundMask = scenery & (1 | 1 << CollisionLayers.ToUnityLayer(CollisionLayers.World));
        }

        public bool TryFind(Vector3 pelvis, out Vector3 standing)
        {
            // All offsets are shorter than the clearance half-width. Even the shifted
            // volume contains the original pelvis column, so it cannot cross a wall.
            for (int i = 0; i <= 8; i++)
            {
                Vector3 at = pelvis;
                if (i > 0) at += Quaternion.Euler(0, (i - 1) * 45, 0) * Vector3.forward * .34f;
                if (!Support(at, .72f, out standing) || standing.y > pelvis.y - .025f) continue;
                if (standing.y <= root.position.y + .35f && IsSafe(standing)) return true;
            }
            standing = default;
            return false;
        }

        bool Support(Vector3 from, float distance, out Vector3 floor)
        {
            floor = default;
            if (!Physics.Raycast(from, Vector3.down, out var hit, distance, groundMask,
                    QueryTriggerInteraction.Ignore) || hit.rigidbody || hit.normal.y < .98f) return false;
            floor = hit.point;
            return true;
        }

        // A step is at most 5 cm. The destination box contains the entire
        // root segment, including the start, even on a very long frame.
        public bool TryStep(Vector3 at, Vector3 step, out Vector3 next, out bool ledge)
        {
            ledge = false;
            next = at;
            if (step.sqrMagnitude > .051f * .051f || !Clear(at + step)) return false;
            if (!Support(at + step + Vector3.up * .10f, .20f, out next))
            {
                ledge = Support(at + Vector3.up * .10f, .20f, out _);
                return false;
            }
            return Mathf.Abs(next.y - at.y) <= .035f && IsSafe(next);
        }

        public bool IsSafe(Vector3 standing)
        {
            // Sample the centre and both ends of each boot. Reject ledges and split treads.
            for (int i = 0; i < 5; i++)
            {
                var offset = i == 0 ? Vector3.zero : root.rotation * new Vector3(
                    (i & 1) == 0 ? -.15f : .15f, 0, i <= 2 ? -.15f : .18f);
                if (!Support(standing + offset + Vector3.up * .10f, .16f, out var foot) ||
                    Mathf.Abs(foot.y - standing.y) > .035f) return false;
            }
            return Clear(standing) && (CanStandAt == null || CanStandAt(standing));
        }

        bool Clear(Vector3 standing)
        {
            int count = Physics.OverlapBoxNonAlloc(standing + Vector3.up, new Vector3(.40f, .96f, .46f),
                nearby, root.rotation, Physics.AllLayers, QueryTriggerInteraction.Collide);
            if (count == nearby.Length) return false;
            for (int i = 0; i < count; ++i)
                if (Blocks(nearby[i])) return false;
            return true;
        }

        bool Blocks(Collider other) => !other.transform.IsChildOf(root) &&
            (!other.isTrigger || (occupants & (1 << other.gameObject.layer)) != 0);

        // A hand or foot may swing outside the standing box during the blend.
        public bool PoseClear(Collider[] shapes, Transform[] bones, Quaternion[] alignment)
        {
            int count = Physics.OverlapBoxNonAlloc(root.position + Vector3.up, new Vector3(2, 1, 2),
                nearby, Quaternion.identity, Physics.AllLayers, QueryTriggerInteraction.Collide);
            if (count == nearby.Length) return false;
            for (int i = 0; i < count; ++i)
            {
                var other = nearby[i];
                if (!Blocks(other)) continue;
                if (other.bounds.max.y <= root.position.y + .035f && !other.attachedRigidbody &&
                    (groundMask & (1 << other.gameObject.layer)) != 0) continue;
                for (int j = 0; j < shapes.Length; ++j)
                    if (Physics.ComputePenetration(shapes[j], bones[j].position, bones[j].rotation * alignment[j],
                            other, other.transform.position, other.transform.rotation, out var normal, out float depth)
                        && depth > .005f && !(normal.y > .98f && depth < .035f && !other.attachedRigidbody &&
                            (groundMask & (1 << other.gameObject.layer)) != 0)) return false;
            }
            return true;
        }
    }
}
