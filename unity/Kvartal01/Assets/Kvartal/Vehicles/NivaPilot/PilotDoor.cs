using Kvartal.Contracts;
using Kvartal.Core.Player;
using UnityEngine;

namespace Kvartal.Vehicles.Pilot
{
    /// <summary>Where a person can board the car and where they can get out.</summary>
    sealed class PilotDoor
    {
        const float Reach = 2.1f;
        static readonly int ExitMask = CollisionLayers.ToUnityMask(LayerMasks.PlayerMove);

        readonly NivaPilotCar car;
        readonly CharacterController walker;
        readonly PhysicsScene physics;
        readonly Collider[] occupied = new Collider[1];

        public PilotDoor(NivaPilotCar car, CharacterController walker, PhysicsScene physics)
        {
            this.car = car;
            this.walker = walker;
            this.physics = physics;
        }

        public bool Reaches(Vector3 feet)
        {
            Vector3 door = car.DriverDoor;
            Vector3 offset = feet - door;
            return Mathf.Abs(offset.y) < walker.height &&
                Vector3.Dot(offset, car.transform.right) <= .15f &&
                Vector3.ProjectOnPlane(offset, Vector3.up).sqrMagnitude <= Reach * Reach &&
                HasAccess(feet, door);
        }

        /// <summary>Driver side first, then passenger side. False when neither has room to stand.</summary>
        public bool TryExit(PilotCamera camera, out Vector3 feet) =>
            TrySide(-1f, camera, out feet) || TrySide(1f, camera, out feet);

        bool TrySide(float side, PilotCamera camera, out Vector3 feet)
        {
            Vector3 probe = car.transform.TransformPoint(new Vector3(1.48f * side, 1.6f, 0f));
            feet = default;
            if (!physics.Raycast(probe, Vector3.down, out RaycastHit floor, 2.5f,
                    NivaPilotCar.RoadMask, QueryTriggerInteraction.Ignore) || floor.normal.y < .7f) return false;

            feet = floor.point + Vector3.up * .035f;
            float radius = walker.radius;
            Vector3 bottom = feet + Vector3.up * radius;
            Vector3 top = feet + Vector3.up * (walker.height - radius);
            return camera.EyeClear(feet + Vector3.up * (float)PlayerLocomotion.StandingEyeHeight) &&
                HasAccess(feet, car.DoorPosition(side)) &&
                physics.OverlapCapsule(bottom, top, radius, occupied, ExitMask, QueryTriggerInteraction.Ignore) == 0;
        }

        bool HasAccess(Vector3 feet, Vector3 door)
        {
            Vector3 origin = feet + Vector3.up * (walker.height * .5f);
            Vector3 path = door - origin;
            return !physics.Raycast(origin, path.normalized, path.magnitude, NivaPilotCar.RoadMask,
                QueryTriggerInteraction.Ignore);
        }
    }
}
