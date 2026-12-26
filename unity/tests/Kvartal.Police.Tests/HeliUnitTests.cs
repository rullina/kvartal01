using System;
using System.Linq;
using Kvartal.Contracts;
using Xunit;

namespace Kvartal.Vehicles.Police.Tests
{
    /// <summary>Test random elements in the Godot vectors, including burst spread, pause and rotor wash.</summary>
    public class HeliUnitTests
    {
        static PoliceHeli Make(string kind, IRandom rnd, FakeHeliEnv env, Vec3 at)
        {
            return new PoliceHeli(kind, rnd, env) { Phase = 0.0, Position = at };
        }

        [Fact]
        public void BurstRoundsAimAtFeetWithMiddleRandom()
        {
            // randf() always returns 0.5, giving zero X and Z spread, aim height = eyes − 1.45 + 0.1 and no aimed rounds
            var env = new FakeHeliEnv();
            var h = Make("police", new Seq(0.5), env, new Vec3(0f, 25f, -30f));
            h.Burst = new HeliBurst { Left = 4, Total = 4, Start = new Vec3(5f, 0f, -55f), End = new Vec3(-3f, 0f, -62f) };
            for (int i = 0; i < 60; i++) h.Step(1.0 / 60.0);
            Assert.Equal(4, env.Rounds.Count);
            Assert.All(env.Rounds, r =>
            {
                Assert.Equal("heli", r.Source);
                Assert.Equal(210.0, r.Velocity.Length, 2);
                Assert.Equal(1.0, r.Damage);
                Assert.Equal(2.5, r.Gravity);
            });
            // last bullet goes to the burst endpoint at u = 1 − 0/4
            Vec3 aim = env.Rounds.Last().Aim;
            Assert.Equal(-3.0, aim.X, 3);
            Assert.Equal(-62.0, aim.Z, 3);
            Assert.Equal(0.1, aim.Y, 3);
            Assert.Null(h.Burst);
            // post-burst pause starts at 0.9 + 0.9 × 0.5 = 1.35 s and decreases each tick
            Assert.InRange(h.GunCool, 0.5, 1.35);
        }

        [Fact]
        public void WeaponsFreeHoverStartsBurstInRange()
        {
            var env = new FakeHeliEnv();
            var h = Make("police", new Seq(0.0), env, new Vec3(10f, 18f, -30f));
            h.HoverAt(new Vec3(10f, 18f, -30f));
            h.OnStation = true;
            h.GunCool = 0.0;
            h.Step(1.0 / 60.0);
            Assert.NotNull(h.Burst);
            Assert.Equal(10, h.Burst.Total);   // randf = 0 selects the lower bound of the police burst range [10, 18]
            var g = Make("gunship", new Seq(1.0), env, new Vec3(0f, 20f, 0f));
            g.HoverAt(new Vec3(0f, 20f, 0f));
            g.GunCool = 0.0;
            g.Step(1.0 / 60.0);
            Assert.NotNull(g.Burst);
            Assert.Equal(70, g.Burst.Total);   // randf = 1 selects the upper bound of the gunship burst range [40, 70]
        }

        [Fact]
        public void NoFireWithoutTargetOrPermission()
        {
            var env = new FakeHeliEnv();
            var h = Make("police", new Seq(0.5), env, new Vec3(0f, 20f, 0f));
            h.HoverAt(new Vec3(0f, 20f, 0f)); h.OnStation = true; h.GunCool = 0.0;
            h.WeaponsFree = false;
            h.Step(1.0 / 60.0);
            Assert.Null(h.Burst);
            h.WeaponsFree = true; env.HasTarget = false;
            h.Step(1.0 / 60.0);
            Assert.Null(h.Burst);
        }

        [Fact]
        public void DownwashShakeFollowsFormula()
        {
            var env = new FakeHeliEnv();
            // directly above the target at height 10, k = (1 − 0) × (1 − (10 − 4)/26)
            var h = Make("police", new Seq(0.5), env, new Vec3(0f, 10f, -60f));
            double shake = 0;
            h.Shake += s => shake += s;
            h.Step(1.0 / 60.0);
            double k = 1.0 - (10.0 - 4.0) / 26.0;
            Assert.Equal(k * (1.0 / 60.0) * 0.8 * 1.2, shake, 6);
            // no rotor wash at a distance
            shake = 0;
            h.Position = new Vec3(500f, 10f, -60f);
            h.Step(1.0 / 60.0);
            Assert.Equal(0.0, shake);
        }

        [Fact]
        public void ArmorMessageIsThrottledAndWeightsAreApplied()
        {
            var env = new FakeHeliEnv();
            var h = Make("gunship", new Seq(0.5), env, new Vec3(0f, 20f, 0f));
            int msgs = 0;
            h.Message += (_, __) => msgs++;
            for (int i = 0; i < 5; i++) h.OnBullet(new BulletHitInfo { Source = "rifle", Zone = "body", Position = Vec3.Zero });
            Assert.Equal(1, msgs);
            Assert.True(double.IsInfinity(h.Health));
            // a source with no weight produces sparks but no message or damage
            Assert.False(h.OnBullet(new BulletHitInfo { Source = "heli", Zone = "body" }));
            Assert.Equal(1, msgs);
        }

        [Fact]
        public void ZoneAndSourceWeights()
        {
            Assert.Equal(2.0, PoliceHeli.ZoneWeight("tail"));
            Assert.Equal(1.5, PoliceHeli.ZoneWeight("engine"));
            Assert.Equal(1.0, PoliceHeli.ZoneWeight("wing"));
            Assert.Equal(1.0, PoliceHeli.ZoneWeight("something new"));
            Assert.Equal(0.2, PoliceHeli.HitWeight("mg"));
            Assert.Equal(0.0, PoliceHeli.HitWeight("police"));
        }

        [Fact]
        public void ApproachBuildsRouteOverRoofAndEngages()
        {
            var env = new FakeHeliEnv();
            var h = Make("gunship", new Seq(0.5), env, new Vec3(0f, 0f, 0f));
            h.Approach();
            Assert.Equal(5, h.Route.Count);
            Assert.Equal(HeliMode.Route, h.Mode);
            Assert.True(h.EngageAfterRoute);
            // entry point 260 m from the player's roof and 26 m higher
            Vec3 roof = env.TargetEye - new Vec3(0f, 1.45f, 0f);
            Assert.Equal(260.0, new Vec3(h.Position.X - roof.X, 0f, h.Position.Z - roof.Z).Length, 2);
            Assert.Equal(26.0, h.Position.Y - roof.Y, 3);
        }

        [Fact]
        public void CrashSettlesOnGroundAndSeparatesEvents()
        {
            var env = new FakeHeliEnv();
            var h = Make("police", new Seq(0.0), env, new Vec3(0f, 30f, -20f));
            int destroyed = 0, crashed = 0;
            h.Destroyed += _ => destroyed++;
            h.Crashed += _ => crashed++;
            for (int i = 0; i < 12; i++) h.OnBullet(new BulletHitInfo { Source = "rifle", Zone = "tail" });
            Assert.False(h.Alive);
            Assert.Equal(1, destroyed);
            for (int i = 0; i < 1200 && h.Mode != HeliMode.Wreck; i++) h.Step(1.0 / 60.0);
            Assert.Equal(HeliMode.Wreck, h.Mode);
            Assert.Equal(1, crashed);
            Assert.Equal(0.55, h.Position.Y, 5);
            Assert.Equal(-1.05, h.Bank, 6);   // randf = 0.0 < 0.5 gives negative roll
        }
    }
}
