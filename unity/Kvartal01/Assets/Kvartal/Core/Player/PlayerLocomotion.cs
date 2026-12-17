using System;
using System.Numerics;

namespace Kvartal.Core.Player
{
    public sealed class PlayerLocomotion
    {
        public const float CapsuleDiameter = 0.58f;
        public const double StandingHeight = 1.74;
        public const double StandingEyeHeight = 1.59;
        public const double WalkSpeed = 3.48;
        public const double RunSpeed = 6.0;
        public const double AimSpeed = 2.15;
        public const double JumpSpeed = 4.65;
        public const double Gravity = 12.2;

        private const double CrouchDrop = 0.58;
        private const double ProneDrop = 1.18;
        private const double ProneHeight = 0.62;

        private bool waitForJumpRelease;
        private double bob;
        private double steps;

        public double Crouch { get; private set; }
        public double Prone { get; private set; }
        public bool ProneWanted { get; set; }
        public Vector3 Velocity { get; private set; }

        public PlayerCapsule Capsule => new PlayerCapsule(
            (float)Lerp(StandingHeight - CrouchDrop * Crouch, ProneHeight, Prone));

        /// <summary>Вызывается при возврате управления с текущим состоянием кнопки прыжка.</summary>
        public void BlockHeldJump(bool jumpHeld) => waitForJumpRelease = jumpHeld;

        /// <summary>Реальный шаг используется для стоек, игровой шаг — для скорости и покачивания.</summary>
        public void Tick(PlayerInput input, double gameDelta, double realDelta, IPlayerEnvironment environment)
        {
            bool grounded = environment.IsGrounded;
            if (!input.JumpHeld)
                waitForJumpRelease = false;
            if (input.ToggleProne && input.ControlsEnabled && (grounded || ProneWanted))
                ProneWanted = !ProneWanted;

            UpdateCrouch(input.ControlsEnabled && grounded && input.Crouch && !ProneWanted, realDelta, environment);
            UpdateProne(realDelta, environment);

            bool run = input.Run && Prone < 0.2;
            double speed = input.Aim ? AimSpeed : (run ? Lerp(WalkSpeed, RunSpeed, input.RunCap) : WalkSpeed);
            speed *= Lerp(1.0, 0.55, Crouch);
            speed *= Lerp(1.0, 0.3, Prone);
            Vector2 move = input.ControlsEnabled ? input.Move : Vector2.Zero;
            if (move != Vector2.Zero)
                move = Vector2.Normalize(move);
            double cos = Math.Cos(input.Yaw);
            double sin = Math.Sin(input.Yaw);
            var wish = new Vector3((float)((move.X * cos + move.Y * sin) * speed), 0,
                (float)((move.Y * cos - move.X * sin) * speed));

            double weight = 1.0 - Math.Pow(0.85, gameDelta * 60.0);
            float vertical = Velocity.Y;
            if (!grounded)
                vertical = (float)(vertical - Gravity * gameDelta);
            else if (input.ControlsEnabled && input.JumpHeld && !waitForJumpRelease && Crouch < 0.5 && Prone < 0.3)
                vertical = (float)JumpSpeed;
            var velocity = new Vector3((float)Lerp(Velocity.X, wish.X, weight), vertical,
                (float)Lerp(Velocity.Z, wish.Z, weight));

            PlayerMotion motion = environment.Move(velocity, Capsule, gameDelta);
            Velocity = motion.Velocity;
            float horizontalSpeed = new Vector2(Velocity.X, Velocity.Z).Length();
            bob = Lerp(bob, motion.IsGrounded ? horizontalSpeed / 4.0 : 0.0, 1.0 - Math.Pow(0.91, gameDelta * 60.0));
            steps += (gameDelta * horizontalSpeed) * 2.48;
        }

        public double EyeHeight(bool bobEnabled)
        {
            double offset = bobEnabled ? Math.Sin(steps * 2.0) * bob * 0.026 : 0.0;
            return StandingEyeHeight - CrouchDrop * Crouch - ProneDrop * Prone + offset;
        }

        private void UpdateCrouch(bool wanted, double realDelta, IPlayerEnvironment environment)
        {
            double goal = wanted ? 1.0 : 0.0;
            if (Crouch == goal)
                return;

            double next = SmoothStance(Crouch, goal, realDelta, 12.0, 0.001);
            // Godot проверяет весь оставшийся подъём из приседа.
            if (next < Crouch && environment.IsHeadBlocked(Capsule, (float)(CrouchDrop * Crouch)))
                return;
            Crouch = next;
        }

        private void UpdateProne(double realDelta, IPlayerEnvironment environment)
        {
            double goal = ProneWanted ? 1.0 : 0.0;
            if (Prone == goal)
                return;

            double next = SmoothStance(Prone, goal, realDelta, 6.0, 0.002);
            // Из положения лёжа Godot проверяет подъём этого такта с запасом 5 см.
            if (next < Prone && environment.IsHeadBlocked(Capsule, (float)((StandingHeight - ProneHeight) * (Prone - next) + 0.05)))
                return;
            Prone = next;
        }

        private static double SmoothStance(double value, double goal, double dt, double rate, double snap)
        {
            double next = Lerp(value, goal, 1.0 - Math.Exp(-dt * rate));
            return Math.Abs(next - goal) < snap ? goal : next;
        }

        private static double Lerp(double from, double to, double weight) => from + (to - from) * weight;
    }
}
