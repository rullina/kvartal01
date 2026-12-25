using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Kvartal.Contracts;

namespace Kvartal.Actors.AI.Tests
{
    /// <summary>
    /// Godot golden comparison. tools/unity-ai/godot/export_trace.gd exports golden/ai_trace.json from the real
    /// police_ai.gd and crowd.gd, replacing only the RNG, fighter spawning, sight ray, timers and audio.
    /// Run the same scenarios in C# with the same xorshift32 generator. Compare positions (0.01 m tolerance),
    /// states, shots and counters at each snapshot.
    /// </summary>
    public static class GoldenTests
    {
        const double Dt = 1.0 / 60.0;
        const double Tol = 0.01;

        sealed class Cmp
        {
            readonly TestContext t;
            readonly string scenario;
            public int Reported;
            public Cmp(TestContext t, string scenario) { this.t = t; this.scenario = scenario; }

            public void Num(int frame, string field, double actual, JsonElement golden)
            {
                if (golden.ValueKind == JsonValueKind.Null) { Fail(frame, field, "null reference"); return; }
                double e = golden.GetDouble();
                if (Math.Abs(actual - e) > Tol) Fail(frame, field, actual.ToString("R") + " vs " + e.ToString("R"));
            }

            public void Bool(int frame, string field, bool actual, JsonElement golden)
            {
                if (golden.GetBoolean() != actual) Fail(frame, field, actual + " vs " + golden.GetBoolean());
            }

            public void Str(int frame, string field, string actual, JsonElement golden)
            {
                if (golden.GetString() != actual) Fail(frame, field, actual + " vs " + golden.GetString());
            }

            void Fail(int frame, string field, string what)
            {
                // Print only the first mismatches per scenario. Later ones follow from the first.
                if (Reported++ < 3) t.Check(false, "golden " + scenario + " frame " + frame + " " + field + ": " + what);
                else t.Failures++;
            }
        }

        public static void Run(TestContext t, string[] args)
        {
            string path = Path.Combine(AppContext.BaseDirectory, "golden", "ai_trace.json");
            if (!File.Exists(path)) path = Path.Combine("golden", "ai_trace.json");
            if (!File.Exists(path)) { t.Check(false, "missing golden/ai_trace.json"); return; }
            using (var doc = JsonDocument.Parse(File.ReadAllText(path)))
            {
                PoliceCover(t, doc.RootElement.GetProperty("police_cover"));
                PoliceWave(t, doc.RootElement.GetProperty("police_wave"));
                CrowdScenario(t, doc.RootElement.GetProperty("crowd"));
            }
        }

        static string StateName(PoliceAI.UnitState s)
        {
            switch (s)
            {
                case PoliceAI.UnitState.Moving: return "moving";
                case PoliceAI.UnitState.Cover: return "cover";
                default: return "peek";
            }
        }

        static void CompareUnits(Cmp c, int f, List<FakePolice> actors, JsonElement units)
        {
            for (int i = 0; i < actors.Count; i++)
            {
                var g = units[i];
                var a = actors[i];
                string p = "fighter" + i + ".";
                c.Num(f, p + "x", a.Position.X, g.GetProperty("x"));
                c.Num(f, p + "z", a.Position.Z, g.GetProperty("z"));
                c.Bool(f, p + "goal", a.Goal, g.GetProperty("goal"));
                c.Bool(f, p + "crouch", a.Crouch, g.GetProperty("crouch"));
                c.Bool(f, p + "hold", a.AimHold, g.GetProperty("hold"));
                c.Bool(f, p + "aim", a.AimNode != null, g.GetProperty("aim"));
                c.Num(f, p + "shots", a.Shots, g.GetProperty("shots"));
            }
        }

        static void PoliceCover(TestContext t, JsonElement scenario)
        {
            var rng = new XorShiftRandom(20260101u);
            var player = new FakeTarget { Pos = Vec3.Zero };
            var spawner = new FakePoliceSpawner(rng);
            var los = new FakeLos();
            var ai = new PoliceAI(rng, los, spawner) { FindPlayer = () => player };
            var covers = new List<FakeCover>
            {
                new FakeCover(6, 0, 4), new FakeCover(-7, 0, 6), new FakeCover(10, 0, -5), new FakeCover(-3, 0, 12), new FakeCover(14, 0, 9),
            };
            covers[1].R = 1.2f;
            ai.Setup(covers);
            var actors = new List<FakePolice>();
            foreach (var a in ai.Deploy("police", new[] { new Vec3(-30, 0, -20), new Vec3(-28, 0, -18) }, new[] { new Vec3(10, 0, 10) })) actors.Add((FakePolice)a);
            foreach (var a in ai.Deploy("swat", new[] { new Vec3(30, 0, 25) })) actors.Add((FakePolice)a);
            var cmp = new Cmp(t, "police_cover");
            int idx = 0;
            var frames = scenario.GetProperty("frames");
            for (int f = 1; f <= 2400; f++)
            {
                if (f == 700) covers[1].Valid = false;
                if (f == 1000) actors[0].State = "down";
                if (f == 1060) actors[0].State = "rising";
                if (f == 1100) { actors[0].State = "idle"; actors[0].RaiseGotUp(); }
                if (f == 1500) los.Clear = false;
                if (f == 1800) los.Clear = true;
                if (f == 2000) actors[2].IsAlive = false;
                ai.Step(Dt);
                foreach (var a in actors) a.Step(Dt);
                if (f % 20 != 0) continue;
                var g = frames[idx++];
                cmp.Num(f, "n_units", ai.Units.Count, g.GetProperty("n_units"));
                var states = g.GetProperty("states");
                for (int i = 0; i < ai.Units.Count && i < states.GetArrayLength(); i++)
                    cmp.Str(f, "state" + i, StateName(ai.Units[i].State), states[i]);
                CompareUnits(cmp, f, actors, g.GetProperty("units"));
            }
            t.Check(idx == frames.GetArrayLength(), "police_cover: snapshot count " + idx + " vs " + frames.GetArrayLength());
            t.Check(cmp.Reported == 0, "police_cover: mismatches " + cmp.Reported);
        }

        static void PoliceWave(TestContext t, JsonElement scenario)
        {
            var rng = new XorShiftRandom(777u);
            var player = new FakeTarget { Pos = Vec3.Zero };
            var map = new FakeMap();
            map.Markers["PoliceEntry"] = new Vec3(40, 0, -30);
            map.Markers["SwatEntry"] = new Vec3(-40, 0, 30);
            for (int i = 0; i < 4; i++)
            {
                map.Markers["PoliceStop" + (i + 1)] = new Vec3(12 + i * 3, 0, -8 + i * 4);
                map.Markers["SwatStop" + (i + 1)] = new Vec3(-12 - i * 3, 0, 8 - i * 4);
            }
            var covers = new List<ICover>();
            for (int i = 0; i < 6; i++) covers.Add(new FakeCover(-15 + i * 6, 0, -10 + (i % 3) * 8));
            var spawner = new FakePoliceSpawner(rng);
            var ai = new PoliceAI(rng, new FakeLos(), spawner, map) { FindPlayer = () => player };
            ai.Setup(covers);
            var all = new List<FakePolice>();
            var cmp = new Cmp(t, "police_wave");
            int idx = 0;
            var frames = scenario.GetProperty("frames");
            for (int f = 1; f <= 1200; f++)
            {
                if (f == 1) foreach (var a in ai.StartWave(1)) all.Add((FakePolice)a);
                if (f == 601) foreach (var a in ai.StartWave(2)) all.Add((FakePolice)a);
                ai.Step(Dt);
                foreach (var a in all) a.Step(Dt);
                if (f % 60 != 0 && f != 1) continue;
                var g = frames[idx++];
                int cov = 0;
                foreach (var u in ai.Units) if (u.State == PoliceAI.UnitState.Cover) cov++;
                cmp.Num(f, "in_cover", cov, g.GetProperty("in_cover"));
                cmp.Num(f, "fighter count", all.Count, JsonDocument.Parse(g.GetProperty("units").GetArrayLength().ToString()).RootElement);
                CompareUnits(cmp, f, all, g.GetProperty("units"));
            }
            t.Check(idx == frames.GetArrayLength(), "police_wave: snapshot count");
            t.Check(cmp.Reported == 0, "police_wave: mismatches " + cmp.Reported);
        }

        static void CrowdScenario(TestContext t, JsonElement scenario)
        {
            var rng = new XorShiftRandom(4242u);
            var map = new FakeMap();
            map.Markers["CrowdCenter"] = new Vec3(100, 0, 100);
            map.Markers["Breach"] = new Vec3(100, 0, 130);
            map.Markers["BackDoor"] = new Vec3(80, 0, 95);
            var spawner = new FakeCivilianSpawner(rng);
            var crowd = new Crowd(rng, spawner) { CreateBed = () => new FakeBed() };
            int escaped = 0, panics = 0;
            crowd.Escaped += a => escaped++;
            crowd.PanicStarted += () => panics++;
            crowd.Setup(map, 24, 12);
            var first = crowd.People.ToArray();
            var cmp = new Cmp(t, "crowd");
            int idx = 0;
            var frames = scenario.GetProperty("frames");
            for (int f = 1; f <= 3000; f++)
            {
                if (f == 30) crowd.StartPanic(new Vec3(95, 0, 70));
                if (f == 400) crowd.OpenBreach();
                if (f == 250) ((FakeCivilian)first[3]).IsAlive = false;
                if (f == 200) ((FakeCivilian)first[5]).State = "down";
                crowd.Step(Dt);
                foreach (var a in crowd.People.ToArray()) ((FakeCivilian)a).Step(Dt);
                if (f % 60 != 0 && f != 1) continue;
                var g = frames[idx++];
                double sx = 0, sz = 0;
                int fl = 0;
                foreach (var a in crowd.People)
                {
                    sx += a.Position.X; sz += a.Position.Z;
                    if (a.Fleeing) fl++;
                }
                cmp.Num(f, "people", crowd.People.Count, g.GetProperty("people"));
                cmp.Num(f, "fleeing", fl, g.GetProperty("fleeing"));
                cmp.Bool(f, "panicking", crowd.Panicking, g.GetProperty("panicking"));
                cmp.Num(f, "runners_left", crowd.RunnersLeft, g.GetProperty("runners_left"));
                cmp.Num(f, "escaped", escaped, g.GetProperty("escaped"));
                cmp.Num(f, "panics", panics, g.GetProperty("panics"));
                cmp.Num(f, "bed_db", crowd.BedDb, g.GetProperty("bed_db"));
                // Allow more rounding error when summing floats across dozens of people.
                if (Math.Abs(sx - g.GetProperty("sum_x").GetDouble()) > 0.5 || Math.Abs(sz - g.GetProperty("sum_z").GetDouble()) > 0.5)
                    cmp.Num(f, "sum", sx, g.GetProperty("sum_x"));
                var head = g.GetProperty("head");
                for (int i = 0; i < 3; i++)
                {
                    bool gone = head[i].ValueKind == JsonValueKind.Null;
                    var a = (FakeCivilian)first[i];
                    cmp.Bool(f, "head" + i + " removed", !a.IsValid, JsonDocument.Parse(gone ? "true" : "false").RootElement);
                    if (!gone && a.IsValid)
                    {
                        cmp.Num(f, "head" + i + ".x", a.Position.X, head[i].GetProperty("x"));
                        cmp.Num(f, "head" + i + ".z", a.Position.Z, head[i].GetProperty("z"));
                    }
                }
            }
            t.Check(idx == frames.GetArrayLength(), "crowd: snapshot count");
            t.Check(cmp.Reported == 0, "crowd: mismatches " + cmp.Reported);
        }
    }
}
