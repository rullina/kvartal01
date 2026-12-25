using System;
using Kvartal.Contracts;
using Kvartal.Story.Yarik;
using Xunit;

namespace Kvartal.Story.Tests
{
    public class YarikFollowTests
    {
        const float Dt = 1f / 60f;

        sealed class Rig
        {
            public FakeYarik Y = new FakeYarik();
            public FakePlayer P = new FakePlayer();
            public FakeWorld W = new FakeWorld();
            public YarikFollow Follow;
            public Rig() { Follow = new YarikFollow(Y, P, W); }

            public void Walk(Vec3 to, float speed = 3.5f, Action each = null)
            {
                while ((to - P.Position).Length > 0.01f)
                {
                    Vec3 gap = to - P.Position;
                    P.Position += gap.Normalized() * Math.Min(gap.Length, speed * Dt);
                    Follow.Tick(Dt);
                    each?.Invoke();
                }
            }

            public void Wait(float seconds) { for (float t = 0f; t < seconds; t += Dt) Follow.Tick(Dt); }
        }

        static float Apart(Rig r) => (r.P.Position - r.Y.Position).Length;

        [Fact]
        public void StaysBehindAWalkingPlayerAndStopsShort()
        {
            var r = new Rig();
            r.Walk(new Vec3(10f, 0f, 0f));
            r.Wait(2f);
            Assert.InRange(Apart(r), 1f, YarikFollow.Resume);
            Assert.False(r.Follow.Moving);
            Assert.Equal(0f, r.Y.ExtSpeed);
        }

        [Fact]
        public void WalksRoundACornerOnThePlayersTrail()
        {
            var r = new Rig();
            // A wall along z = -2 for x < 4: nothing straight across it.
            r.W.BlockedFn = (from, dir) => from.X < 4f && ((from.Z > -2f && dir.Z < -0.3f) || (from.Z < -2f && dir.Z > 0.3f));
            float deepest = 0f;
            void Check() { if (r.Y.Position.Z < -2f) deepest = Math.Max(deepest, r.Y.Position.X); }
            r.Walk(new Vec3(6f, 0f, 0f), each: Check);
            r.Walk(new Vec3(6f, 0f, -5f), each: Check);
            r.Walk(new Vec3(0f, 0f, -5f), each: Check);
            r.Wait(3f);
            Assert.True(deepest >= 4f, $"crossed the wall, x={deepest}");
            Assert.InRange(Apart(r), 0.5f, YarikFollow.Resume);
        }

        [Fact]
        public void AppearsAtThePlayerWhenLeftFarBehindAWall()
        {
            var r = new Rig();
            r.Follow.Tick(Dt);
            r.W.BlockedFn = (a, b) => true;
            r.P.Position = new Vec3(30f, 0f, 0f);
            r.Follow.Tick(Dt);
            Assert.True(Apart(r) < 0.1f);
        }
    }
}
