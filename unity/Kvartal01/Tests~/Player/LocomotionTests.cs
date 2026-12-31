using System.Collections.Generic;
using System.Numerics;
using Xunit;

namespace Kvartal.Core.Player.Tests
{
    public sealed class LocomotionTests
    {
        private const double Dt = 1.0 / 60.0;

        [Theory]
        [InlineData(true, 3, 4.65)]
        [InlineData(true, 4, 0.0)]
        [InlineData(false, 3, 4.65)]
        [InlineData(false, 4, 0.0)]
        public void JumpUsesTheUpdatedStance(bool crouch, int tick, double expectedSpeed)
        {
            var player = new PlayerLocomotion { ProneWanted = !crouch };
            var environment = new Environment();
            for (int i = 1; i <= tick; i++)
                player.Tick(new PlayerInput(Vector2.Zero, crouch: crouch, jumpHeld: i == tick), Dt, Dt, environment);

            Assert.Equal(expectedSpeed, environment.Command.Y, 5);
        }

        [Fact]
        public void ProneClearanceUsesCapsuleAfterCrouchClearance()
        {
            var player = new PlayerLocomotion();
            var environment = new Environment();
            player.Tick(new PlayerInput(Vector2.Zero, crouch: true), Dt, Dt, environment);
            player.ProneWanted = true;
            player.Tick(new PlayerInput(Vector2.Zero), Dt, Dt, environment);
            float oldHeight = player.Capsule.Height;
            double oldCrouch = player.Crouch;
            double oldProne = player.Prone;
            environment.Probes.Clear();

            player.ProneWanted = false;
            player.Tick(new PlayerInput(Vector2.Zero), Dt, Dt, environment);

            Assert.Equal(2, environment.Probes.Count);
            Assert.Equal(oldHeight, environment.Probes[0].Capsule.Height);
            Assert.Equal(0.58 * oldCrouch, environment.Probes[0].Distance, 6);
            Assert.True(environment.Probes[1].Capsule.Height > oldHeight);
            Assert.Equal(1.12 * (oldProne - player.Prone) + 0.05, environment.Probes[1].Distance, 6);
            Assert.True(player.Capsule.Height > environment.Probes[1].Capsule.Height);
        }

        [Fact]
        public void BlockedRiseIntoCrouchKeepsEyesAtProneHeight()
        {
            var player = new PlayerLocomotion { ProneWanted = true };
            var environment = new Environment();
            for (int i = 0; i < 80; ++i)
                player.Tick(new PlayerInput(Vector2.Zero), Dt, Dt, environment);

            environment.Ceiling = 0.70f;
            for (int i = 0; i < 40; ++i)
                player.Tick(new PlayerInput(Vector2.Zero, crouch: true, toggleProne: i == 0), Dt, Dt, environment);
            Assert.False(player.ProneWanted);
            Assert.Equal(0.62f, player.Capsule.Height, 5);
            Assert.Equal(0.41, player.EyeHeight(false), 5);

            environment.Ceiling = float.PositiveInfinity;
            for (int i = 0; i < 80; ++i)
                player.Tick(new PlayerInput(Vector2.Zero, crouch: true), Dt, Dt, environment);
            Assert.Equal(1.01, player.EyeHeight(false), 5);
        }

        private sealed class Environment : IPlayerEnvironment
        {
            public readonly List<(PlayerCapsule Capsule, float Distance)> Probes = new();
            public Vector3 Command { get; private set; }
            public float Ceiling = float.PositiveInfinity;
            public bool IsGrounded => true;

            public bool IsHeadBlocked(PlayerCapsule capsule, float upwardDistance)
            {
                Probes.Add((capsule, upwardDistance));
                return capsule.Height + upwardDistance > Ceiling;
            }

            public PlayerMotion Move(Vector3 velocity, PlayerCapsule capsule, double gameDelta)
            {
                Command = velocity;
                return new PlayerMotion(velocity, true);
            }
        }
    }
}
