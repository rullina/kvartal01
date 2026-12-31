using Kvartal.Contracts;
using System;
using Kvartal.Core.Ballistics;
using Xunit;

namespace Kvartal.Core.Tests
{
    /// <summary>Expected values calculated by hand from the original formulas. No Godot vectors cover these cases.</summary>
    public class HandTests
    {
        [Fact]
        public void Vec3_basics()
        {
            Assert.Equal(5f, new Vec3(3, 4, 0).Length);
            Assert.Equal(Vec3.Zero, Vec3.Zero.Normalized());
            Vec3 r = new Vec3(0, 0, -1).RotatedAroundY(Math.PI / 2); // in Godot, rotating −Z by +90° about Y points toward −X
            Assert.True(r.DistanceTo(new Vec3(-1, 0, 0)) < 1e-6);
            Assert.False(Vec3.PositiveInfinity.IsFinite);
        }

        [Fact]
        public void Tracer_length_is_clamped_and_centered()
        {
            var t = TracerPlacement.Between(new Vec3(0, 0, 0), new Vec3(0, 0, -1)); // 1·1.4 = 1.4
            Assert.Equal(1.4f, t.Length, 5);
            Assert.True(t.Center.DistanceTo(new Vec3(0, 0, -1 + 0.7f)) < 1e-5);
            Assert.Equal(0.3f, TracerPlacement.Between(new Vec3(0, 0, 0), new Vec3(0, 0, -0.01f)).Length, 5);
            Assert.Equal(6f, TracerPlacement.Between(new Vec3(0, 0, 0), new Vec3(0, 0, -100)).Length, 5);
        }

        [Fact]
        public void Actor_fire_never_goes_below_zero_and_kills()
        {
            var a = new ActorHealth("police");
            Assert.False(a.ApplyFire(40));
            Assert.Equal(60.0, a.Hp);
            Assert.False(a.ApplyFire(-5));
            Assert.True(a.ApplyFire(100));
            Assert.Equal(0.0, a.Hp);
            Assert.False(a.Alive);
            Assert.False(a.ApplyFire(10));
        }

        [Fact]
        public void Swat_plate_and_headshot()
        {
            var swat = new ActorHealth("swat");
            var info = new BulletHitInfo { Damage = 40 };
            swat.ApplyBullet("torso", info);
            Assert.Equal(270.0, swat.Hp); // 40·0.75
            swat.ApplyBullet("head", new BulletHitInfo { Damage = 40 });
            Assert.Equal(110.0, swat.Hp); // 40·4
        }

        [Fact]
        public void Overlay_arrow_forward_points_up_on_screen()
        {
            var imp = new DamageOverlay.Impact { Direction = new Vec3(0, 0, -1), Time = 1.1, Strength = 0.5 };
            Assert.True(DamageOverlay.TryArrow(imp, 0, 1600, 900, out var a));
            Assert.Equal(0f, a.Direction.X, 4);
            Assert.Equal(-1f, a.Direction.Y, 4);
            Assert.Equal(800f, a.Tip.X, 3);
            Assert.Equal(450f - (450f - 95f), a.Tip.Y, 3);   // radius capped at (h/2 − 95)
            Assert.Equal(0.76f + 0.35f * 0.5f, a.Scale, 5);
            Assert.Equal(1f, a.Fade, 5);                       // fully visible at time ≥ 0.48
            Assert.Equal(a.Fade, a.InnerAlpha, 5);
            Assert.Equal(a.Fade * 0.86f, a.OuterAlpha, 5);
        }

        [Fact]
        public void Overlay_merges_close_directions_and_keeps_four()
        {
            var o = new DamageOverlay();
            o.OnHit(10, new Vec3(0, 0, -1));
            o.OnHit(10, new Vec3(0.1f, 0, -1).Normalized()); // replace when dot > 0.93
            Assert.Single(o.Impacts);
            o.OnHit(10, new Vec3(1, 0, 0)); o.OnHit(10, new Vec3(0, 0, 1)); o.OnHit(10, new Vec3(-1, 0, 0));
            Assert.Equal(4, o.Impacts.Count);
            o.OnHit(10, new Vec3(0, 1, 0));
            Assert.Equal(4, o.Impacts.Count);
            o.OnHit(10, Vec3.Zero); // ignore hits with no direction
            Assert.Equal(4, o.Impacts.Count);
        }

        [Fact]
        public void BlockedRiseIntoCrouchKeepsProneBulletCutoff()
        {
            var player = new PlayerHealth { Position = new Vec3(0, 3, 0), Crouch = 1, Prone = 1 };
            Assert.Equal(3.5, player.HeadY, 5);
            var hit = new BulletHitInfo { Source = "police", Damage = 12, Position = new Vec3(0, 3.55f, 0) };
            player.BulletHit(hit);
            Assert.Equal(100.0, player.Hp);
            hit.Position = new Vec3(0, 3.45f, 0);
            player.BulletHit(hit);
            Assert.Equal(88.0, player.Hp);
        }

        [Fact]
        public void Player_blast_formula()
        {
            var p = new PlayerHealth { Position = Vec3.Zero };
            p.ApplyBlast(new Vec3(0, 1, 0), 1.0); // 35 at the center
            Assert.Equal(65.0, p.Hp);
            var far = new PlayerHealth { Position = Vec3.Zero };
            far.ApplyBlast(new Vec3(20, 1, 0), 1.0); // outside the 9.5 radius
            Assert.Equal(100.0, far.Hp);
        }
    }
}
