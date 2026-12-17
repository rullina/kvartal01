using System;
using System.Text.Json;
using Kvartal.Core.Ballistics;
using Xunit;

namespace Kvartal.Core.Tests
{
    public class OverlayVectorTests
    {
        /// <summary>Сценарий tests/ballistics_vectors.gd: удары с разных сторон, поворот, критический hp, падение.</summary>
        [Fact]
        public void Overlay_frames_match_godot()
        {
            JsonElement o = Vectors.Root.GetProperty("overlay");
            double dt = Vectors.D(o.GetProperty("dt"));
            var player = new PlayerHealth { Position = new Vec3(0, 0, -200) };
            var overlay = new DamageOverlay();
            var hurt = new HurtMeter();
            player.Damaged += amount =>
            {
                hurt.Add(amount);
                overlay.OnHit(amount, player.HitDirection);
            };
            double yaw = 0;
            var script = new System.Collections.Generic.Dictionary<int, Action>
            {
                [2] = () => player.Damage(10, new Vec3(0, 0, -4) + player.Position),
                [6] = () => player.Damage(12, new Vec3(4, 0, 0) + player.Position),
                [8] = () => player.Damage(14, new Vec3(0.05f, 0, -4) + player.Position),
                [10] = () => yaw = Math.PI / 2,
                [12] = () => player.Damage(5, new Vec3(0, 0, 4) + player.Position),
                [14] = () => player.Damage(4, new Vec3(-3, 0, 3) + player.Position),
                [16] = () => player.Damage(4, new Vec3(-3, 0, -3) + player.Position),
                [18] = () => player.Damage(4, Vec3.PositiveInfinity),
                [20] = () => player.Hp = 25,
                [60] = () => player.Hp = 5,
                [120] = () => player.Hp = 80,
                [200] = () => { player.Hp = 0; /* is_downed в Godot выставляется отдельно */ downed = true; },
            };
            int beats = 0, beatsExpected = 0;
            overlay.Heartbeat += _ => beats++;

            foreach (JsonElement f in o.GetProperty("frames").EnumerateArray())
            {
                int frame = f.GetProperty("frame").GetInt32();
                if (script.TryGetValue(frame, out var act)) act();
                // hurt в Godot падает до вызова _process, как здесь
                hurt.Tick(dt);
                overlay.Update(dt, hurt.Value, player.Hp, downed);
                string at = $"кадр {frame}";
                Assert.True(Math.Abs(hurt.Value - Vectors.D(f.GetProperty("hurt"))) < 1e-5, $"{at}: hurt {hurt.Value}");
                Assert.True(Math.Abs(player.Hp - Vectors.D(f.GetProperty("hp"))) < 1e-5, $"{at}: hp");
                Assert.True(Math.Abs(overlay.Critical - Vectors.D(f.GetProperty("critical"))) < 1e-5, $"{at}: critical {overlay.Critical}");
                Assert.True(Math.Abs(overlay.Pulse - Vectors.D(f.GetProperty("pulse"))) < 1e-5, $"{at}: pulse {overlay.Pulse}");
                Assert.True(Math.Abs(overlay.BeatTime - Vectors.D(f.GetProperty("beat_time"))) < 1e-5, $"{at}: beat_time {overlay.BeatTime}");
                Assert.Equal(f.GetProperty("edge").GetBoolean(), overlay.EdgeVisible);
                Assert.Equal(f.GetProperty("arrows").GetBoolean(), overlay.ArrowsVisible);
                JsonElement imp = f.GetProperty("impacts");
                Assert.Equal(imp.GetArrayLength(), overlay.Impacts.Count);
                for (int i = 0; i < overlay.Impacts.Count; i++)
                {
                    var it = overlay.Impacts[i];
                    Assert.True(it.Direction.DistanceTo(Vectors.V(imp[i].GetProperty("direction"))) < 1e-5, $"{at}: направление {i}");
                    Assert.True(Math.Abs(it.Time - Vectors.D(imp[i].GetProperty("time"))) < 1e-5, $"{at}: время {i}");
                    Assert.True(Math.Abs(it.Strength - Vectors.D(imp[i].GetProperty("strength"))) < 1e-5, $"{at}: сила {i}");
                    var (sx, sy) = DamageOverlay.ScreenDirection(it.Direction, yaw);
                    Assert.True(Math.Abs(sx - Vectors.D(imp[i].GetProperty("screen")[0])) < 1e-4, $"{at}: экран x {i}");
                    Assert.True(Math.Abs(sy - Vectors.D(imp[i].GetProperty("screen")[1])) < 1e-4, $"{at}: экран y {i}");
                }
            }
            Assert.True(beats > 0, "пульс должен был ударить");
        }

        bool downed;
    }
}
