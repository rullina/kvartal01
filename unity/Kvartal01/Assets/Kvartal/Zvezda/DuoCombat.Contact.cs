using System;
using UnityEngine;

namespace Kvartal.I13
{
    public sealed partial class DuoCombat
    {
        const int FighterMask = 1 << 9; // Officer's Segment trigger colliders
        const int ObstacleMask = (1 << 0) | (1 << 8) | (1 << 10); // Default, Kvartal.World, Kvartal.Vehicle
        Collider[] candidates = new Collider[32];

        void ResolveContact(Vector3 eye, Vector3 start, Vector3 end)
        {
            Vector3 travel = end - start;
            float length = travel.magnitude;
            if (length < .00001f) return;
            Vector3 direction = travel / length;

            Physics.SyncTransforms();
            // Casts cannot report a collider that already contains their origin.
            if (Physics.CheckSphere(eye, .015f, ObstacleMask, QueryTriggerInteraction.Ignore) ||
                Physics.CheckSphere(start, DuoPunch.Radius, ObstacleMask, QueryTriggerInteraction.Ignore))
            {
                punch.Resolve();
                return;
            }

            bool stopped = Physics.SphereCast(start, DuoPunch.Radius, direction, out RaycastHit wall,
                length, ObstacleMask, QueryTriggerInteraction.Ignore);
            var first = new DuoPunchContact(stopped ? Mathf.Clamp01(wall.distance / length) : float.PositiveInfinity);
            Segment target = null;
            Vector3 contact = default;
            int count = CollectCandidates(start, end);
            for (int i = 0; i < count; i++)
            {
                if (!(candidates[i] is SphereCollider sphere) ||
                    !sphere.TryGetComponent(out Segment segment) || !segment.isActiveAndEnabled) continue;

                // Officer uses SphereCollider. Its world AABB extents give the scaled sphere radius.
                Bounds bounds = sphere.bounds;
                Vector3 center = bounds.center;
                float radius = bounds.extents.x;
                var candidate = new DuoPunchContact(start, end, center, radius);
                if (!candidate.Before(first)) continue;

                Vector3 point = candidate.Point(start, end, center, radius, direction);
                if (Physics.Linecast(eye, point, ObstacleMask, QueryTriggerInteraction.Ignore)) continue;

                first = candidate;
                target = segment;
                contact = point;
            }

            Array.Clear(candidates, 0, count);
            if (target || stopped) punch.Resolve();
            if (target) onPunch(target, strikeOrigin, contact, direction);
        }

        int CollectCandidates(Vector3 start, Vector3 end)
        {
            while (true)
            {
                int count = Physics.OverlapCapsuleNonAlloc(start, end, DuoPunch.Radius, candidates,
                    FighterMask, QueryTriggerInteraction.Collide);
                if (count < candidates.Length) return count;
                candidates = new Collider[candidates.Length * 2];
            }
        }
    }
}
