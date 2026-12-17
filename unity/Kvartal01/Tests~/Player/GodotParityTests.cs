using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using Xunit;
using Xunit.Abstractions;

namespace Kvartal.Core.Player.Tests
{
    public sealed class GodotParityTests
    {
        private const double RealDelta = 1.0 / 60.0;
        private const double Tolerance = 2e-5;
        private readonly ITestOutputHelper output;

        public GodotParityTests(ITestOutputHelper output) => this.output = output;

        [Theory]
        [InlineData("ground")]
        [InlineData("stances")]
        [InlineData("jump")]
        [InlineData("wall")]
        public void MatchesGodotFrameByFrame(string scenario)
        {
            var trace = ReadTrace();
            Assert.StartsWith("4.6.2-stable", trace.Engine);
            Assert.Equal("9e4f0d8e4662111cbcc2914daa5b120b07ebf1e666be3239a47a67efb5211d97", trace.PlayerSha256);
            var controller = new PlayerLocomotion();
            var environment = new RecordedEnvironment();
            double maxError = 0;
            int frameCount = 0;

            foreach (var phase in trace.Cases[scenario])
            {
                var input = phase.Input;
                Vector2 move = new Vector2(Axis(input.Keys, "D", "A"), Axis(input.Keys, "S", "W"));
                bool jump = input.Keys.Contains("Space");
                if (input.BlockJump)
                    controller.BlockHeldJump(jump);

                for (int i = 0; i < phase.Frames.Length; i++)
                {
                    var frame = phase.Frames[i];
                    environment.Frame = frame;
                    controller.Tick(new PlayerInput(move, input.Yaw, input.ControlsEnabled, input.Keys.Contains("Ctrl"),
                            input.Keys.Contains("Shift"), input.Aim, input.RunCap, jump, i == 0 && input.ToggleProne),
                        input.Scale * RealDelta, RealDelta, environment);

                    Near("velocity.x", frame.BeforeMove[0], environment.RequestedVelocity.X);
                    Near("velocity.y", frame.BeforeMove[1], environment.RequestedVelocity.Y);
                    Near("velocity.z", frame.BeforeMove[2], environment.RequestedVelocity.Z);
                    Assert.Equal(frame.ProneWanted, controller.ProneWanted);
                    Near("crouch", frame.Crouch, controller.Crouch);
                    Near("prone", frame.Prone, controller.Prone);
                    Near("capsule diameter", frame.Diameter, environment.RequestedCapsule.Diameter);
                    Near("capsule height", frame.Height, environment.RequestedCapsule.Height);
                    Near("capsule center", frame.CenterY, environment.RequestedCapsule.CenterY);
                    Near("eye (bob)", frame.EyeWithBob, controller.EyeHeight(true));
                    Near("eye", frame.EyeWithoutBob, controller.EyeHeight(false));
                    frameCount++;

                    void Near(string field, double expected, double actual)
                    {
                        double error = Math.Abs(actual - expected);
                        Assert.True(error <= Tolerance, $"{scenario}/{input.Id} [{i}] {field}: Godot={expected:R}, C#={actual:R}");
                        maxError = Math.Max(maxError, error);
                    }
                }
            }
            Assert.True(frameCount > 0);
            output.WriteLine($"{scenario}: {frameCount} кадров, максимальная абсолютная ошибка {maxError:E3}");
        }

        [Fact]
        public void ReferenceExercisesTheExpectedCases()
        {
            var cases = ReadTrace().Cases;
            Frame[] Phase(string scenario, string phase) => cases[scenario].Single(p => p.Input.Id == phase).Frames;
            static double Speed(Frame frame) => Math.Sqrt(Math.Pow(frame.BeforeMove[0], 2) + Math.Pow(frame.BeforeMove[2], 2));

            var walk = Phase("ground", "walk");
            Assert.InRange(Speed(walk[0]), 0.52, 0.53);
            Assert.InRange(Speed(walk[^1]), 3.47, 3.49);
            Assert.Contains(walk, frame => Math.Abs(frame.EyeWithBob - frame.EyeWithoutBob) > 0.01);
            Assert.InRange(Speed(Phase("ground", "brake")[^1]), 0, 0.025);
            Assert.InRange(Speed(Phase("ground", "diagonal_capped_run")[^1]), 4.48, 4.50);
            Assert.InRange(Speed(Phase("ground", "run")[^1]), 5.99, 6.01);
            Assert.InRange(Speed(Phase("ground", "run_cap_zero")[^1]), 3.47, 3.49);
            Assert.InRange(Speed(Phase("ground", "aim_priority")[^1]), 2.14, 2.16);

            Assert.All(Phase("stances", "crouch_ceiling"), frame =>
            {
                Assert.Equal(1, frame.Crouch);
                Assert.InRange(frame.EyeWithoutBob, 1.00999, 1.01001);
                Assert.InRange(frame.BeforeMove[1], -Tolerance, Tolerance);
            });
            Assert.All(Phase("stances", "prone_ceiling"), frame =>
            {
                Assert.Equal(1, frame.Prone);
                Assert.InRange(frame.EyeWithoutBob, 0.40999, 0.41001);
                Assert.InRange(frame.BeforeMove[1], -Tolerance, Tolerance);
            });
            Assert.InRange(Phase("stances", "prone_clear")[^1].EyeWithoutBob, 1.58999, 1.59001);

            Assert.All(Phase("jump", "held_on_return"), frame => Assert.True(frame.AfterGrounded));
            var jump = Phase("jump", "jump_slow_motion");
            Assert.InRange(jump[0].BeforeMove[1], 4.64999, 4.65001);
            Assert.False(jump[0].AfterGrounded);
            Assert.InRange(jump[0].BeforeMove[1] - jump[1].BeforeMove[1], 12.2 * RealDelta * 0.25 - Tolerance,
                12.2 * RealDelta * 0.25 + Tolerance);
            Assert.All(Phase("jump", "air_prone_denied"), frame =>
            {
                Assert.False(frame.Grounded);
                Assert.False(frame.ProneWanted);
            });
            Assert.True(Phase("jump", "land")[^1].AfterGrounded);

            Assert.Contains(Phase("wall", "run_into_wall"), frame =>
                frame.BeforeMove[2] < -0.8 && Math.Abs(frame.AfterMove[2]) < Tolerance);
        }

        private static Trace ReadTrace()
        {
            string path = Environment.GetEnvironmentVariable("KVARTAL_PLAYER_TRACE") ??
                          Path.Combine(AppContext.BaseDirectory, "player_locomotion.json");
            return JsonSerializer.Deserialize<Trace>(File.ReadAllText(path), new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            });
        }

        private static int Axis(string[] keys, string positive, string negative) =>
            Convert.ToInt32(keys.Contains(positive)) - Convert.ToInt32(keys.Contains(negative));

        private sealed class RecordedEnvironment : IPlayerEnvironment
        {
            public Frame Frame { get; set; }
            public Vector3 RequestedVelocity { get; private set; }
            public PlayerCapsule RequestedCapsule { get; private set; }
            public bool IsGrounded => Frame.Grounded;

            public bool IsHeadBlocked(PlayerCapsule capsule, float upwardDistance) =>
                capsule.Height + upwardDistance >= Frame.Clearance;

            public PlayerMotion Move(Vector3 velocity, PlayerCapsule capsule, double gameDelta)
            {
                RequestedVelocity = velocity;
                RequestedCapsule = capsule;
                return new PlayerMotion(new Vector3(Frame.AfterMove[0], Frame.AfterMove[1], Frame.AfterMove[2]), Frame.AfterGrounded);
            }
        }

        public sealed record Trace(string Engine, string PlayerSha256, Dictionary<string, Phase[]> Cases);
        public sealed record Phase(Input Input, Frame[] Frames);
        public sealed record Input(string Id, string[] Keys, double Yaw = 0.0, double Scale = 1.0,
            float RunCap = 1.0f, bool Aim = false, bool ControlsEnabled = true, bool ToggleProne = false, bool BlockJump = false);
        public sealed record Frame(bool Grounded, bool AfterGrounded, float Clearance, float[] BeforeMove,
            float[] AfterMove, bool ProneWanted, double Crouch, double Prone, double Diameter, double Height,
            double CenterY, double EyeWithBob, double EyeWithoutBob);
    }
}
