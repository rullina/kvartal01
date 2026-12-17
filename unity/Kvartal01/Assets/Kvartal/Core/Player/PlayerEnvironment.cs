using System.Numerics;

namespace Kvartal.Core.Player
{
    public readonly struct PlayerInput
    {
        /// <summary>Оси Godot: X вправо, компонент Y соответствует Z (вперёд — отрицательный).</summary>
        public Vector2 Move { get; }
        /// <summary>Поворот вокруг +Y в радианах в системе координат Godot.</summary>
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
        /// <summary>W для лестницы (клавиша, а не ось Move: W и S вместе дают Move.Y = 0).</summary>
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

    /// <summary>Положение игрока и поиск зоны лестницы (группа "ladder", overlaps_body).</summary>
    public interface ILadderEnvironment
    {
        Vector3 Position { get; set; }
        LadderZone? OverlappingLadder();
    }

    public interface IPlayerEnvironment
    {
        bool IsGrounded { get; }

        /// <summary>Проверяет ход переданной капсулы от уровня ног вверх и определяет контакт с потолком.</summary>
        bool IsHeadBlocked(PlayerCapsule capsule, float upwardDistance);

        /// <summary>Меняет капсулу вокруг уровня ног, выполняет движение и возвращает скорость после столкновений и опору.</summary>
        PlayerMotion Move(Vector3 velocity, PlayerCapsule capsule, double gameDelta);
    }
}
