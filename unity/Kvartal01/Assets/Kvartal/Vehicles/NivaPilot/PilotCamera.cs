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
        static readonly Vector3 ChaseOffset = new Vector3(0f, 2.1f, -5.4f);

        readonly Camera view;
        readonly PhysicsScene physics;
        readonly Collider[] occupied = new Collider[1];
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
            float allowed = offset.magnitude;
            if (physics.SphereCast(focus, ChaseRadius, direction, out RaycastHit hit, allowed,
                    NivaPilotCar.RoadMask, QueryTriggerInteraction.Ignore)) allowed = Mathf.Max(.25f, hit.distance - .08f);
            chaseDistance = chasing && allowed > chaseDistance
                ? Mathf.Lerp(chaseDistance, allowed, Damp(PullOutRate, deltaSeconds))
                : allowed;
            chasing = true;

            Vector3 eye = focus + direction * chaseDistance;
            Vector3 ahead = Quaternion.Euler(0f, chaseHeading, 0f) * Vector3.forward * .8f;
            view.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(focus + ahead - eye));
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
