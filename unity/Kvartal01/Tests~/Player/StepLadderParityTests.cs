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
    /// <summary>Сверка автоподъёма, лестницы, обзора и тряски с настоящим scripts/player.gd (tests/player_step_ladder_trace.gd).</summary>
    public sealed class StepLadderParityTests
    {
        private const double Tolerance = 2e-5;
        private const double Dt = 1.0 / 60.0;
        private readonly ITestOutputHelper output;

        public StepLadderParityTests(ITestOutputHelper output) => this.output = output;

        public static IEnumerable<object[]> StepCases() =>
            new[] { "wide_12", "wide_28", "run_28", "wall_40", "thin_25", "ramp_20", "low_ceiling", "step_prone" }
                .Select(n => new object[] { n });

        [Theory]
        [MemberData(nameof(StepCases))]
        public void StepUpMatchesGodot(string name)
        {
            var records = Read<StepRecord[]>("step_" + name);
            int risen = 0;
            foreach (var (r, i) in records.Select((r, i) => (r, i)))
            {
                var probe = new ReplayProbe(r.Calls);
                float rise = StepUp.TryStep(r.Grounded, r.Velocity[1], r.Prone, V(r.Wish), probe);
                Assert.True(probe.Exhausted, $"{name} [{i}]: C# сделал меньше пробных ходов, чем Godot");
                Assert.True(Math.Abs(rise - r.Rise) <= (r.Rise > 0 ? Tolerance + 0.004 : Tolerance),
                    $"{name} [{i}]: Godot rise={r.Rise:R}, C#={rise:R}");
                if (rise > 0)
                {
                    risen++;
                    Assert.True(Math.Abs(probe.Raised - (rise + 0.004f)) <= Tolerance);
                    Assert.True(Math.Abs(r.Rise - (rise + 0.004f)) <= Tolerance, $"{name} [{i}]: подъём позиции");
                }
            }
            output.WriteLine($"{name}: {records.Length} тактов, подъёмов {risen}");
        }

        [Fact]
        public void StepUpReferenceCoversTheRules()
        {
            int Risen(string n) => Read<StepRecord[]>("step_" + n).Count(r => r.Rise > 0);
            Assert.True(Risen("wide_12") >= 1);
            Assert.True(Risen("wide_28") >= 1);
            Assert.True(Risen("run_28") >= 1);
            Assert.True(Risen("thin_25") >= 1);
            Assert.Equal(0, Risen("wall_40"));
            Assert.Equal(0, Risen("ramp_20"));
            Assert.Equal(0, Risen("low_ceiling"));
            Assert.Equal(0, Risen("step_prone"));
            Assert.All(Read<StepRecord[]>("step_step_prone"), r => Assert.Empty(r.Calls));
        }

        public static IEnumerable<object[]> LadderCases() =>
            new[] { "up_exit", "up_down", "facing_away", "controls_off" }.Select(n => new object[] { n });

        [Theory]
        [MemberData(nameof(LadderCases))]
        public void LadderMatchesGodot(string name)
        {
            var records = Read<LadderRecord[]>("ladder_" + name);
            var zone = new LadderZone(new Vector3(0, 0, -0.5f), new Vector3(0, 5, -0.5f), new Vector3(0, 5.2f, -2.5f));
            var climb = new LadderClimb();
            double max = 0;
            foreach (var (r, i) in records.Select((r, i) => (r, i)))
            {
                climb.Steps = r.Steps;
                climb.WalkAcc = r.WalkAcc;
                var result = climb.Tick(Dt, V(r.Pos), r.Yaw, r.Controls, r.Up, r.Down, r.Zone ? zone : (LadderZone?)null);
                Assert.True(result.Handled == r.Handled, $"{name} [{i}]: handled Godot={r.Handled}");
                Assert.True(climb.Climbing == r.Climbing, $"{name} [{i}]: climbing Godot={r.Climbing}");
                Assert.True(climb.Exiting == r.Exiting, $"{name} [{i}]: exiting Godot={r.Exiting}");
                if (r.Handled)
                {
                    for (int a = 0; a < 3; a++)
                    {
                        double e = Math.Abs(Component(result.Position, a) - r.After[a]);
                        max = Math.Max(max, e);
                        Assert.True(e <= Tolerance, $"{name} [{i}] after[{a}]: Godot={r.After[a]:R}, C#={Component(result.Position, a):R}");
                    }
                }
                Assert.True(Math.Abs(climb.Steps - r.StepsAfter) <= Tolerance, $"{name} [{i}] steps");
                Assert.True(Math.Abs(climb.WalkAcc - r.WalkAccAfter) <= Tolerance, $"{name} [{i}] walk_acc");
            }
            output.WriteLine($"{name}: {records.Length} тактов, максимальная ошибка {max:E3}");
        }

        [Fact]
        public void LadderReferenceCoversTheRules()
        {
            var up = Read<LadderRecord[]>("ladder_up_exit");
            Assert.Contains(up, r => r.Climbing);
            Assert.Contains(up, r => r.Exiting);
            Assert.True(up.Last(r => r.Handled).After[1] > 5.0, "выход на крышу");
            var away = Read<LadderRecord[]>("ladder_facing_away");
            Assert.All(away, r => Assert.False(r.Handled));
            var off = Read<LadderRecord[]>("ladder_controls_off");
            Assert.Contains(off, r => !r.Controls && !r.Climbing);
            var down = Read<LadderRecord[]>("ladder_up_down");
            Assert.True(down.Any(r => r.Climbing) && !down[^1].Climbing, "спустился и сошёл");
        }

        [Fact]
        public void ViewAndCameraMatchGodot()
        {
            var frames = Read<ViewFrame[]>("view");
            var view = new PlayerView { Yaw = 0.3, Pitch = 0.1 };
            double hp = 100;
            bool downed = false;
            bool? weapon = null;
            double max = 0;
            foreach (var (f, i) in frames.Select((f, i) => (f, i)))
            {
                if (f.Ctx.Weapon && weapon != true)
                {
                    view.WeaponViewAngle = zoom => 62.0 + (20.0 - 62.0) * zoom;
                    weapon = true;
                }
                var keys = f.Ctx.Keys;
                view.Tick(Dt, f.Ctx.Controls, f.Ctx.Aim, keys.Contains("Left"), keys.Contains("Right"), keys.Contains("Up"), keys.Contains("Down"));
                Vector2 kick = f.Ctx.Weapon ? new Vector2(0.01f, -0.02f) : Vector2.Zero;
                Vector3 rot = view.CameraRotation(Dt, true, kick);
                var pos = V(f.Ctx.Pos);
                void Damage(double amount)
                {
                    if (downed || amount <= 0.0)
                        return;
                    amount = Math.Min(hp, amount);
                    hp -= amount;
                    view.Hurt(amount, true);
                    if (hp <= 0.0)
                        downed = true;
                }
                if (f.Ctx.Damage > 0)
                {
                    Damage(f.Ctx.Damage);
                    rot = view.CameraRotation(0, true, kick);
                }
                if (f.Ctx.Blast)
                {
                    double r = 9.5, d = Vector3.Distance(pos + new Vector3(0, 1f, 0), new Vector3(2, 1, 0));
                    if (d < r)
                        Damage(Math.Round(35.0 * (1.0 - d / r), MidpointRounding.AwayFromZero));
                    view.BlastShake(d, r, true);
                    rot = view.CameraRotation(0, true, kick);
                }
                Near("yaw", f.Yaw, view.Yaw);
                Near("pitch", f.Pitch, view.Pitch);
                Near("zoom", f.Zoom, view.Zoom);
                Near("viewScale", f.ViewScale, view.ViewScale());
                Near("cam.x", f.CamRot[0], rot.X);
                Near("cam.z", f.CamRot[2], rot.Z);
                Near("fov", f.Fov, view.VerticalFov(f.SettingsFov, f.Aspect), 2e-4);
                Near("hurtKick", f.HurtKick, view.HurtKick);
                Near("hp", f.Hp, hp);
                Assert.Equal(f.Downed, downed);

                void Near(string field, double expected, double actual, double tol = Tolerance)
                {
                    double e = Math.Abs(expected - actual);
                    max = Math.Max(max, e);
                    Assert.True(e <= tol, $"view [{i}] {field}: Godot={expected:R}, C#={actual:R}");
                }
            }
            output.WriteLine($"view: {frames.Length} кадров, максимальная ошибка {max:E3}");
            Assert.Contains(frames, f => Math.Abs(f.Pitch - 1.43) < 1e-6);
            Assert.Contains(frames, f => Math.Abs(f.Pitch + 1.46) < 1e-6);
            Assert.Contains(frames, f => f.Zoom > 0.9);
            Assert.Contains(frames, f => f.HurtKick > 0.01);
            Assert.Contains(frames, f => f.Downed);
        }

        [Fact]
        public void MouseLookFollowsPlayerGdFormula()
        {
            // В headless-Godot мышь не захватывается, эталонной трассы нет: проверка по формуле из player.gd,
            // yaw -= x·sens·0,00212·view_scale, pitch = clamp(pitch − y·sens·0,00212·view_scale, −1,46, 1,43).
            var view = new PlayerView();
            view.MouseLook(new Vector2(30, 12), new Vector2(1, 1));
            Assert.Equal(-30 * 0.00212, view.Yaw, 12);
            Assert.Equal(-12 * 0.00212, view.Pitch, 12);
            view.MouseLook(new Vector2(0, -900), new Vector2(1, 1));
            Assert.Equal(1.43, view.Pitch, 12);
            view.MouseLook(new Vector2(0, 2000), new Vector2(1, 1));
            Assert.Equal(-1.46, view.Pitch, 12);
            view.MouseLook(new Vector2(0, 100), new Vector2(1, -1));       // invert_y
            Assert.True(view.Pitch > -1.46);
            // зум уменьшает чувствительность на view_scale = tan(угол/2)/tan(31°)
            var zoomed = new PlayerView { WeaponViewAngle = _ => 31.0 };
            zoomed.MouseLook(new Vector2(100, 0), new Vector2(1, 1));
            double scale = Math.Tan(15.5 * Math.PI / 180) / Math.Tan(31 * Math.PI / 180);
            Assert.Equal(-100 * 0.00212 * scale, zoomed.Yaw, 12);
        }

        // ---- чтение трассы ------------------------------------------------------------------------------------

        private static T Read<T>(string name)
        {
            var doc = Load();
            Assert.StartsWith("4.6.2-stable", doc.GetProperty("engine").GetString());
            Assert.Equal("9e4f0d8e4662111cbcc2914daa5b120b07ebf1e666be3239a47a67efb5211d97", doc.GetProperty("playerSha256").GetString());
            return doc.GetProperty("cases").GetProperty(name).Deserialize<T>(Options);
        }

        private static JsonElement Load()
        {
            string path = Environment.GetEnvironmentVariable("KVARTAL_STEP_TRACE") ??
                          Path.Combine(AppContext.BaseDirectory, "player_step_ladder.json");
            return JsonDocument.Parse(File.ReadAllText(path)).RootElement;
        }

        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

        private static Vector3 V(float[] a) => new Vector3(a[0], a[1], a[2]);
        private static float Component(Vector3 v, int i) => i == 0 ? v.X : i == 1 ? v.Y : v.Z;

        private sealed class ReplayProbe : IStepProbe
        {
            private readonly Call[] calls;
            private int next;
            public float Raised { get; private set; }
            public bool Exhausted => next == calls.Length;

            public ReplayProbe(Call[] calls) => this.calls = calls;

            public StepHit TestMove(Vector3 offset, Vector3 motion, int maxCollisions)
            {
                Assert.True(next < calls.Length, "C# сделал лишний пробный ход");
                var c = calls[next++];
                Assert.True(Vector3.Distance(offset, V(c.Offset)) <= Tolerance, $"ход {next}: смещение Godot={string.Join(",", c.Offset)} C#={offset}");
                Assert.True(Vector3.Distance(motion, V(c.Motion)) <= Tolerance, $"ход {next}: движение Godot={string.Join(",", c.Motion)} C#={motion}");
                Assert.Equal(c.Max, maxCollisions);
                return c.Hit ? new StepHit(true, V(c.Normal), c.Travel) : StepHit.None;
            }

            public void Raise(float meters) => Raised = meters;
        }

        public sealed record Call(float[] Offset, float[] Motion, int Max, bool Hit, float[] Normal, float Travel);
        public sealed record StepRecord(bool Grounded, float[] Velocity, float[] Wish, double Prone, Call[] Calls, float Rise, double StepEase);
        public sealed record LadderRecord(float[] Pos, double Yaw, bool Controls, bool Zone, bool Up, bool Down, double Steps, double WalkAcc,
            bool Handled, float[] After, bool Climbing, bool Exiting, double StepsAfter, double WalkAccAfter, float[] Velocity);
        public sealed record Ctx(string[] Keys, bool Aim, double Scale, bool Weapon, bool Controls, double Damage, bool Blast, float[] Pos);
        public sealed record ViewFrame(Ctx Ctx, double Yaw, double Pitch, double Zoom, double ViewScale, double[] CamRot, double Fov, double Aspect,
            double SettingsFov, double HurtKick, double Hp, bool Downed);
    }
}
