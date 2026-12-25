using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Kvartal.Core.Ballistics;
using Xunit;

namespace Kvartal.Weapons.Tests
{
    public class RunVectorTests
    {
        public static IEnumerable<object[]> Ids() =>
            Vectors.Root.GetProperty("runs").EnumerateArray().Select(r => new object[] { r.GetProperty("id").GetString() });

        [Theory, MemberData(nameof(Ids))]
        public void Run_matches_godot(string id)
        {
            JsonElement run = Vectors.Run(id);
            Replay rp = Replay.Run(id);

            // shots match by tick, bullet parameters and source
            JsonElement shots = run.GetProperty("shots");
            Assert.Equal(shots.GetArrayLength(), rp.Sink.Shots.Count);
            double crouch = run.GetProperty("setup").TryGetProperty("crouch", out var c) ? c.GetDouble() : 0.0;
            for (int i = 0; i < rp.Sink.Shots.Count; i++)
            {
                JsonElement want = shots[i];
                RecordedShot got = rp.Sink.Shots[i];
                string at = $"{id}: выстрел {i}";
                Assert.True(want.GetProperty("tick").GetInt32() == rp.ShotTicks[i], at + ": такт");
                Assert.True(got.Origin.DistanceTo(Vectors.V(want.GetProperty("origin"))) < Vectors.Tol, at + ": точка вылета");
                Assert.True(Math.Abs(got.Velocity.Length - want.GetProperty("speed").GetDouble()) < 0.02, at + ": скорость");
                Assert.Equal(want.GetProperty("gravity").GetDouble(), got.Gravity);
                Assert.Equal(want.GetProperty("drag").GetDouble(), got.Drag);
                Assert.Equal(want.GetProperty("damage").GetDouble(), got.Damage);
                Assert.Equal(want.GetProperty("source").GetString(), got.Source);
                Assert.Equal(want.GetProperty("tracer").GetBoolean(), got.Tracer);

                // Godot's random values fall within the bounds set by the weapon formulas
                CheckRandomBounds(run.GetProperty("weapon").GetString(), crouch, want, at);
            }
        }

        static void CheckRandomBounds(string weapon, double crouch, JsonElement shot, string at)
        {
            double dev = shot.GetProperty("rnd_deviation").GetDouble();
            double pitch = shot.GetProperty("rnd_pitch_delta").GetDouble();
            double yaw = shot.GetProperty("rnd_yaw_delta").GetDouble();
            double k = 1.0 - 0.35 * crouch;
            switch (weapon)
            {
                case "ak":
                    Assert.InRange(pitch, AkWeapon.RecoilPitch * k * 0.7 - 1e-6, AkWeapon.RecoilPitch * k * 1.3 + 1e-6);
                    Assert.InRange(Math.Abs(yaw), 0.0, 0.0014 + 1e-6);
                    Assert.True(dev <= Math.Atan(AkWeapon.BaseSpread + AkWeapon.MaxSpread) + 1e-5, at + ": разброс");
                    break;
                case "mg":
                    Assert.InRange(pitch, MachineGun.RecoilPitch * k * 0.7 - 1e-6, MachineGun.RecoilPitch * k * 1.3 + 1e-6);
                    Assert.InRange(Math.Abs(yaw), 0.0, 0.0018 + 1e-6);
                    Assert.True(dev <= Math.Atan(MachineGun.BaseSpread + MachineGun.MaxSpread) + 1e-5, at + ": разброс");
                    break;
                case "pm":
                    Assert.Equal(0.006, pitch, 5);
                    Assert.Equal(0.0, yaw, 6);
                    Assert.True(dev <= Math.Atan(PmWeapon.SpreadRadius) + 1e-5, at + ": разброс");
                    break;
                case "rifle":
                    Assert.Equal(0.012, pitch, 5);
                    Assert.True(dev < 1e-5, at + ": у винтовки нет разброса");
                    break;
            }
        }

        [Fact]
        public void Ak_burst_empties_magazine_then_reloads_full()
        {
            Replay rp = Replay.Run("ak_burst");
            var ak = (AkWeapon)rp.Weapon;
            Assert.False(ak.Ammo.Reloading);
            Assert.Equal(AkWeapon.MagSize * (AkWeapon.SpareMags + 1) - ak.Shots, ak.Ammo.Mag + ak.Ammo.Reserve);
        }

        [Fact]
        public void Machine_gun_overheats_after_52_shots()
        {
            Replay rp = Replay.Run("mg_overheat");
            Assert.Equal(52, rp.Sink.Shots.Count);
        }
    }
}
