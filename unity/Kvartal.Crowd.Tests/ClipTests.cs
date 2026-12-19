using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Kvartal.SoundDsp;
using Kvartal.Contracts;
using Xunit;

namespace Kvartal.Crowd.Tests
{
    public class ClipTests
    {
        [Fact]
        public void ClipTableMatchesGodotLibraries()
        {
            int count = 0;
            foreach (string lib in new[] { "rb", "cb" })
            {
                foreach (var c in V.Clips.GetProperty("libs").GetProperty(lib).GetProperty("clips").EnumerateArray())
                {
                    string name = c.GetProperty("name").GetString();
                    ClipInfo info = ClipSelector.Find(lib + "/" + name);
                    Assert.NotNull(info);
                    Assert.Equal(lib + "_" + name, info.UnityName);
                    Assert.Equal(c.GetProperty("length").GetDouble(), info.Length);
                    Assert.Equal(c.GetProperty("loop").GetInt32(), info.Loop);
                    var meta = c.GetProperty("meta");
                    double speed = meta.TryGetProperty("speed", out var sp) ? sp.GetDouble() : 0.0;
                    Assert.Equal(speed, info.Speed);
                    if (meta.TryGetProperty("fall", out var fall))
                    {
                        Assert.Equal(fall[0].GetDouble(), info.FallX);
                        Assert.Equal(fall[1].GetDouble(), info.FallY);
                    }
                    count++;
                }
            }
            Assert.Equal(57, count);
            Assert.Equal(count, ClipTable.All.Length);
            Assert.Equal(count, ClipTable.All.Select(c => c.UnityName).Distinct().Count());
        }

        static ActorMotion Motion(string variant, string kind, bool combatWeapon)
        {
            return new ActorMotion { Variant = variant, Kind = kind, HasWeapon = combatWeapon };
        }

        [Fact]
        public void IdleClipsMatchGodot()
        {
            int n = 0;
            foreach (var v in V.Clips.GetProperty("idle").EnumerateObject())
            {
                string kind = V.Clips.GetProperty("locomotion").GetProperty(v.Name).GetProperty("kind").GetString();
                foreach (bool flee in new[] { false, true })
                {
                    var m = Motion(v.Name, kind, kind != "civilian");
                    m.Fleeing = flee;
                    Assert.Equal(v.Value.GetProperty(flee ? "flee" : "calm").GetString(), ClipSelector.Idle(m));
                    n++;
                }
            }
            Assert.Equal(42, n);
            // «оглядывается» достаётся и чётным, и нечётным хэшам имени
            var looks = V.Clips.GetProperty("idle").EnumerateObject().Where(v => v.Value.GetProperty("calm").GetString() == "rb/m_idle_look_around_01").Count();
            Assert.True(looks > 0 && looks < 11);
        }

        static readonly string[] States = { "idle", "move", "rising" };
        static readonly double[] Speeds = { 0.0, 0.2, 0.25, 0.5, 1.0, 2.0, 2.39, 2.4, 3.0, 4.39, 4.4, 5.0, 6.5 };

        [Fact]
        public void LocomotionMatchesGodotOnEveryActor()
        {
            string[] names = V.Clips.GetProperty("names").EnumerateArray().Select(e => e.GetString()).ToArray();
            int cells = 0, models = 0;
            foreach (var loco in V.Clips.GetProperty("locomotion").EnumerateObject())
            {
                bool full = loco.Value.GetProperty("full").GetBoolean();
                string kind = loco.Value.GetProperty("kind").GetString();
                string grid = loco.Value.GetProperty("cells").GetString();
                var rates = new Dictionary<string, double>();
                foreach (var r in loco.Value.GetProperty("rates").EnumerateObject())
                    rates[r.Name] = r.Value.GetDouble();
                double[] shots = full ? new[] { 0.0, 0.2 } : new[] { 0.0 };
                double[] rises = full ? new[] { 0.3, 0.9 } : new[] { 0.9 };
                double[] reacts = full ? new[] { 0.0, 0.5 } : new[] { 0.0 };
                int i = 0;
                var m = Motion(loco.Name, kind, kind != "civilian");
                m.ReactAnim = "cb/hit_chest";
                foreach (bool kneel in new[] { false, true })
                foreach (string st in States)
                foreach (bool flee in new[] { false, true })
                foreach (bool crouch in new[] { false, true })
                foreach (bool cover in new[] { false, true })
                foreach (double aim in new[] { 0.0, 1.0 })
                foreach (double sp in Speeds)
                foreach (double shot in shots)
                foreach (double rise in rises)
                foreach (double react in reacts)
                {
                    m.KneelPref = kneel; m.State = st; m.Fleeing = flee; m.CrouchWanted = crouch; m.Cover = cover;
                    m.AimWeight = aim; m.HorizontalSpeed = (double)(float)sp; m.ShotT = shot; m.RiseT = rise; m.ReactT = react;
                    ClipChoice c = ClipSelector.Choose(m);
                    string want = names["abcdefghijklmnopqrstuvwxyz".IndexOf(grid[i])];
                    Assert.True(want == c.Clip, loco.Name + " ячейка " + i + " (" + st + " flee=" + flee + " crouch=" + crouch + " cover=" + cover + " aim=" + aim + " v=" + sp + "): Godot " + want + ", C# " + c.Clip);
                    if (st != "rising" && react == 0.0 && shot == 0.0)
                    {
                        string key = want + "@" + sp.ToString("0.0###", CultureInfo.InvariantCulture);
                        double wantRate;
                        if (rates.TryGetValue(key, out wantRate) && !kneel)
                            V.Near(wantRate, c.Rate, loco.Name + " темп " + key, 1e-6);
                    }
                    i++;
                    cells++;
                }
                Assert.Equal(grid.Length, i);
                models++;
            }
            Assert.Equal(21, models);
            Assert.True(cells > 30000, "ячеек: " + cells);
        }

        [Fact]
        public void BodyPickMatchesGodot()
        {
            var bp = V.Clips.GetProperty("body_pick");
            double[] speeds = bp.GetProperty("speeds").EnumerateArray().Select(e => e.GetDouble()).ToArray();
            var cells = bp.GetProperty("cells");
            int i = 0;
            foreach (string cur in new[] { "", "run_forward" })
            foreach (double crouch in new[] { 0.0, 0.6 })
            foreach (double prone in new[] { 0.0, 0.6 })
            foreach (bool onFloor in new[] { true, false })
            foreach (double sp in speeds)
            for (int deg = 0; deg < 360; deg += 15)
            {
                double rad = deg * Math.PI / 180.0;
                var v = GdMath.Vec(Math.Sin(rad) * sp, 0.0, -Math.Cos(rad) * sp);
                ClipChoice c = ClipSelector.BodyPick(v, crouch, prone, onFloor, cur);
                Assert.True(cells[i][0].GetString() == c.Clip, "тело " + i + " (" + deg + "°, v=" + sp + "): Godot " + cells[i][0].GetString() + ", C# " + c.Clip);
                V.Near(cells[i][1].GetDouble(), c.Rate, "темп тела " + i, 1e-6);
                i++;
            }
            Assert.Equal(cells.GetArrayLength(), i);
        }

        /// <summary>Глобальный randf() GDScript: одно 32-битное число PCG, делённое на 2^32−1 (это не RandomPCG::randf из SoundDsp).</summary>
        static float GdRandf(GodotRandom rng) { return (float)(rng.Next() / 4294967295.0); }

        [Fact]
        public void DeathAndReactMatchGodot()
        {
            int n = 0;
            foreach (var d in V.Clips.GetProperty("deaths").EnumerateArray())
            {
                var rng = new GodotRandom((ulong)d[0].GetInt64());
                double yawTo;
                string clip = ClipSelector.PickDeath(d[1].GetDouble(), d[2][0].GetDouble(), d[2][2].GetDouble(), () => GdRandf(rng), out yawTo);
                Assert.Equal(d[3].GetString(), clip);
                V.Near(d[4].GetDouble(), yawTo, "поворот к падению", 1e-5);
                n++;
            }
            Assert.Equal(32, n);
            var seen = V.Clips.GetProperty("deaths").EnumerateArray().Select(d => d[3].GetString()).Distinct().Count();
            Assert.True(seen >= 3, "клипы смерти разнообразны");
            foreach (var r in V.Clips.GetProperty("react").EnumerateArray())
            {
                var rng = new GodotRandom((ulong)r[1].GetInt64());
                Assert.Equal(r[2].GetString(), ClipSelector.ReactClip(r[0].GetString(), () => GdRandf(rng)));
            }
        }

        [Fact]
        public void CrowdClipsExistAndFollowGender()
        {
            foreach (string v in AudienceData.Variants)
                foreach (string tail in V.Clips.GetProperty("crowd_clips").EnumerateArray().Select(e => e.GetString()))
                {
                    string clip = ClipSelector.Crowd(v, tail);
                    Assert.NotNull(ClipSelector.Find(clip));
                    Assert.Equal(AudienceData.IsFemale(v), clip.Contains("/f_"));
                }
        }
    }
}
