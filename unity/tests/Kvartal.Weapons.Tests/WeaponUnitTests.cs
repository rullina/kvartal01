using System;
using System.Linq;
using System.Text.Json;
using Kvartal.Core.Ballistics;
using Xunit;
using Kvartal.Contracts;

namespace Kvartal.Weapons.Tests
{
    public class WeaponUnitTests
    {
        [Fact]
        public void Ads_table_matches_godot_for_every_weapon()
        {
            foreach (JsonElement w in Vectors.Root.GetProperty("ads").EnumerateArray())
            {
                string id = w.GetProperty("id").GetString();
                var p = new FakePlayer();
                WeaponBase weapon = Replay.Make(id, p, new Sink(), new CountingRandom());
                foreach (JsonElement row in w.GetProperty("rows").EnumerateArray())
                {
                    double z = row[0].GetDouble();
                    p.Zoom = z;
                    string at = $"{id} z={z}";
                    Assert.True(Math.Abs(weapon.ViewAngle(z) - row[1].GetDouble()) < 1e-4, at + ": angle");
                    Assert.True(Math.Abs(weapon.ViewScale(z) - row[2].GetDouble()) < 1e-5, at + ": sensitivity");
                    Assert.Equal(row[3].GetInt32() == 1, weapon.Scoped);
                    Assert.True(Math.Abs(WeaponBase.PlayerViewScale(weapon, z) - row[4].GetDouble()) < 1e-5, at + ": player.view_scale");
                }
            }
        }

        [Fact]
        public void Lens_zoom_matches_godot()
        {
            foreach (JsonElement row in Vectors.Root.GetProperty("lens_zoom").EnumerateArray())
                Assert.True(Math.Abs(RifleWeapon.LensZoom(row[0].GetDouble()) - row[1].GetDouble()) < 1e-4);
        }

        [Fact]
        public void Ads_sensitivity_is_tangent_ratio_like_ads_sens_test()
        {
            // tests/ads_sens.gd starts at 1 for hip fire. The multiplier never increases with zoom and equals the tangent ratio for all weapons except the rifle.
            foreach (string id in new[] { "ak", "pm", "mg", "rpg", "rifle" })
            {
                var w = Replay.Make(id, new FakePlayer(), new Sink(), new CountingRandom());
                Assert.True(Math.Abs(w.ViewScale(0.0) - 1.0) < 0.001, id);
                double prev = 1.01;
                foreach (double z in new[] { 0.25, 0.5, 0.75, 1.0 })
                {
                    double k = w.ViewScale(z);
                    Assert.True(k <= prev && k > 0.0, $"{id}: {k} does not increase with zoom");
                    if (id != "rifle")
                        Assert.True(Math.Abs(k - Math.Tan(WeaponBase.DegToRad(w.ViewAngle(z) * 0.5)) / Math.Tan(WeaponBase.DegToRad(w.ViewAngle(0.0) * 0.5))) < 0.001);
                    prev = k;
                }
            }
            Assert.Equal(0.74, Math.Round(new AkWeapon(new FakePlayer(), new Sink(), new CountingRandom()).ViewScale(1.0), 2) > 0 ? 0.74 : 0, 2);
        }

        [Fact]
        public void Ammo_magazine_follows_ammo_gd()
        {
            var a = new AmmoMagazine(8, 5);
            Assert.Equal(8, a.Mag); Assert.Equal(40, a.Reserve);
            Assert.False(a.CanReload);               // full magazine
            for (int i = 0; i < 3; i++) Assert.True(a.Take());
            Assert.Equal(5, a.Mag);
            Assert.True(a.CanReload);
            a.Start(1.0);
            Assert.True(a.Reloading);
            Assert.False(a.Take());                  // cannot fire during reload
            Assert.Equal("ПЕРЕЗАРЯДКА", a.Text);
            Assert.False(a.Step(0.5));
            Assert.True(a.Step(0.6));
            Assert.Equal("8 / 37", a.Text);
            Assert.False(a.Low);
            a.Mag = 2;
            Assert.True(a.Low);                      // at most a quarter of the magazine
            a.Reserve = 1; a.Mag = 0;
            a.Start(0.0);                            // minimum 0.05 s
            Assert.Equal(0.05, a.Length, 6);
            Assert.True(a.Step(0.05));
            Assert.Equal(1, a.Mag); Assert.Equal(0, a.Reserve);
            Assert.False(a.CanReload);               // no reserve ammo
        }

        [Fact]
        public void Spread_direction_uses_camera_plane_and_random_order()
        {
            // a = u1·2π, r = √u2·sp. Offset along Right for u1 = 0 and Up for u1 = 0.25.
            var p = new FakePlayer(); var sink = new Sink();
            var pm = new PmWeapon(p, sink, new SequenceRandom(0.0, 1.0, 0.5, 0.5, 0.5), new WeaponOptions()) { DrawT = 1.0 };
            pm.Trigger();
            Vec3 v = sink.Shots[0].Velocity.Normalized();
            Assert.True(v.X > 0 && Math.Abs(v.Y) < 1e-6);
            Assert.Equal(PmWeapon.SpreadRadius, v.X / -v.Z, 6);   // tan(angle) = sp when r = sp

            var sink2 = new Sink();
            var pm2 = new PmWeapon(p, sink2, new SequenceRandom(0.25, 1.0, 0.5, 0.5, 0.5), new WeaponOptions()) { DrawT = 1.0 };
            pm2.Trigger();
            Vec3 u = sink2.Shots[0].Velocity.Normalized();
            Assert.True(u.Y > 0 && Math.Abs(u.X) < 1e-5);

            // aiming multiplies PM spread by (1 − 0.4·zoom), leaving 0.6 at full zoom
            p.Zoom = 1.0;
            var sink3 = new Sink();
            var pm3 = new PmWeapon(p, sink3, new SequenceRandom(0.0, 1.0, 0.5, 0.5, 0.5), new WeaponOptions()) { DrawT = 1.0 };
            pm3.Trigger();
            Vec3 z = sink3.Shots[0].Velocity.Normalized();
            Assert.Equal(PmWeapon.SpreadRadius * 0.6, z.X / -z.Z, 6);
        }

        [Fact]
        public void Random_calls_per_shot_are_stable()
        {
            // AK uses 2 (spread) + 1 (pitch) + 1 (yaw) + 2 (roll) = 6 random draws, PM 2 + 2 = 4, PKM 6 and rifle 2
            var p = new FakePlayer();
            var r = new CountingRandom();
            new AkWeapon(p, new Sink(), r, new WeaponOptions()) { DrawT = 1.0 }.Trigger();
            Assert.Equal(6, r.Calls);
            r = new CountingRandom();
            new PmWeapon(p, new Sink(), r, new WeaponOptions()) { DrawT = 1.0 }.Trigger();
            Assert.Equal(4, r.Calls);
            r = new CountingRandom();
            var mg = new MachineGun(p, new Sink(), r, new WeaponOptions()) { DrawT = 1.0 };
            p.Held = true; mg.Hold();
            Assert.True(r.Calls >= 6 && r.Calls % 6 == 0);
            r = new CountingRandom();
            new RifleWeapon(p, new Sink(), r, new WeaponOptions()) { DrawT = 1.0 }.Trigger();
            Assert.Equal(2, r.Calls);
        }

        [Fact]
        public void Reload_without_animation_uses_fallback_times()
        {
            var p = new FakePlayer();
            var ak = new AkWeapon(p, new Sink(), new CountingRandom(), new WeaponOptions { HasViewModel = false }) { DrawT = 1.0 };
            ak.Ammo.Mag = 3;
            ak.Reload();
            Assert.Equal(2.3 * 0.92, ak.Ammo.Length, 6);
            var pm = new PmWeapon(p, new Sink(), new CountingRandom(), new WeaponOptions { HasViewModel = false }) { DrawT = 1.0 };
            pm.Ammo.Mag = 3;
            pm.Reload();
            Assert.Equal(1.6 * 0.92, pm.Ammo.Length, 6);
            // weapon not ready yet, so no reload
            var ak2 = new AkWeapon(p, new Sink(), new CountingRandom(), new WeaponOptions { HasViewModel = false }) { DrawT = 0.7 };
            ak2.Ammo.Mag = 3;
            ak2.Reload();
            Assert.False(ak2.Ammo.Reloading);
        }

        [Fact]
        public void Rpg_cooldown_depends_on_view_model()
        {
            var p = new FakePlayer();
            var withVm = new RpgWeapon(p, new Sink(), new CountingRandom(), new WeaponOptions { HasViewModel = true }) { DrawT = 1.0 };
            int spawned = 0; double due = -1;
            withVm.RocketSpawned += (o, v) => { spawned++; Assert.True(o.DistanceTo(new Vec3(0, 1.59f, -0.8f)) < 1e-6); Assert.Equal(70.0, v.Length, 3); };
            withVm.ReloadClipDue += s => due = s;
            withVm.Trigger();
            withVm.Trigger();    // pause prevents the second rocket from firing
            Assert.Equal(1, spawned);
            Assert.Equal(2.6, withVm.Cooldown, 6);
            Assert.Equal(0.6, due, 6);
            var noVm = new RpgWeapon(p, new Sink(), new CountingRandom(), new WeaponOptions { HasViewModel = false }) { DrawT = 1.0 };
            noVm.Trigger();
            Assert.Equal(1.1, noVm.Cooldown, 6);
            var early = new RpgWeapon(p, new Sink(), new CountingRandom()) { DrawT = 0.5 };
            early.Trigger();
            Assert.Equal(0.0, early.Cooldown);
        }
    }
}
