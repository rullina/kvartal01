using Kvartal.Core.Player;
using Kvartal.Core.Player.Adapter;
using UnityEngine;
using CoreVector2 = System.Numerics.Vector2;

namespace Kvartal.Vehicles.Pilot
{
    /// <summary>On foot: Kvartal.Core.Player drives the CharacterController (walk, run, crouch, prone, jump, steps).</summary>
    sealed class PilotWalker
    {
        const float Radius = UnityPlayerWorld.Radius;
        static readonly float Height = (float)PlayerLocomotion.StandingHeight;

        readonly CharacterController body;
        readonly UnityPlayerWorld world;
        PlayerLocomotion locomotion;
        bool crouchHeld;
#if KVARTAL_ONE_MAP
        internal NivaPilot.FootingSample Footing;
        internal float Sink;
#else
        const float Sink = 0f;
#endif

        // The school steps need a consistent physics interval. A sub-millisecond
        // contact correction fed back as speed can otherwise push the walker away.
        const double WalkStep = 1.0 / 60.0;
        double walkTime;
        bool jumpPending, pronePending, runPending;
        Vector2 movePending;

        public PilotWalker(CharacterController body, PhysicsScene physics)
        {
            this.body = body;
            world = new UnityPlayerWorld(body, BlockingMask(body.gameObject.layer), physics);
            Stand(false);
        }

        // The presented sole can settle into soft soil. Keep the capsule bottom
        // on its surveyed collision plane for step probes and door reach.
        public Vector3 SolePosition => body.transform.position - Vector3.up * Sink;

        /// <summary>Camera height above the feet, including stance, step easing and head bob.</summary>
        public float EyeHeight => (float)locomotion.EyeHeight(true);
        public bool OnGround => world.IsGrounded;
        public (double Crouch, double Prone) Stance => (locomotion.Crouch, locomotion.Prone);

        public void BlockHeldJump(bool held)
        {
            ClearPending();
            locomotion.BlockHeldJump(held);
        }

        void ClearPending()
        {
            jumpPending = pronePending = runPending = false;
            movePending = Vector2.zero;
        }

        /// <summary>Standing capsule with no momentum. A held jump key must be released before it jumps.</summary>
        public void Stand(bool jumpHeld)
        {
#if KVARTAL_ONE_MAP
            Sink = 0;
#endif
            walkTime = 0;
            ClearPending();
            crouchHeld = false;
            locomotion = new PlayerLocomotion { StepProbe = world, Ladders = world };
            locomotion.BlockHeldJump(jumpHeld);
            world.SetGrounded(false);
            body.height = Height;
            body.radius = Radius;
            body.center = new Vector3(0f, Height * .5f, 0f);
        }

        /// <summary>Returns the horizontal displacement on the ground, in meters.</summary>
        public Vector3 Step(in NivaPilot.PilotInput input, float yawDegrees, float deltaSeconds,
            bool controlsAccepted = true, bool followWalkableSlopes = false)
        {
            if (!controlsAccepted || deltaSeconds <= 0f) ClearPending();
            if (deltaSeconds <= 0f) return Vector3.zero;
            // Neutral movement still simulates gravity. Missing controls are not a crouch release.
            if (controlsAccepted) crouchHeld = input.Crouch;
            world.FollowWalkableSlopes = followWalkableSlopes;
            Vector3 from = body.transform.position;
            if (!followWalkableSlopes)
            {
                Tick(input.Move, yawDegrees, input.Run, input.Jump, input.Prone, deltaSeconds);
            }
            else
            {
                // Only the Tavda walker uses fixed ticks. The camera, vehicle, input
                // sampling and frame clock stay live. Retain taps until one tick runs.
                if (controlsAccepted)
                {
                    if (input.Move != Vector2.zero) movePending = input.Move;
                    runPending |= input.Run;
                    jumpPending |= input.Jump;
                    pronePending ^= input.Prone;
                }
                walkTime += deltaSeconds;
                while (walkTime >= WalkStep)
                {
                    walkTime -= WalkStep;
                    Tick(movePending, yawDegrees, runPending, jumpPending, pronePending, WalkStep);
                    ClearPending();
                    if (walkTime >= WalkStep && controlsAccepted)
                    {
                        movePending = input.Move;
                        runPending = input.Run;
                        jumpPending = input.Jump;
                    }
                }
            }
            return world.IsGrounded ? Vector3.ProjectOnPlane(body.transform.position - from, Vector3.up) : Vector3.zero;
        }

        void Tick(Vector2 input, float yawDegrees, bool run, bool jump, bool prone, double seconds)
        {
            locomotion.Process(seconds);
            // Core uses Godot axes. Forward is -Z and yaw turns the other way.
            var move = new CoreVector2(input.x, -input.y);
            var command = new PlayerInput(move, -yawDegrees * Mathf.Deg2Rad, crouch: crouchHeld, run: run,
                jumpHeld: jump, toggleProne: prone);
#if KVARTAL_ONE_MAP
            var start = Footing == null ? default : body.transform.position;
            bool supported = world.IsGrounded;
#endif
            locomotion.Tick(command, seconds, seconds, world);
#if KVARTAL_ONE_MAP
            Footing?.Invoke(start, body.transform.position, yawDegrees, (float)seconds,
                supported && world.IsGrounded && !locomotion.Climbing && locomotion.Prone < .2,
                input.sqrMagnitude > .0001f);
#endif
        }

        // The step probes must see what the capsule collides with.
        static int BlockingMask(int layer)
        {
            int mask = 0;
            for (int other = 0; other < 32; ++other)
                if (!Physics.GetIgnoreLayerCollision(layer, other)) mask |= 1 << other;
            return mask;
        }
    }
}
