#if UNITY_5_3_OR_NEWER
using UnityEngine;
using CoreVector3 = System.Numerics.Vector3;

namespace Kvartal.Core.Player.Adapter
{
    /// <summary>
    /// Связь чистого ядра игрока с физикой Unity. Ядро считает в осях Godot (вперёд −Z), Unity — вперёд +Z:
    /// перевод — смена знака Z (Contracts.UnityAxes). Не проверено в редакторе Unity: см. docs/unity/player-locomotion.md.
    /// </summary>
    public sealed class UnityPlayerWorld : IPlayerEnvironment, IStepProbe, ILadderEnvironment
    {
        /// <summary>floor_snap_length = 0,3 м.</summary>
        public const float FloorSnapLength = 0.3f;
        /// <summary>floor_max_angle = 50°.</summary>
        public const float FloorMaxAngle = 50f;
        public const float Radius = PlayerLocomotion.CapsuleDiameter * 0.5f;

        private readonly CharacterController controller;
        private readonly Transform body;
        private readonly int mask;
        private bool grounded;

        public UnityPlayerWorld(CharacterController controller, int layerMaskUnity)
        {
            this.controller = controller;
            body = controller.transform;
            mask = layerMaskUnity;
            controller.radius = Radius;
            controller.slopeLimit = FloorMaxAngle;
            controller.stepOffset = 0f;   // подъём делает StepUp
            controller.skinWidth = 0.01f;
        }

        public static CoreVector3 ToCore(Vector3 v) => new CoreVector3(v.x, v.y, -v.z);
        public static Vector3 ToUnity(CoreVector3 v) => new Vector3(v.X, v.Y, -v.Z);

        public bool IsGrounded => grounded;

        public void SetGrounded(bool value) => grounded = value;

        /// <summary>Капсула в данный момент: от ног вверх; радиус — как у CharacterController.</summary>
        private void CapsulePoints(Vector3 feet, float height, out Vector3 p1, out Vector3 p2)
        {
            p1 = feet + new Vector3(0, Radius, 0);
            p2 = feet + new Vector3(0, height - Radius, 0);
        }

        // ---- IPlayerEnvironment ----------------------------------------------------------------------------

        public bool IsHeadBlocked(PlayerCapsule capsule, float upwardDistance)
        {
            // Godot: test_move(капсула, UP * distance) и нормаль контакта смотрит вниз (потолок).
            CapsulePoints(body.position, capsule.Height, out var p1, out var p2);
            return Physics.CapsuleCast(p1, p2, Radius * 0.99f, Vector3.up, out RaycastHit hit, upwardDistance, mask,
                QueryTriggerInteraction.Ignore) && hit.normal.y < -0.01f;
        }

        public PlayerMotion Move(CoreVector3 velocity, PlayerCapsule capsule, double gameDelta)
        {
            controller.height = capsule.Height;
            controller.center = new Vector3(0, capsule.CenterY, 0);
            float dt = (float)gameDelta;
            Vector3 before = body.position;
            controller.Move(ToUnity(velocity) * dt);
            bool onGround = controller.isGrounded;
            if (!onGround && grounded && velocity.Y <= 0f)
                onGround = SnapToFloor();
            grounded = onGround;
            Vector3 applied = dt > 0f ? (body.position - before) / dt : Vector3.zero;
            // Вертикаль на земле: как у move_and_slide, скорость в пол обнуляется.
            if (onGround && applied.y < 0f)
                applied.y = 0f;
            return new PlayerMotion(ToCore(applied), onGround);
        }

        /// <summary>floor_snap_length: прижать к полу, если он ближе 0,3 м и не круче 50°.</summary>
        private bool SnapToFloor()
        {
            CapsulePoints(body.position, controller.height, out var p1, out var p2);
            if (!Physics.CapsuleCast(p1, p2, Radius * 0.99f, Vector3.down, out RaycastHit hit, FloorSnapLength, mask,
                    QueryTriggerInteraction.Ignore))
                return false;
            if (Vector3.Angle(hit.normal, Vector3.up) > FloorMaxAngle)
                return false;
            controller.Move(Vector3.down * hit.distance);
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
            if (!Physics.CapsuleCast(p1, p2, Radius * 0.99f, m / distance, out RaycastHit hit, distance, mask,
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
                    found = ladder.ToCore();   // как в Godot: побеждает последняя
            return found;
        }
    }
}
#endif
