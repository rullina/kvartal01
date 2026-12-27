#if UNITY_5_3_OR_NEWER
using UnityEngine;
using CoreVector3 = System.Numerics.Vector3;

namespace Kvartal.Core.Player.Adapter
{
    /// <summary>
    /// Connect player logic to Unity physics. Convert Godot forward −Z to Unity forward +Z
    /// by negating Z (Contracts.UnityAxes). Unverified in Unity Editor. See docs/unity/player-locomotion.md.
    /// </summary>
    public sealed class UnityPlayerWorld : IPlayerEnvironment, IStepProbe, ILadderEnvironment
    {
        /// <summary>floor_snap_length = 0.3 m.</summary>
        public const float FloorSnapLength = 0.3f;
        /// <summary>floor_max_angle = 50°.</summary>
        public const float FloorMaxAngle = 50f;
        public const float Radius = PlayerLocomotion.CapsuleDiameter * 0.5f;

        private readonly CharacterController controller;
        private readonly Transform body;
        private readonly int mask;
        private readonly PhysicsScene physics;
        private bool grounded;

        public UnityPlayerWorld(CharacterController controller, int layerMaskUnity)
            : this(controller, layerMaskUnity, Physics.defaultPhysicsScene) { }

        public UnityPlayerWorld(CharacterController controller, int layerMaskUnity, PhysicsScene scene)
        {
            physics = scene;
            this.controller = controller;
            body = controller.transform;
            mask = layerMaskUnity;
            controller.radius = Radius;
            controller.slopeLimit = FloorMaxAngle;
            controller.stepOffset = 0f;   // StepUp handles climbing steps.
            controller.skinWidth = 0.01f;
        }

        public static CoreVector3 ToCore(Vector3 v) => new CoreVector3(v.x, v.y, -v.z);
        public static Vector3 ToUnity(CoreVector3 v) => new Vector3(v.X, v.Y, -v.Z);

        public bool IsGrounded => grounded;

        /// <summary>Keep floor contact on shallow grades during very short moves far from the origin.</summary>
        public bool FollowWalkableSlopes { get; set; }

        public void SetGrounded(bool value) => grounded = value;

        /// <summary>Current capsule extends up from the feet with the CharacterController radius.</summary>
        private void CapsulePoints(Vector3 feet, float height, out Vector3 p1, out Vector3 p2)
        {
            p1 = feet + new Vector3(0, Radius, 0);
            p2 = feet + new Vector3(0, height - Radius, 0);
        }

        // ---- IPlayerEnvironment ----------------------------------------------------------------------------

        public bool IsHeadBlocked(PlayerCapsule capsule, float upwardDistance)
        {
            // Godot test_move(capsule, UP * distance) with a downward contact normal (ceiling).
            CapsulePoints(body.position, capsule.Height, out var p1, out var p2);
            return physics.CapsuleCast(p1, p2, Radius * 0.99f, Vector3.up, out RaycastHit hit, upwardDistance, mask,
                QueryTriggerInteraction.Ignore) && hit.normal.y < -0.01f;
        }

        public PlayerMotion Move(CoreVector3 velocity, PlayerCapsule capsule, double gameDelta)
        {
            controller.height = capsule.Height;
            controller.center = new Vector3(0, capsule.CenterY, 0);
            float dt = (float)gameDelta;
            Vector3 before = body.position;
            Vector3 requested = ToUnity(velocity);
            Vector3 motion = requested * dt;
            CollisionFlags flags = controller.Move(motion);
            bool onGround = controller.isGrounded;
            if (!onGround && grounded && velocity.Y <= 0f)
                onGround = SnapToFloor();
            grounded = onGround;
            Vector3 delta = body.position - before;
            Vector3 applied = dt > 0f ? delta / dt : Vector3.zero;
            // At 1.1 km a single float increment is 0.122 mm. Feeding that error into
            // the next millisecond tick can keep a stopped walker sliding indefinitely.
            if (FollowWalkableSlopes && dt > 0f && (flags & CollisionFlags.Sides) == 0)
            {
                const float rounding = .00015f;
                if (Mathf.Abs(delta.x - motion.x) < rounding) applied.x = requested.x;
                if (Mathf.Abs(delta.z - motion.z) < rounding) applied.z = requested.z;
            }
            // A rise along the floor must not seed an upward impulse on the next tick.
            if (onGround && (applied.y < 0f || (FollowWalkableSlopes && velocity.Y <= 0f)))
                applied.y = 0f;
            return new PlayerMotion(ToCore(applied), onGround);
        }

        /// <summary>floor_snap_length snaps to floors closer than 0.3 m and no steeper than 50°.</summary>
        private bool SnapToFloor()
        {
            // A cast starting inside the floor can miss it. Lift only the query by two
            // skin widths and subtract that distance again to keep the same step limit.
            float lift = FollowWalkableSlopes ? 2f * controller.skinWidth : 0f;
            CapsulePoints(body.position + Vector3.up * lift, controller.height, out var p1, out var p2);
            if (!physics.CapsuleCast(p1, p2, Radius * 0.99f, Vector3.down, out RaycastHit hit, FloorSnapLength + lift, mask,
                    QueryTriggerInteraction.Ignore))
                return false;
            if (Vector3.Angle(hit.normal, Vector3.up) > FloorMaxAngle)
                return false;
            if (hit.distance > lift)
                controller.Move(Vector3.down * (hit.distance - lift));
            return true;
        }

        // ---- IStepProbe ------------------------------------------------------------------------------------

        public StepHit TestMove(CoreVector3 offset, CoreVector3 motion, int maxCollisions)
        {
            Vector3 feet = body.position + ToUnity(offset);
            CapsulePoints(feet, controller.height, out var p1, out var p2);
            Vector3 m = ToUnity(motion);
            float distance = m.magnitude;
            if (distance < 1e-6f)
                return StepHit.None;
            if (!physics.CapsuleCast(p1, p2, Radius * 0.99f, m / distance, out RaycastHit hit, distance, mask,
                    QueryTriggerInteraction.Ignore))
                return StepHit.None;
            return new StepHit(true, ToCore(hit.normal), hit.distance);
        }

        public void Raise(float meters)
        {
            body.position += new Vector3(0, meters, 0);
            Physics.SyncTransforms();
        }

        // ---- ILadderEnvironment ----------------------------------------------------------------------------

        public CoreVector3 Position
        {
            get => ToCore(body.position);
            set
            {
                body.position = ToUnity(value);
                Physics.SyncTransforms();
            }
        }

        public LadderZone? OverlappingLadder()
        {
            LadderZone? found = null;
            Bounds me = controller.bounds;
            foreach (PlayerLadder ladder in PlayerLadder.All)
                if (ladder.zone != null && ladder.zone.bounds.Intersects(me))
                    found = ladder.ToCore();   // Last match wins as in Godot.
            return found;
        }
    }
}
#endif
