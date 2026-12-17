using System.Numerics;
using Xunit;

namespace Kvartal.Core.Player.Tests
{
    /// <summary>Подключение автоподъёма, лестницы и звуковых событий к PlayerLocomotion без Godot.</summary>
    public sealed class IntegrationTests
    {
        private sealed class Env : IPlayerEnvironment, IStepProbe, ILadderEnvironment
        {
            public bool IsGrounded { get; set; } = true;
            public bool MoveGrounded { get; set; } = true;
            public Vector3 Position { get; set; }
            public LadderZone? Zone { get; set; }
            public float RaisedBy;
            public StepHit Ahead = StepHit.None;
            public int Probes;

            public bool IsHeadBlocked(PlayerCapsule capsule, float upwardDistance) => false;
            public PlayerMotion Move(Vector3 velocity, PlayerCapsule capsule, double gameDelta) => new PlayerMotion(velocity, MoveGrounded);
            public LadderZone? OverlappingLadder() => Zone;
            public void Raise(float meters) { RaisedBy += meters; Position += new Vector3(0, meters, 0); }

            public StepHit TestMove(Vector3 offset, Vector3 motion, int maxCollisions)
            {
                Probes++;
                if (offset == Vector3.Zero && motion.Y == 0)
                    return Ahead;                       // вперёд — упор
                if (offset == Vector3.Zero)
                    return StepHit.None;                // вверх свободно
                if (motion.Y == 0)
                    return StepHit.None;                // над уступом свободно
                return new StepHit(true, Vector3.UnitY, 0.12f); // сверху пол, до него 0,12 м
            }
        }

        [Fact]
        public void AutoStepRaisesPlayerAndEasesCamera()
        {
            var env = new Env { Ahead = new StepHit(true, new Vector3(0, 0, 1), 0.01f) };
            var loco = new PlayerLocomotion { StepProbe = env };
            double eyeBefore = loco.EyeHeight(false);
            for (int i = 0; i < 5; i++)
                loco.Tick(new PlayerInput(new Vector2(0, -1)), 1 / 60.0, 1 / 60.0, env);
            Assert.True(env.RaisedBy > 0.18f);                        // 0,3 − 0,12 + 0,004 за такт, пока разгон не мешает
            Assert.True(loco.StepEase < -0.15);
            Assert.Equal(eyeBefore + loco.StepEase, loco.EyeHeight(false), 6);
            for (int i = 0; i < 120; i++)
                loco.Process(1 / 60.0);
            Assert.Equal(0.0, loco.StepEase);
        }

        [Fact]
        public void NoAutoStepWithoutProbeOrWhileProne()
        {
            var env = new Env { Ahead = new StepHit(true, new Vector3(0, 0, 1), 0.01f) };
            var plain = new PlayerLocomotion();
            plain.Tick(new PlayerInput(new Vector2(0, -1)), 1 / 60.0, 1 / 60.0, env);
            Assert.Equal(0, env.Probes);

            var prone = new PlayerLocomotion { StepProbe = env, ProneWanted = true };
            for (int i = 0; i < 90; i++)
                prone.Tick(new PlayerInput(new Vector2(0, -1)), 1 / 60.0, 1 / 60.0, env);
            Assert.True(prone.Prone > 0.2);
            env.Probes = 0;
            for (int i = 0; i < 30; i++)
                prone.Tick(new PlayerInput(new Vector2(0, -1)), 1 / 60.0, 1 / 60.0, env);
            Assert.Equal(0, env.Probes);
        }

        [Fact]
        public void LadderTakesOverAndStopsNormalMovement()
        {
            var zone = new LadderZone(new Vector3(0, 0, -0.5f), new Vector3(0, 5, -0.5f), new Vector3(0, 5.2f, -2.5f));
            var env = new Env { Zone = zone, Position = new Vector3(0, 0.02f, 0) };
            var loco = new PlayerLocomotion { Ladders = env };
            for (int i = 0; i < 30; i++)
                loco.Tick(new PlayerInput(new Vector2(0, -1)), 1 / 60.0, 1 / 60.0, env);
            Assert.True(loco.Climbing);
            Assert.True(env.Position.Y > 1.0f);
            Assert.Equal(Vector3.Zero, loco.Velocity);
            bool rung = false;
            for (int i = 0; i < 40 && !rung; i++)
            {
                loco.Tick(new PlayerInput(new Vector2(0, -1)), 1 / 60.0, 1 / 60.0, env);
                rung = loco.RungDue;
            }
            Assert.True(rung);
            // нельзя лечь на лестнице
            loco.Tick(new PlayerInput(Vector2.Zero, toggleProne: true), 1 / 60.0, 1 / 60.0, env);
            Assert.False(loco.ProneWanted);
        }

        [Fact]
        public void HatchFreezesEverything()
        {
            var env = new Env();
            var loco = new PlayerLocomotion { InHatch = true };
            loco.Tick(new PlayerInput(new Vector2(0, -1), toggleProne: true), 1 / 60.0, 1 / 60.0, env);
            Assert.Equal(Vector3.Zero, loco.Velocity);
            Assert.False(loco.ProneWanted);
        }

        [Fact]
        public void FootstepAndLandingEvents()
        {
            var env = new Env();
            var loco = new PlayerLocomotion();
            int steps = 0;
            for (int i = 0; i < 180; i++)
            {
                loco.Tick(new PlayerInput(new Vector2(0, -1), run: true), 1 / 60.0, 1 / 60.0, env);
                if (loco.FootstepDue)
                {
                    steps++;
                    Assert.True(loco.FootstepRunning);
                }
            }
            Assert.InRange(steps, 6, 10);   // 3 с бега ≈ 17 м, шаг бега 1,8 м

            // падение: был в воздухе и скорость вниз больше 3 м/с → громкая посадка
            var air = new Env { IsGrounded = false, MoveGrounded = false };
            var l2 = new PlayerLocomotion();
            for (int i = 0; i < 30; i++)
                l2.Tick(new PlayerInput(Vector2.Zero), 1 / 60.0, 1 / 60.0, air);
            air.MoveGrounded = true;
            l2.Tick(new PlayerInput(Vector2.Zero), 1 / 60.0, 1 / 60.0, air);
            Assert.True(l2.LandedHard);
        }

        [Fact]
        public void HealthRulesMatchPlayerGd()
        {
            var view = new PlayerView();
            var hp = new PlayerHealth();
            Assert.Equal(0, hp.Damage(0, null, Vector3.Zero, view, true, out _));
            Assert.Equal(30, hp.Damage(30, new Vector3(1, 0, 0), Vector3.Zero, view, true, out bool down));
            Assert.False(down);
            Assert.Equal(new Vector3(1, 0, 0), hp.HitDirection);
            Assert.Equal(70, hp.Hp);
            Assert.Equal(0.009 + 30 * 0.0009, view.HurtKick, 9);
            Assert.Equal(70, hp.Damage(500, null, Vector3.Zero, view, false, out down));
            Assert.True(down);
            Assert.True(hp.IsDowned);
            Assert.Equal(0, hp.Damage(5, null, Vector3.Zero, view, true, out _));
            Assert.Equal(BulletOutcome.Ignored, PlayerHealth.ClassifyBullet("rifle", 0, 0, 0, 0));
            Assert.Equal(BulletOutcome.Missed, PlayerHealth.ClassifyBullet("police", 1.7, 0, 0.5, 0));
            Assert.Equal(BulletOutcome.Hit, PlayerHealth.ClassifyBullet("police", 1.0, 0, 0.5, 0));
        }

        [Fact]
        public void VerticalFovAtSixteenByNineIsSixtyTwo()
        {
            Assert.InRange(PlayerView.VerticalFov(94, 16.0 / 9.0, 62.0), 62.0, 62.3);
        }
    }
}
