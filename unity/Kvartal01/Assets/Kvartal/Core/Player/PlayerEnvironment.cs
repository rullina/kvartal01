using System.Numerics;

namespace Kvartal.Core.Player
{
    public readonly struct PlayerInput
    {
        /// <summary>Godot axes with X right and Y corresponding to Z (negative forward).</summary>
        public Vector2 Move { get; }
        /// <summary>Rotation about +Y in radians in Godot coordinates.</summary>
        public double Yaw { get; }
        public bool ControlsEnabled { get; }
        public bool Crouch { get; }
        public bool Run { get; }
        public bool Aim { get; }
        public float RunCap { get; }
        public bool JumpHeld { get; }
        public bool ToggleProne { get; }
        private readonly bool? forwardHeld;
        private readonly bool? backHeld;
        /// <summary>Read W directly for ladders because W and S together give Move.Y = 0.</summary>
        public bool ForwardHeld => forwardHeld ?? Move.Y < 0;
        public bool BackHeld => backHeld ?? Move.Y > 0;

        public PlayerInput(Vector2 move, double yaw = 0, bool controlsEnabled = true, bool crouch = false,
            bool run = false, bool aim = false, float runCap = 1, bool jumpHeld = false, bool toggleProne = false,
            bool? forwardHeld = null, bool? backHeld = null)
        {
            this.forwardHeld = forwardHeld;
            this.backHeld = backHeld;
            Move = move;
            Yaw = yaw;
            ControlsEnabled = controlsEnabled;
            Crouch = crouch;
            Run = run;
            Aim = aim;
            RunCap = runCap;
            JumpHeld = jumpHeld;
            ToggleProne = toggleProne;
        }
    }

    public readonly struct PlayerCapsule
    {
        public float Diameter => PlayerLocomotion.CapsuleDiameter;
        public float Height { get; }
        public float CenterY => Height * 0.5f;

        internal PlayerCapsule(float height) => Height = height;
    }

    public readonly struct PlayerMotion
    {
        public Vector3 Velocity { get; }
        public bool IsGrounded { get; }

        public PlayerMotion(Vector3 velocity, bool isGrounded)
        {
            Velocity = velocity;
            IsGrounded = isGrounded;
        }
    }

    /// <summary>Player position and ladder zone lookup ("ladder" group, overlaps_body).</summary>
    public interface ILadderEnvironment
    {
        Vector3 Position { get; set; }
        LadderZone? OverlappingLadder();
    }

    public interface IPlayerEnvironment
    {
        bool IsGrounded { get; }

        /// <summary>Test upward capsule travel from foot level for ceiling contact.</summary>
        bool IsHeadBlocked(PlayerCapsule capsule, float upwardDistance);

        /// <summary>Resize the capsule around foot level, move and return post-collision velocity and ground contact.</summary>
        PlayerMotion Move(Vector3 velocity, PlayerCapsule capsule, double gameDelta);
    }
}
