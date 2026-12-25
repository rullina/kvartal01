using Kvartal.Contracts;
using System;
using System.Collections.Generic;
using System.Text.Json;
using Xunit;

namespace Kvartal.Doors.Tests
{
    /// <summary>Compare with Godot's hatch.gd and yarik_lid.gd. Check the burst at the hatch against the rules in hatch_scene.gd.</summary>
    public class HatchTests
    {
        const double Dt = 1.0 / 60.0;

        [Fact]
        public void RoofHeightMatchesGodot()
        {
            foreach (JsonElement c in V.Doc.GetProperty("hatch").GetProperty("roof_height").EnumerateArray())
            {
                double expected = c[2].GetDouble();
                double got = Hatch.RoofHeight(c[0].GetDouble(), c[1].GetDouble());
                if (double.IsInfinity(expected) || expected < -1e30)
                    Assert.True(double.IsNegativeInfinity(got), "вне крыши: " + c[0] + ", " + c[1]);
                else
                    V.Near(expected, got, "roof_height(" + c[0] + ", " + c[1] + ")", 1e-9);
            }
        }

        static Hatch Built()
        {
            JsonElement h = V.Doc.GetProperty("hatch");
            JsonElement bottom = h.GetProperty("bottom");
            var hatch = new Hatch();
            hatch.Build(bottom[0].GetDouble(), bottom[2].GetDouble(), h.GetProperty("top").GetDouble());
            return hatch;
        }

        [Fact]
        public void BuildMatchesGodot()
        {
            JsonElement b = V.Doc.GetProperty("hatch").GetProperty("built");
            Hatch hatch = Built();
            V.NearVec(b.GetProperty("center"), hatch.Center, "center");
            V.Near(b.GetProperty("roof_y").GetDouble(), hatch.RoofY, "roof_y", 1e-9);
            V.Near(b.GetProperty("curb_top").GetDouble(), hatch.CurbTop, "curb_top", 1e-9);
            V.NearVec(b.GetProperty("lid_pivot"), hatch.LidPivot, "lid_pivot");
            V.NearVec(b.GetProperty("top_point"), hatch.TopPoint(), "top_point");
            Vec3[] path = hatch.DescendPath();
            JsonElement expected = b.GetProperty("descend");
            Assert.Equal(expected.GetArrayLength(), path.Length);
            for (int i = 0; i < path.Length; i++)
                V.NearVec(expected[i], path[i], "descend_path " + i);
        }

        [Fact]
        public void LidAnimationMatchesGodot()
        {
            JsonElement h = V.Doc.GetProperty("hatch");
            Hatch hatch = Built();
            var host = new Host();
            int openedAt = -1, frame = 0;
            hatch.Opened = () => openedAt = frame;
            hatch.Open(host, 1.2);
            Assert.True(hatch.IsOpen);
            int i = 0;
            foreach (JsonElement e in h.GetProperty("open_frames").EnumerateArray())
            {
                hatch.Update(Dt);
                frame++;
                V.Near(e.GetDouble(), hatch.LidAngle, "открытие кадр " + i++, 1e-5);
            }
            Assert.Equal(h.GetProperty("opened_frame").GetInt32(), openedAt);
            Assert.Contains("metal@-2", host.Sounds);
            hatch.Close(host, 0.8);
            Assert.False(hatch.IsOpen);
            i = 0;
            foreach (JsonElement e in h.GetProperty("close_frames").EnumerateArray())
            {
                hatch.Update(Dt);
                V.Near(e.GetDouble(), hatch.LidAngle, "закрытие кадр " + i++, 1e-5);
            }
            Assert.Contains("metal@0", host.Sounds);
            // Open again, faster.
            hatch.Open(host, 0.5);
            i = 0;
            foreach (JsonElement e in h.GetProperty("open_fast_frames").EnumerateArray())
            {
                hatch.Update(Dt);
                V.Near(e.GetDouble(), hatch.LidAngle, "быстрое открытие кадр " + i++, 1e-5);
            }
        }

        [Fact]
        public void LidOpenOvershootsAndCloseIsMonotonic()
        {
            var hatch = new Hatch();
            var host = new Host();
            hatch.Open(host);
            double max = 0.0;
            for (int i = 0; i < 100; i++) { hatch.Update(Dt); max = Math.Max(max, hatch.LidAngle); }
            Assert.True(max > Hatch.LidOpenAngle, "перелёт TRANS_BACK");
            hatch.Open(host);   // Already open, so nothing happens.
            Assert.Equal(Hatch.LidOpenAngle, hatch.LidAngle, 6);
            hatch.Close(host);
            double prev = hatch.LidAngle;
            for (int i = 0; i < 60; i++) { hatch.Update(Dt); Assert.True(hatch.LidAngle <= prev + 1e-12); prev = hatch.LidAngle; }
            Assert.Equal(0.0, hatch.LidAngle, 9);
        }

        [Fact]
        public void RemoveAndResetLidMatchGodot()
        {
            JsonElement h = V.Doc.GetProperty("hatch");
            var hatch = new Hatch();
            hatch.RemoveLid();
            JsonElement r = h.GetProperty("after_remove");
            Assert.Equal(r[0].GetBoolean(), hatch.IsOpen);
            Assert.Equal(r[1].GetInt32(), hatch.LidCollisionLayer);
            Assert.Equal(r[2].GetBoolean(), hatch.LidVisible);
            hatch.ResetLid(true, true);
            r = h.GetProperty("after_reset");
            Assert.Equal(r[0].GetBoolean(), hatch.IsOpen);
            Assert.Equal(r[1].GetInt32(), hatch.LidCollisionLayer);
            Assert.Equal(r[2].GetBoolean(), hatch.LidVisible);
            V.Near(r[3].GetDouble(), hatch.LidAngle, "угол после reset", 1e-6);
            hatch.ResetLid(false, false);
            r = h.GetProperty("after_reset2");
            Assert.Equal(r[0].GetBoolean(), hatch.IsOpen);
            Assert.Equal(r[1].GetInt32(), hatch.LidCollisionLayer);
            Assert.Equal(r[2].GetBoolean(), hatch.LidVisible);
        }

        [Fact]
        public void LidShieldMatchesGodot()
        {
            JsonElement sh = V.Doc.GetProperty("hatch").GetProperty("shield");
            var shield = new LidShield();
            double angle = Hatch.LidOpenAngle;
            int i = 0;
            // Three successive hits increment hits and build up kick to a cap of 1.6.
            for (; i < 3; i++)
            {
                shield.Hit(angle);
                Assert.Equal(sh[i][0].GetInt32(), shield.Hits);
                V.Near(sh[i][1].GetDouble(), shield.Kick, "kick после попадания " + i, 1e-9);
            }
            for (; i < sh.GetArrayLength(); i++)
            {
                shield.Update(Dt, 0.0);
                V.Near(sh[i][1].GetDouble(), shield.Kick, "kick затухание " + i, 1e-9);
            }
            // Oscillation angle = base + 0.025·kick·sin(t·0.06). Return null when still.
            var s2 = new LidShield();
            Assert.Null(s2.Update(Dt, 100.0));
            s2.Hit(1.0);
            double? a = s2.Update(Dt, 1000.0);
            Assert.NotNull(a);
            double kick = 0.9 - Dt * 5.0;
            V.Near(1.0 + 0.025 * kick * Math.Sin(1000.0 * 0.06), a.Value, "угол крышки при колебании", 1e-12);
        }

        [Fact]
        public void BurstFollowsRateAndConsumesRandomInOrder()
        {
            var burst = new LidBurst();
            burst.Start();
            Assert.True(burst.Active);
            var rng = new GdRandom(1724UL);
            var check = new Kvartal.SoundDsp.GodotRandom(1724UL);
            Vec3 pivot = new Vec3(-19.5f, 9.4f, -1.65f);
            int total = 0;
            bool finished = false;
            int frames = 0;
            while (burst.Active && frames < 200)
            {
                List<Vec3> shots = burst.Step(Dt, pivot, rng, out finished);
                foreach (Vec3 s in shots)
                {
                    float x = (float)check.RandfRangeGlobal(-0.2, 0.25), y = (float)check.RandfRangeGlobal(-0.45, 0.5), z = (float)check.RandfRangeGlobal(-0.55, 0.55);
                    Vec3 expected = pivot + new Vec3(0f, 0.55f, 0f) + new Vec3(x, y, z);
                    Assert.Equal(expected.X, s.X);
                    Assert.Equal(expected.Y, s.Y);
                    Assert.Equal(expected.Z, s.Z);
                    Assert.InRange(s.X - pivot.X, -0.2001f, 0.2501f);
                }
                total += shots.Count;
                frames++;
            }
            Assert.Equal(26, total);
            Assert.True(finished);
            Assert.InRange(frames, 59, 62);          // 26 shots at 26 per second take about a second.
            Assert.Empty(burst.Step(Dt, pivot, rng, out finished));
            Assert.False(finished);
        }
    }
}
