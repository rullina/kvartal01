using System;
using System.Numerics;
using Kvartal.Contracts;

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

        /// <summary>Player layer and movement masks from Kvartal.Contracts.Layers.</summary>
        public const int CollisionLayer = CollisionLayers.Player;
        public static readonly int MoveMask = LayerMasks.PlayerMove;
        public static readonly int MoveWithCrowdMask = LayerMasks.PlayerMoveWithCrowd;

        public static Vec3 ToContract(Vector3 v) => new Vec3(v.X, v.Y, v.Z);
        public static Vector3 FromContract(Vec3 v) => new Vector3(v.X, v.Y, v.Z);

        private const double CrouchDrop = 0.58;
        private const double ProneDrop = 1.18;
        private const double ProneHeight = 0.62;

        private bool waitForJumpRelease;
        private double bob;
        private double steps;
        private double walkAcc;
        private readonly LadderClimb ladderClimb = new LadderClimb();

        public double Crouch { get; private set; }
        public double Prone { get; private set; }
        public bool ProneWanted { get; set; }
        public Vector3 Velocity { get; private set; }
        public Vec3 VelocityContract => ToContract(Velocity);

        /// <summary>Step-up probes. Null disables automatic stepping for tests without geometry.</summary>
        public IStepProbe StepProbe { get; set; }
        /// <summary>Player position and ladder zones. Null means no ladders.</summary>
        public ILadderEnvironment Ladders { get; set; }
        /// <summary>The hatch script has full control of movement inside the hatch.</summary>
        public bool InHatch { get; set; }
        public bool Climbing => ladderClimb.Climbing;
        /// <summary>Camera offset after stepping up (meters, ≤ 0). The camera catches up at 2.6 m/s.</summary>
        public double StepEase { get; private set; }

        /// <summary>Sound events from the latest tick. The adapter chooses clips.</summary>
        public bool FootstepDue { get; private set; }
        public bool FootstepRunning { get; private set; }
        public bool LandedHard { get; private set; }
        public bool RungDue { get; private set; }
        public double LastStepRise { get; private set; }

        public PlayerCapsule Capsule => new PlayerCapsule(
            (float)Lerp(StandingHeight - CrouchDrop * Crouch, ProneHeight, Prone));

        /// <summary>Call when control returns with the current jump button state.</summary>
        public void BlockHeldJump(bool jumpHeld) => waitForJumpRelease = jumpHeld;

        /// <summary>reset_to clears velocity, ladder state and camera offset. PlayerView owns yaw and pitch.</summary>
        public void ResetMotion()
        {
            Velocity = Vector3.Zero;
            ladderClimb.Reset();
        }

        /// <summary>Render frame (_process). Ease out the step-up camera offset using processDelta scaled by time_scale.</summary>
        public void Process(double processDelta)
        {
            double step = StepUp.EaseSpeed * processDelta;
            StepEase = Math.Abs(StepEase) <= step ? 0.0 : StepEase - Math.Sign(StepEase) * step;
        }

        /// <summary>Use real time for stances and game time for velocity and bob.</summary>
        public void Tick(PlayerInput input, double gameDelta, double realDelta, IPlayerEnvironment environment)
        {
            FootstepDue = false;
            FootstepRunning = false;
            LandedHard = false;
            RungDue = false;
            LastStepRise = 0;
            if (InHatch)
                return;

            bool grounded = environment.IsGrounded;
            if (!input.JumpHeld)
                waitForJumpRelease = false;
            if (input.ToggleProne && input.ControlsEnabled && !Climbing && (grounded || ProneWanted))
                ProneWanted = !ProneWanted;

            UpdateCrouch(input.ControlsEnabled && grounded && input.Crouch && !ProneWanted, realDelta, environment);
            UpdateProne(realDelta, environment);

            if (Ladders != null)
            {
                ladderClimb.Steps = steps;
                ladderClimb.WalkAcc = walkAcc;
                LadderStepResult ladder = ladderClimb.Tick(gameDelta, Ladders.Position, input.Yaw, input.ControlsEnabled,
                    input.ForwardHeld, input.BackHeld, Ladders.OverlappingLadder());
                steps = ladderClimb.Steps;
                walkAcc = ladderClimb.WalkAcc;
                if (ladder.Handled)
                {
                    Ladders.Position = ladder.Position;
                    RungDue = ladder.RungSound;
                    if (ladderClimb.ZeroVelocity)
                        Velocity = Vector3.Zero;
                    return;
                }
            }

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

            if (StepProbe != null)
            {
                float rise = StepUp.TryStep(grounded, velocity.Y, Prone, wish, StepProbe);
                if (rise > 0)
                {
                    LastStepRise = rise;
                    StepEase -= rise;
                }
            }

            float fallSpeed = velocity.Y;
            PlayerMotion motion = environment.Move(velocity, Capsule, gameDelta);
            Velocity = motion.Velocity;
            LandedHard = !grounded && motion.IsGrounded && fallSpeed < -3.0f;
            float horizontalSpeed = new Vector2(Velocity.X, Velocity.Z).Length();
            bob = Lerp(bob, motion.IsGrounded ? horizontalSpeed / 4.0 : 0.0, 1.0 - Math.Pow(0.91, gameDelta * 60.0));
            double stride = gameDelta * horizontalSpeed;
            steps += stride * 2.48;
            if (motion.IsGrounded)
            {
                walkAcc += stride;
                bool running = run && !input.Aim;
                if (walkAcc >= (running ? 1.8 : 1.42) * (1.0 + Prone * 1.2))
                {
                    walkAcc = 0.0;
                    FootstepDue = true;
                    FootstepRunning = running;
                }
            }
        }

        /// <summary>Eye height uses the bob setting from ISettingsService (default Services.Settings).</summary>
        public double EyeHeight(ISettingsService settings) => EyeHeight((settings ?? Services.Settings).Bob);

        public double EyeHeight(bool bobEnabled)
        {
            double offset = bobEnabled ? Math.Sin(steps * 2.0) * bob * 0.026 : 0.0;
            // A low ceiling can keep prone active while crouch increases.
            double drop = Math.Min(ProneDrop, CrouchDrop * Crouch + ProneDrop * Prone);
            return StandingEyeHeight - drop + offset + StepEase;
        }

        private void UpdateCrouch(bool wanted, double realDelta, IPlayerEnvironment environment)
        {
            double goal = wanted ? 1.0 : 0.0;
            if (Crouch == goal)
                return;

            double next = SmoothStance(Crouch, goal, realDelta, 12.0, 0.001);
            // Godot tests the entire remaining rise from crouch.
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
            // From prone, Godot tests this tick's rise plus 5 cm clearance.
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
