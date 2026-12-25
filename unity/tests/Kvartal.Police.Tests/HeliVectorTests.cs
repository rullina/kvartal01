using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Kvartal.Contracts;
using Xunit;

namespace Kvartal.Vehicles.Police.Tests
{
    /// <summary>Compare the helicopter with tests/vectors/police.json captured from Godot's actual heli.gd.</summary>
    public class HeliVectorTests
    {
        const double Tol = 2e-5;
        static readonly string[] Fields =
        {
            "x", "y", "z", "vx", "vy", "vz", "yaw", "yaw_rate", "tilt", "bank", "ax", "ay", "az", "wp", "sim_time",
            "on_station", "sax", "say", "saz", "health", "stage", "rpm", "tail_spin", "crash_vy", "spin_rate", "burn_t",
        };

        static PoliceHeli Make(string kind, Vec3 at, FakeHeliEnv env)
        {
            var h = new PoliceHeli(kind, new Seq(0.5), env) { Phase = 0.0, Position = at, WeaponsFree = false };
            return h;
        }

        static double[] Row(PoliceHeli h) => new[]
        {
            (double)h.Position.X, h.Position.Y, h.Position.Z, h.Vel.X, h.Vel.Y, h.Vel.Z, h.Yaw, h.YawRate, h.Tilt, h.Bank,
            h.Acc.X, h.Acc.Y, h.Acc.Z, h.Wp, h.SimTime, h.OnStation ? 1 : 0, h.SearchAim.X, h.SearchAim.Y, h.SearchAim.Z,
            double.IsInfinity(h.Health) ? -1.0 : h.Health, h.Stage, h.Rpm, h.TailSpin, h.CrashVy, h.SpinRate, h.BurnT,
        };

        static void CheckRow(string where, double[] got, JsonElement want)
        {
            for (int k = 0; k < Fields.Length; k++)
            {
                double w = want[k].GetDouble();
                Assert.True(Math.Abs(got[k] - w) <= Tol, $"{where} field {Fields[k]}: {got[k]} != {w}");
            }
        }

        static void RunPhase(PoliceHeli h, FakeHeliEnv env, JsonElement ph, string id)
        {
            string name = ph.GetProperty("name").GetString();
            int ticks = ph.GetProperty("ticks").GetInt32();
            int stride = ph.GetProperty("stride").GetInt32();
            var rows = ph.GetProperty("rows").EnumerateArray().ToList();
            var modes = ph.GetProperty("modes").EnumerateArray().Select(m => m.GetString()).ToList();
            var arrived = new List<int>(); var destroyed = new List<int>(); var crashed = new List<int>();
            int i = 0;
            Action a = () => arrived.Add(i);
            Action<PoliceHeli> d = _ => destroyed.Add(i);
            Action<PoliceHeli> c = _ => crashed.Add(i);
            h.Arrived += a; h.Destroyed += d; h.Crashed += c;
            int roundsBefore = env.Rounds.Count;
            int ri = 0;
            for (i = 0; i < ticks; i++)
            {
                env.Tick = i;
                h.Step(Vectors.Dt);
                if ((i + 1) % stride == 0 || i == ticks - 1)
                {
                    Assert.Equal(modes[ri], h.ModeName);
                    CheckRow($"{id}/{name} tick {i + 1}", Row(h), rows[ri]);
                    ri++;
                }
            }
            h.Arrived -= a; h.Destroyed -= d; h.Crashed -= c;
            Assert.Equal(rows.Count, ri);
            var ev = ph.GetProperty("events");
            Assert.Equal(ev.GetProperty("arrived").EnumerateArray().Select(x => x.GetInt32()), arrived);
            Assert.Equal(ev.GetProperty("destroyed").EnumerateArray().Select(x => x.GetInt32()), destroyed);
            Assert.Equal(ev.GetProperty("crashed").EnumerateArray().Select(x => x.GetInt32()), crashed);
            int start = ph.GetProperty("start_tick").GetInt32();
            var want = ph.GetProperty("rounds").EnumerateArray().ToList();
            var got = env.Rounds.Skip(roundsBefore).ToList();
            Assert.Equal(want.Count, got.Count);
            for (int k = 0; k < want.Count; k++)
            {
                Assert.Equal(want[k].GetProperty("tick").GetInt32() - start, got[k].Tick);
                Assert.Equal(want[k].GetProperty("source").GetString(), got[k].Source);
                Assert.Equal(want[k].GetProperty("speed").GetDouble(), got[k].Velocity.Length, 1);
                Assert.Equal(want[k].GetProperty("gravity").GetDouble(), got[k].Gravity, 6);
                Assert.Equal(want[k].GetProperty("drag").GetDouble(), got[k].Drag, 6);
                Assert.Equal(want[k].GetProperty("damage").GetDouble(), got[k].Damage, 6);
                Assert.Equal(want[k].GetProperty("tracer").GetBoolean(), got[k].Tracer);
            }
        }

        [Fact]
        public void PoliceFlightMatchesGodot()
        {
            var v = Vectors.Heli("police_flight");
            var env = new FakeHeliEnv();
            var h = Make("police", new Vec3(0f, 22f, 40f), env);
            Assert.Equal(v.GetProperty("rotor_r").GetDouble(), h.Spec.RotorRadius, 6);
            var phases = v.GetProperty("phases").EnumerateArray().ToList();
            var path = new[] { new Vec3(0f, 22f, 40f), new Vec3(30f, 26f, 0f), new Vec3(40f, 24f, -60f), new Vec3(-10f, 20f, -90f) };
            h.Yaw = 0.0;
            h.FlyPath(path, 26.0);
            RunPhase(h, env, phases[0], "police_flight");
            h.Engage(new Vec3(-23f, 0f, -21f));
            h.OrbitTime = 1000.0;
            RunPhase(h, env, phases[1], "police_flight");
            Vec3 eye = env.TargetEye;
            h.AttackPoint = eye + new Vec3(0f, 0f, -31f);
            h.AttackPoint = h.AttackPoint.WithY(eye.Y + 10f);
            h.AttackSlide = new Vec3(1f, 0f, 0f) * 2.8f;
            h.OnStation = false;
            h.AttackTime = 1000.0;
            h.SetMode(HeliMode.Attack);
            RunPhase(h, env, phases[2], "police_flight");
            h.Burst = new HeliBurst { Left = 15, Total = 15, Start = new Vec3(5f, 0f, -55f), End = new Vec3(-3f, 0f, -62f), Acc = 0.0, Aimed = 0.0 };
            h.GunCool = 0.0;
            RunPhase(h, env, phases[3], "police_flight");
            Assert.Equal(15, env.Rounds.Count);
            // choose the post-burst pause from gap [0.9, 1.8] and count it down through the end of the phase
            Assert.InRange(h.GunCool, 0.9 - 1.0, 1.8);
            h.HoverAt(new Vec3(10f, 18f, -30f));
            RunPhase(h, env, phases[4], "police_flight");
        }

        [Fact]
        public void GunshipFlightMatchesGodot()
        {
            var v = Vectors.Heli("gunship_flight");
            var env = new FakeHeliEnv();
            var h = Make("gunship", new Vec3(60f, 30f, 80f), env);
            var phases = v.GetProperty("phases").EnumerateArray().ToList();
            h.FlyPath(new[] { new Vec3(60f, 30f, 80f), new Vec3(20f, 24f, 10f) }, 30.0);
            RunPhase(h, env, phases[0], "gunship_flight");
            h.Engage(new Vec3(-23f, 0f, -21f));
            h.OrbitTime = 1000.0;
            RunPhase(h, env, phases[1], "gunship_flight");
        }

        static BulletHitInfo Info(string source, string zone) => new BulletHitInfo { Source = source, Zone = zone, Damage = 10, Velocity = new Vec3(0f, 0f, -240f) };

        [Theory]
        [InlineData("police_rifle_crash")]
        [InlineData("police_mg")]
        [InlineData("gunship_armor")]
        public void HitsMatchGodot(string id)
        {
            var v = Vectors.Heli(id);
            var env = new FakeHeliEnv();
            var h = Make(v.GetProperty("kind").GetString(), new Vec3(0f, 30f, -20f), env);
            Assert.Equal(v.GetProperty("rotor_r").GetDouble(), h.Spec.RotorRadius, 6);
            Assert.Equal(v.GetProperty("max_health").GetDouble(), double.IsInfinity(h.MaxHealth) ? -1.0 : h.MaxHealth, 6);
            Assert.Equal(v.GetProperty("invulnerable").GetBoolean(), h.Invulnerable);
            int damaged = 0, destroyed = 0, messages = 0;
            h.Damaged += (_, __) => damaged++;
            h.Destroyed += _ => destroyed++;
            h.Message += (_, __) => messages++;
            int tick = 0;
            foreach (var s in v.GetProperty("steps").EnumerateArray())
            {
                // the vectors omit pauses between hits, but sim_time reveals them
                int want = (int)Math.Round(s.GetProperty("sim_time").GetDouble() / Vectors.Dt);
                while (tick < want) { h.Step(Vectors.Dt); tick++; }
                var info = Info(s.GetProperty("source").GetString(), s.GetProperty("zone").GetString());
                bool ret = h.OnBullet(info);
                h.Bank = 0.0; h.YawRate = 0.0; h.SpinRate = 0.0;   // the vectors exclude random roll and yaw
                Assert.Equal(s.GetProperty("returns").GetBoolean(), ret);
                Assert.Equal(s.GetProperty("is_target").GetBoolean(), info.IsTarget);
                Assert.Equal(s.GetProperty("health").GetDouble(), double.IsInfinity(h.Health) ? -1.0 : h.Health, 6);
                Assert.Equal(s.GetProperty("stage").GetInt32(), h.Stage);
                Assert.Equal(s.GetProperty("alive").GetBoolean(), h.Alive);
                Assert.Equal(s.GetProperty("mode").GetString(), h.ModeName);
                Assert.Equal(s.GetProperty("damaged").GetInt32(), damaged);
                Assert.Equal(s.GetProperty("destroyed").GetInt32(), destroyed);
                Assert.Equal(s.GetProperty("armor_msg_t").GetDouble(), h.ArmorMsgT, 6);
                Assert.Equal(s.GetProperty("sim_time").GetDouble(), h.SimTime, 6);
            }
            if (!v.TryGetProperty("crash", out var crash)) return;
            int stride = crash.GetProperty("stride").GetInt32();
            int ticks = crash.GetProperty("ticks").GetInt32();
            var rows = crash.GetProperty("rows").EnumerateArray().ToList();
            var modes = crash.GetProperty("modes").EnumerateArray().Select(m => m.GetString()).ToList();
            int crashedAt = -1, ri = 0, t0 = tick;
            h.Crashed += _ => crashedAt = tick - t0;
            for (int i = 0; i < ticks; i++)
            {
                h.Step(Vectors.Dt); tick++;
                if (h.Mode == HeliMode.Wreck) break;
                if ((i + 1) % stride == 0)
                {
                    Assert.Equal(modes[ri], h.ModeName);
                    CheckRow($"{id}/crash tick {i + 1}", Row(h), rows[ri]);
                    ri++;
                }
            }
            Assert.Equal(rows.Count, ri);
            // Crashed fired inside Step before the counter increment, as in the vector
            Assert.Equal(crash.GetProperty("crashed_tick").GetInt32(), crashedAt);
            Assert.Equal(v.GetProperty("final_y").GetDouble(), h.Position.Y, 6);
        }
    }
}
