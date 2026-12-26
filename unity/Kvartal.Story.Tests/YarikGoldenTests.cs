using Kvartal.Contracts;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Kvartal.Story;
using Kvartal.Story.Yarik;
using Xunit;

namespace Kvartal.Story.Tests
{
    /// <summary>
    /// Compare against Godot. tests/yarik_trace.tscn captures tests/golden/yarik_golden.json in the actual school
    /// using yarik_leader.gd, yarik_actions.gd and hatch.gd. Yarik, the player, pistol, glass and targets are stubs.
    /// The floor is a slab at second-floor height. Routes, window stops and running traces match the original.
    /// </summary>
    public class YarikGoldenTests
    {
        const float Eps = 1e-4f;
        static readonly JsonElement Golden = Load();

        static JsonElement Load()
        {
            var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            for (int i = 0; i < 12 && dir != null; i++, dir = dir.Parent)
            {
                string probe = Path.Combine(dir.FullName, "tests", "golden", "yarik_golden.json");
                if (File.Exists(probe)) return JsonDocument.Parse(File.ReadAllText(probe)).RootElement.Clone();
            }
            throw new FileNotFoundException("tests/golden/yarik_golden.json (capture with godot --headless --fixed-fps 60 res://tests/yarik_trace.tscn)");
        }

        static float F(JsonElement e) => (float)e.GetDouble();
        static Vec3 V(JsonElement e) => new Vec3(F(e[0]), F(e[1]), F(e[2]));
        static void Near(Vec3 expected, Vec3 actual, float eps, string what) =>
            Assert.True(Math.Abs(expected.X - actual.X) <= eps && Math.Abs(expected.Y - actual.Y) <= eps && Math.Abs(expected.Z - actual.Z) <= eps,
                what + ": expected " + expected + ", got " + actual);

        [Fact]
        public void Carry_transform_matches_godot()
        {
            foreach (var (key, grip) in new[] { ("carry_default", (Vec3?)null), ("carry_grip", new Vec3(0.1f, -0.05f, -0.4f)) })
            {
                var want = Golden.GetProperty(key).EnumerateArray().Select(F).ToArray();
                var got = YarikActions.CarryTransform(grip);
                Assert.Equal(12, got.Length);
                for (int i = 0; i < 12; i++) Assert.True(Math.Abs(want[i] - got[i]) < 1e-5f, key + "[" + i + "]: " + want[i] + " != " + got[i]);
            }
        }

        [Fact]
        public void Lid_cover_point_and_roof_formula_match_godot()
        {
            var h = Golden.GetProperty("hatch");
            var hatch = new FakeHatch { LidPivotPosition = V(h.GetProperty("lid_pivot")) };
            // roof_height from Godot's hatch.gd
            foreach (var row in h.GetProperty("roof").EnumerateArray())
            {
                float x = F(row[0]), z = F(row[1]);
                float got = Roof(x, z);
                if (row[2].ValueKind == JsonValueKind.Null) Assert.True(float.IsNegativeInfinity(got));
                else Assert.True(Math.Abs(F(row[2]) - got) < 1e-4f, "roof " + x + "," + z);
            }
            var shield = new RoofHatch(hatch);
            Near(V(h.GetProperty("lid_cover")), YarikActions.LidCoverPoint(shield), 1e-4f, "lid_cover_point");
        }

        static float Roof(float x, float z)
        {
            const float a = 5.52f, b = 7.02f, k = 4.6368f;
            float u = a - Math.Abs(x + 23.0f), v = b - Math.Abs(z + 4.5f);
            if (u < 0 || v < 0) return float.NegativeInfinity;
            return 8.5f + 1.64f * Math.Max(0f, Math.Min(u / a, v / k));
        }

        sealed class RoofHatch : IHatch
        {
            readonly FakeHatch _h;
            public RoofHatch(FakeHatch h) { _h = h; }
            public bool IsOpen => _h.IsOpen;
            public Vec3 Center => _h.Center;
            public Vec3 TopPoint => _h.TopPoint;
            public Vec3 LidPivotPosition => _h.LidPivotPosition;
            public IReadOnlyList<Vec3> DescendPath => _h.DescendPath;
            public float RoofHeight(float x, float z) => Roof(x, z);
            public void Open(float s) { _h.Open(s); }
            public void InstallLid() { _h.InstallLid(); }
        }

        static List<WindowInfo> Windows()
        {
            var list = new List<WindowInfo>();
            foreach (var w in Golden.GetProperty("windows").EnumerateArray())
                list.Add(new WindowInfo
                {
                    Pos = V(w.GetProperty("pos")), Out = V(w.GetProperty("out")),
                    SizeX = F(w.GetProperty("size")[0]), SizeY = F(w.GetProperty("size")[1]),
                    FloorY = F(w.GetProperty("floor_y")),
                });
            return list;
        }

        static YarikLeader NewLeader(FakeYarik y, FakePlayer p, FakeWorld w, IRandom rng, IYarikGun gun = null, IThreatSource th = null) =>
            new YarikLeader(y, p, w, rng, gun, th);

        [Fact]
        public void Routes_samples_tangents_and_window_stops_match_godot()
        {
            float f2 = F(Golden.GetProperty("f2"));
            Vec3 hb = V(Golden.GetProperty("hatch_bottom"));
            var windows = Windows();
            foreach (var r in Golden.GetProperty("routes").EnumerateArray())
            {
                float toX = F(r.GetProperty("to_x"));
                var leader = NewLeader(new FakeYarik(), new FakePlayer(), new FakeWorld(), new FakeRandom());
                var route = YarikLeader.CorridorPath(f2, hb, toX);
                var pts = r.GetProperty("points").EnumerateArray().Select(V).ToList();
                Assert.Equal(pts.Count, route.Count);
                for (int i = 0; i < pts.Count; i++) Near(pts[i], route[i], Eps, "route " + toX + " point " + i);
                leader.SetPath(route);
                Assert.True(Math.Abs(F(r.GetProperty("length")) - leader.Length) < 1e-3f, "length " + toX);
                foreach (var s in r.GetProperty("samples").EnumerateArray()) Near(V(s[1]), leader.Sample(F(s[0])), 1e-3f, "sample " + F(s[0]));
                foreach (var s in r.GetProperty("tangents").EnumerateArray()) Near(V(s[1]), leader.Tangent(F(s[0])), 1e-3f, "tangent " + F(s[0]));
                int n = leader.FindWindows(windows);
                var stops = r.GetProperty("stops").EnumerateArray().ToList();
                Assert.Equal(stops.Count, n);
                for (int i = 0; i < n; i++)
                {
                    Assert.True(Math.Abs(F(stops[i].GetProperty("s")) - leader.Stops[i].S) < 1e-3f, "stop s " + i);
                    Near(V(stops[i].GetProperty("pos")), leader.Stops[i].Pos, Eps, "stop pos " + i);
                    Near(V(stops[i].GetProperty("out")), leader.Stops[i].Out, Eps, "stop out " + i);
                }
            }
        }

        /// <summary>The player in tests/yarik_trace.gd stands still for 6 s, then follows the route at 4.5 m/s without overtaking Yarik.</summary>
        sealed class ScriptedPlayer
        {
            readonly FakePlayer _p; readonly YarikLeader _l;
            int _n; double _ps;
            public ScriptedPlayer(FakePlayer p, YarikLeader l) { _p = p; _l = l; }
            public void Tick()
            {
                _n++;
                if (_n / 60.0 < 6.0) return;
                if (_ps + 4.5 / 60.0 < _l.S - 2.0 || _l.State == LeaderState.Done)
                    _ps = Math.Min(_ps + 4.5 / 60.0, _l.Length);
                Vec3 pp = _l.Sample(_ps);
                _p.Position = new Vec3(pp.X, pp.Y + 0.05f, pp.Z);
            }
        }

        sealed class Run
        {
            public readonly List<(int n, string state, double s, double ps, Vec3 pos, float ext, float crouch, float yaw, double lat)> Rows = new List<(int, string, double, double, Vec3, float, float, float, double)>();
            public readonly List<string> Events = new List<string>();
            public readonly List<int> SayStepsList = new List<int>();
            public int Steps; public FakeYarik Yarik; public List<FakeGlass> Glass = new List<FakeGlass>();
        }

        Run Simulate(string variant)
        {
            float f2 = F(Golden.GetProperty("f2"));
            Vec3 hb = V(Golden.GetProperty("hatch_bottom"));
            var y = new FakeYarik(); var player = new FakePlayer(); var world = new FakeWorld { Floor = f2 };
            var gun = new FakeGun();
            var threats = new FakeThreats();
            if (variant == "windows")
                foreach (float x in new[] { -12.0f, -6.0f, -1.0f }) threats.All.Add(new FakeThreat { Position = new Vec3(x, 0.2f, -8.0f) });
            var leader = new YarikLeader(y, player, world, new FakeRandom(0.5f), gun, threats);
            var route = YarikLeader.CorridorPath(f2, hb, 18.0f);
            leader.SetPath(route);
            y.Position = route[0];
            player.Position = route[0] + new Vec3(0, 0.05f, 0);
            leader.WindowChance = variant == "windows" ? 1.0f : 0.0f;
            leader.WindowTimeMin = 3.0f; leader.WindowTimeMax = 3.0f;
            var windows = Windows();
            var glass = new List<FakeGlass>();
            foreach (var w in windows) { var g = new FakeGlass { Clock = y }; w.Glass = g; glass.Add(g); }
            leader.FindWindows(windows);
            var pl = new ScriptedPlayer(player, leader);
            var run = new Run { Yarik = y, Glass = glass };
            int n = 0;
            leader.WaitingForPlayer += () => run.Events.Add("waiting@" + n);
            leader.StoppedAtWindow += st => run.Events.Add("window@" + n + ":" + leader.Stops.IndexOf(st));
            leader.Waypoint += k => run.Events.Add("waypoint@" + n + ":" + k);
            leader.Finished += () => run.Events.Add("finished@" + n);
            // state has its own timestamp because the recorder logs it after the leader steps
            string last = "";
            leader.Go();
            int steps = 0;
            while (leader.State != LeaderState.Done && steps < 60 * 70)
            {
                steps++;
                if (variant == "duck" && steps == 900) leader.Duck(1.2f);
                // Godot signals and glass see the recorder one step behind because it runs after the leader
                n = steps - 1;
                y.Step = n;
                leader.Tick(1.0 / 60.0);
                n = steps;
                y.Step = n;
                pl.Tick();
                if (leader.StateName != last) { run.Events.Add("state@" + steps + ":" + leader.StateName); last = leader.StateName; }
                if (n % 6 == 0 || leader.State == LeaderState.Done)
                    run.Rows.Add((n, leader.StateName, leader.S, leader.PlayerS, y.Position, y.ExtSpeed, y.Crouch, y.TargetYaw, leader.Lateral));
            }
            run.Steps = steps;
            return run;
        }

        [Theory]
        [InlineData("windows", 0)]
        [InlineData("duck", 1)]
        public void Leader_trace_matches_godot(string variant, int index)
        {
            var g = Golden.GetProperty("sims")[index];
            Assert.Equal(variant, g.GetProperty("variant").GetString());
            var run = Simulate(variant);
            // event order and step numbers
            var want = new List<string>();
            foreach (var e in g.GetProperty("events").EnumerateArray())
            {
                string kind = e[0].GetString();
                if (kind == "state") want.Add("state@" + e[1].GetInt32() + ":" + e[2].GetString());
                else if (kind == "waypoint") want.Add("waypoint@" + e[1].GetInt32() + ":" + e[2].GetInt32());
                else if (kind == "window") want.Add("window@" + e[1].GetInt32() + ":" + e[2].GetInt32());
                else if (kind == "waiting" || kind == "finished") want.Add(kind + "@" + e[1].GetInt32());
            }
            var got = run.Events.OrderBy(x => x, StringComparer.Ordinal).ToList();
            Assert.Equal(want.OrderBy(x => x, StringComparer.Ordinal).ToList(), got);
            // trace every 6 steps
            var rows = g.GetProperty("rows").EnumerateArray().ToList();
            // Godot may log one extra row after "done" because recording continues until the test stops the loop
            Assert.InRange(rows.Count - run.Rows.Count, 0, 1);
            if (rows.Count > run.Rows.Count) Assert.Equal("done", rows[rows.Count - 1][1].GetString());
            for (int i = 0; i < run.Rows.Count; i++)
            {
                var r = rows[i]; var m = run.Rows[i];
                Assert.Equal(r[0].GetInt32(), m.n);
                Assert.Equal(r[1].GetString(), m.state);
                string at = " (step " + m.n + ")";
                Assert.True(Math.Abs(r[2].GetDouble() - m.s) < 2e-3, "s" + at + ": " + F(r[2]) + " != " + m.s);
                Assert.True(Math.Abs(r[3].GetDouble() - m.ps) < 2e-3, "player_s" + at);
                Near(new Vec3(F(r[4]), F(r[5]), F(r[6])), m.pos, 2e-3f, "position" + at);
                Assert.True(Math.Abs(F(r[7]) - m.ext) < 2e-3f, "ext_speed" + at);
                Assert.True(Math.Abs(F(r[8]) - m.crouch) < 2e-3f, "crouch" + at);
                Assert.True(Math.Abs(r[10].GetDouble() - m.lat) < 2e-3, "lateral" + at);
            }
            Near(V(g.GetProperty("final")), run.Yarik.Position, 2e-3f, "finish");
            // the same windows break at the same steps
            var shattered = g.GetProperty("shattered").EnumerateArray().Select(e => (e[0].GetInt32(), e[1].GetInt32())).ToList();
            var gotShattered = run.Glass.Select((gl, i) => (i, gl.ShatterStep)).Where(t => t.ShatterStep >= 0).ToList();
            Assert.Equal(shattered, gotShattered);
            // “Over here, hurry!” and the other lines must occur on the same steps.
            var wantSays = g.GetProperty("says").EnumerateArray().Select(e => e.GetInt32()).ToList();
            Assert.Equal(wantSays, run.Yarik.Says.Select(s => s.step).ToList());
            Assert.All(run.Yarik.Says, s => Assert.Contains(s.text, YarikLeader.Calls));
        }
    }
}
