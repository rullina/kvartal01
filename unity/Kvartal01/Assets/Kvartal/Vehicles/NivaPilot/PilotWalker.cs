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

        public PilotWalker(CharacterController body, PhysicsScene physics)
        {
            this.body = body;
            world = new UnityPlayerWorld(body, BlockingMask(body.gameObject.layer), physics);
            Stand(false);
        }

        /// <summary>Camera height above the feet, including stance, step easing and head bob.</summary>
        public float EyeHeight => (float)locomotion.EyeHeight(true);
        public bool OnGround => world.IsGrounded;
        public (double Crouch, double Prone) Stance => (locomotion.Crouch, locomotion.Prone);

        public void BlockHeldJump(bool held) => locomotion.BlockHeldJump(held);

        /// <summary>Standing capsule with no momentum. A held jump key must be released before it jumps.</summary>
        public void Stand(bool jumpHeld)
        {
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
            if (deltaSeconds <= 0f) return Vector3.zero;
            // Neutral movement still simulates gravity. Missing controls are not a crouch release.
            if (controlsAccepted) crouchHeld = input.Crouch;
            world.FollowWalkableSlopes = followWalkableSlopes;
            locomotion.Process(deltaSeconds);
            // Core uses Godot axes: forward is -Z and yaw turns the other way.
            var move = new CoreVector2(input.Move.x, -input.Move.y);
            var command = new PlayerInput(move, -yawDegrees * Mathf.Deg2Rad, crouch: crouchHeld, run: input.Run,
                jumpHeld: input.Jump, toggleProne: input.Prone);
            Vector3 from = body.transform.position;
            locomotion.Tick(command, deltaSeconds, deltaSeconds, world);
            return world.IsGrounded ? Vector3.ProjectOnPlane(body.transform.position - from, Vector3.up) : Vector3.zero;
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
