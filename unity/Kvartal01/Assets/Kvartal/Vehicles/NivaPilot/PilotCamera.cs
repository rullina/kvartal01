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
        static readonly Vector3 ChaseOffset = new Vector3(2.8f, 2.2f, -4.8f);

        readonly Camera view;
        readonly PhysicsScene physics;
        readonly Collider[] occupied = new Collider[1];
        Vector3 exitEye;
        Quaternion exitRotation;
        float exitBlendRemaining;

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

        public void Chase(Transform vehicle, float yaw, float pitch)
        {
            Vector3 forward = Vector3.ProjectOnPlane(vehicle.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < .01f) forward = Vector3.forward;
            Quaternion heading = Quaternion.LookRotation(forward) * Quaternion.Euler(0f, yaw, 0f);
            Vector3 focus = vehicle.position + Vector3.up * .85f;
            Vector3 offset = heading * (Quaternion.Euler(pitch, 0f, 0f) * ChaseOffset);
            Vector3 direction = offset.normalized;
            float distance = offset.magnitude;
            if (physics.SphereCast(focus, .2f, direction, out RaycastHit hit, distance,
                    NivaPilotCar.RoadMask, QueryTriggerInteraction.Ignore)) distance = Mathf.Max(.25f, hit.distance - .08f);
            Vector3 eye = focus + direction * distance;
            view.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(focus + forward * .8f - eye));
        }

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
