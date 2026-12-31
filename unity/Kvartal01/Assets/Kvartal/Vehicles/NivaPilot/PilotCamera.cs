using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.Vehicles.Pilot
{
    /// <summary>Camera poses: on foot with the exit blend, cabin and chase.</summary>
    sealed class PilotCamera
    {
        const float CabinPitch = 12f;
        const float ExitViewSeconds = .22f;
        const float ExitViewRadius = .08f; // Clearance around the camera's near plane.
        const float HeadingRate = 6f;   // 1/s: how fast the camera swings behind a turning car.
        const float PullOutRate = 4f;   // 1/s: ease back out after a wall. Pulling in is immediate.
        const float ChaseRadius = .2f;
        const float ChaseSkin = .08f;
        const float AboveRoof = 1.25f; // Above the 1 m focus, including clearance for the taller patrol car.
        static readonly int ChaseMask = CollisionLayers.ToUnityMask(LayerMasks.WorldAndVehicle);
        static readonly Vector3 ChaseOffset = new Vector3(0f, 2.1f, -5.4f);

        readonly Camera view;
        readonly PhysicsScene physics;
        readonly Collider[] occupied = new Collider[1];
        Collider[] overlaps = new Collider[8];
        RaycastHit[] hits = new RaycastHit[16];
        Vector3 exitEye;
        Quaternion exitRotation;
        float exitBlendRemaining;
        float chaseHeading, chaseDistance;
        bool chasing;

        public PilotCamera(Camera view, PhysicsScene physics)
        {
            this.view = view;
            this.physics = physics;
        }

        public bool Leaving => exitBlendRemaining > 0f;

        public void CancelExit() => exitBlendRemaining = 0f;

        public void BeginExit()
        {
            exitEye = view.transform.position;
            exitRotation = view.transform.rotation;
            exitBlendRemaining = ExitViewSeconds;
        }

        public void Foot(Vector3 eye, Quaternion rotation, float deltaSeconds, bool blockedFrame)
        {
            if (exitBlendRemaining > 0f)
            {
                // Check the current eye position instead of the one at the start of the exit.
                // If an obstacle later covers the target, keep the pose and leave the action disabled.
                if (!EyeClear(eye)) return;

                float remaining = blockedFrame ? exitBlendRemaining :
                    Mathf.Max(0f, exitBlendRemaining - Mathf.Max(0f, deltaSeconds));
                float t = Mathf.SmoothStep(0f, 1f, 1f - remaining / ExitViewSeconds);
                Vector3 candidate = Vector3.Lerp(exitEye, eye, t);
                // If an obstacle separates the poses, cut directly to the clear on-foot view.
                // Skip the Niva's own collider. Its solid body proxy includes the driver's seat.
                if (PathClear(view.transform.position, candidate))
                {
                    eye = candidate;
                    rotation = Quaternion.Slerp(exitRotation, rotation, t);
                }
                else
                {
                    remaining = 0f;
                }
                exitBlendRemaining = remaining;
            }
            view.transform.SetPositionAndRotation(eye, rotation);
        }

        public void Cabin(Transform vehicle, Vector3 driverEye, float yaw, float pitch) =>
            view.transform.SetPositionAndRotation(vehicle.TransformPoint(driverEye),
                vehicle.rotation * Quaternion.Euler(CabinPitch + pitch, yaw, 0f));

        /// <summary>The next chase pose starts directly behind the car.</summary>
        public void ResetChase() => chasing = false;

        /// <summary>Centred view that follows the car's heading smoothly. Yaw and pitch are the free look on top.</summary>
        public void Chase(Transform vehicle, float yaw, float pitch, float deltaSeconds)
        {
            Vector3 forward = Vector3.ProjectOnPlane(vehicle.forward, Vector3.up);
            // A car on its nose or tail has no usable heading: keep the last one.
            float target = forward.sqrMagnitude < .01f ? chaseHeading : Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            chaseHeading = chasing ? Mathf.LerpAngle(chaseHeading, target, Damp(HeadingRate, deltaSeconds)) : target;

            Vector3 focus = vehicle.position + Vector3.up;
            Vector3 offset = Quaternion.Euler(pitch, chaseHeading + yaw, 0f) * ChaseOffset;
            Vector3 direction = offset.normalized;
            // Enclose all four near-plane corners even when the camera looks off the cast axis.
            float near = view.nearClipPlane;
            float halfHeight = near * Mathf.Tan(view.fieldOfView * .5f * Mathf.Deg2Rad);
            float radius = Mathf.Max(ChaseRadius, Mathf.Sqrt(near * near +
                halfHeight * halfHeight * (1f + view.aspect * view.aspect)));
            bool clear = ChaseClear(vehicle, focus, radius);
            float allowed = clear ? Travel(vehicle, focus, direction, offset.magnitude, radius) : 0f;
            chaseDistance = chasing && allowed > chaseDistance
                ? Mathf.Lerp(chaseDistance, allowed, Damp(PullOutRate, deltaSeconds))
                : allowed;
            chasing = true;

            Vector3 arm = direction * chaseDistance;
            if (!clear)
            {
                // A sweep can miss a collider already covering its origin.
                if (!TryShortView(vehicle, focus, direction, radius, out arm)) return;
            }
            else if (chaseDistance < 3.5f && arm.y < AboveRoof)
            {
                // A retracted eye can land inside the driven car. Lift only through clear space,
                // and keep the whole sight line clear under a lintel or an overhang.
                float lift = (AboveRoof - arm.y) * Mathf.SmoothStep(0f, 1f, (3.5f - chaseDistance) / 1.25f);
                Vector3 raised = arm + Vector3.up * Travel(vehicle, focus + arm, Vector3.up, lift, radius);
                if (Travel(vehicle, focus, raised.normalized, raised.magnitude, radius) >= raised.magnitude)
                    arm = raised;
            }

            // Keep free look facing the same way when the arm retracts past the look-ahead point.
            Vector3 ahead = Quaternion.Euler(0f, chaseHeading, 0f) * Vector3.forward * .8f;
            Vector3 look = ahead - direction * Mathf.Max(1.5f, chaseDistance);
            look.y = -arm.y;
            view.transform.SetPositionAndRotation(focus + arm, Quaternion.LookRotation(look));
        }

        bool TryShortView(Transform vehicle, Vector3 focus, Vector3 direction, float radius, out Vector3 arm)
        {
            // The obstacle can be on either side of the pivot. Probe the roof first, then below a low ceiling.
            Vector3 step = -Vector3.ProjectOnPlane(direction, Vector3.up).normalized * (radius + ChaseSkin);
            arm = Vector3.up * AboveRoof;
            if (ChaseClear(vehicle, focus + arm, radius)) return true;
            for (int level = 0; level < 2; ++level)
            {
                Vector3 center = level == 0 ? Vector3.up * AboveRoof : Vector3.zero;
                for (int edge = 0; edge < 4; ++edge)
                {
                    arm = center + step;
                    if (ChaseClear(vehicle, focus + arm, radius)) return true;
                    step = new Vector3(step.z, 0f, -step.x);
                    arm += step; // Corner of the same square.
                    if (ChaseClear(vehicle, focus + arm, radius)) return true;
                }
            }
            return false;
        }

        bool ChaseClear(Transform vehicle, Vector3 point, float radius)
        {
            int count;
            while ((count = physics.OverlapSphere(point, radius, overlaps,
                ChaseMask, QueryTriggerInteraction.Ignore)) == overlaps.Length)
                overlaps = new Collider[overlaps.Length * 2];
            for (int i = 0; i < count; ++i)
                if (!overlaps[i].transform.IsChildOf(vehicle)) return false;
            return true;
        }

        float Travel(Transform vehicle, Vector3 start, Vector3 direction, float distance, float radius)
        {
            // Non-allocating hits are unordered. Retry a full buffer before choosing the nearest non-self hit.
            int count;
            while ((count = physics.SphereCast(start, radius, direction, hits, distance,
                ChaseMask, QueryTriggerInteraction.Ignore)) == hits.Length)
                hits = new RaycastHit[hits.Length * 2];
            for (int i = 0; i < count; ++i)
            {
                RaycastHit hit = hits[i];
                if (!hit.collider.transform.IsChildOf(vehicle))
                    distance = Mathf.Min(distance, Mathf.Max(0f, hit.distance - ChaseSkin));
            }
            return distance;
        }

        static float Damp(float rate, float deltaSeconds) => 1f - Mathf.Exp(-rate * Mathf.Max(0f, deltaSeconds));

        public bool EyeClear(Vector3 eye) => physics.OverlapSphere(eye, ExitViewRadius, occupied,
            NivaPilotCar.RoadMask, QueryTriggerInteraction.Ignore) == 0;

        bool PathClear(Vector3 from, Vector3 to)
        {
            // SphereCast misses obstacles that already contain the sphere.
            if (!EyeClear(from) || !EyeClear(to)) return false;
            Vector3 segment = to - from;
            float distance = segment.magnitude;
            return distance <= .0001f || !physics.SphereCast(from, ExitViewRadius, segment / distance,
                out _, distance, NivaPilotCar.RoadMask, QueryTriggerInteraction.Ignore);
        }
    }
}
