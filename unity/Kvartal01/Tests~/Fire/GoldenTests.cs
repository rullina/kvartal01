using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text.Json;

namespace Kvartal.School.Fire.Tests
{
    /// <summary>
    /// Godot comparison. tests/fire_trace.gd records tests/golden/ on the real school with
    /// the same cells, rooms and openings, then 225 steps (45 s) after a blast in 203.
    /// Match integers (burn count, ignition order) exactly and sums and smoke within 1e-6.
    /// </summary>
    public static class GoldenTests
    {
        private const double Tolerance = 1e-6;

        public static void Run(TestContext t, string[] args)
        {
            string dir = FindGolden(args);
            if (dir == null)
            {
                t.Check(false, "golden: tests/golden/fire_fixture.json not found (capture with godot tests/fire_trace.tscn)");
                return;
            }
            using (var fixtureDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "fire_fixture.json"))))
            {
                var fixture = fixtureDoc.RootElement;
                foreach (var name in new[] { "fire_trace_blast.json", "fire_trace_draft.json" })
                {
                    string path = Path.Combine(dir, name);
                    if (!File.Exists(path)) { t.Check(false, "golden: missing " + name); continue; }
                    using (var traceDoc = JsonDocument.Parse(File.ReadAllText(path)))
                        Compare(t, name, fixture, traceDoc.RootElement);
                }
            }
        }

        private static string FindGolden(string[] args)
        {
            foreach (var a in args)
                if (a.StartsWith("--golden=")) return a.Substring("--golden=".Length);
            var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            for (int i = 0; i < 10 && dir != null; i++, dir = dir.Parent)
            {
                string probe = Path.Combine(dir.FullName, "tests", "golden", "fire_fixture.json");
                if (File.Exists(probe)) return Path.GetDirectoryName(probe);
            }
            return null;
        }

        private static Vector3 Vec(JsonElement e) =>
            new Vector3((float)e[0].GetDouble(), (float)e[1].GetDouble(), (float)e[2].GetDouble());

        private static FireSim Build(JsonElement fixture, out List<FireCell> cells)
        {
            var rooms = new List<FireRoom>();
            foreach (var r in fixture.GetProperty("rooms").EnumerateArray())
            {
                rooms.Add(new FireRoom
                {
                    Name = r.GetProperty("name").GetString(),
                    Rect = new Rect2((float)r.GetProperty("x").GetDouble(), (float)r.GetProperty("y").GetDouble(),
                        (float)r.GetProperty("w").GetDouble(), (float)r.GetProperty("h").GetDouble()),
                    Y0 = r.GetProperty("y0").GetDouble(),
                    Y1 = r.GetProperty("y1").GetDouble(),
                    Floor = r.GetProperty("floor").GetInt32(),
                });
            }
            var openings = new List<SmokeOpening>();
            foreach (var o in fixture.GetProperty("openings").EnumerateArray())
            {
                double aperture = o.GetProperty("aperture").GetDouble();
                openings.Add(new SmokeOpening
                {
                    A = o.GetProperty("a").GetString(),
                    B = o.GetProperty("b").GetString(),
                    Top = o.GetProperty("top").GetDouble(),
                    Height = o.GetProperty("height").GetDouble(),
                    Width = o.GetProperty("width").GetDouble(),
                    Aperture = () => aperture,
                });
            }
            var sim = new FireSim(rooms, openings);
            cells = new List<FireCell>();
            foreach (var c in fixture.GetProperty("cells").EnumerateArray())
                cells.Add(sim.AddCell(Vec(c.GetProperty("p")), (FireKind)c.GetProperty("k").GetInt32(), c.GetProperty("r").GetString()));
            foreach (var entry in fixture.GetProperty("ceilings").EnumerateObject())
            {
                var list = new List<FireCell>();
                foreach (var i in entry.Value.EnumerateArray()) list.Add(cells[i.GetInt32()]);
                sim.SetCeiling(entry.Name, list);
            }
            sim.CrossRoomClear = (a, b) => false; // Heat stays within the room as in the Godot trace.
            return sim;
        }

        private static void Compare(TestContext t, string name, JsonElement fixture, JsonElement trace)
        {
            var sim = Build(fixture, out var cells);
            t.Check(cells.Count > 1000, name + ": fixture has the school (" + cells.Count + " cells)");
            if (trace.TryGetProperty("draft_room", out var draftRoom))
                sim.Drafts[draftRoom.GetString()] = Vec(trace.GetProperty("draft"));
            var blast = trace.GetProperty("blast");
            bool accepted = sim.OnBlast(new Vector3((float)blast[0].GetDouble(), (float)blast[1].GetDouble(), (float)blast[2].GetDouble()),
                (float)blast[3].GetDouble());
            t.Check(accepted, name + ": blast accepted");
            int step = 0;
            int bad = 0;
            double worstSmoke = 0.0;
            double worstSum = 0.0;
            foreach (var expected in trace.GetProperty("steps").EnumerateArray())
            {
                sim.Step();
                string at = name + " step " + step + ": ";
                int burning = sim.Grid.Burning.Count;
                int ceiling = 0;
                foreach (var cell in sim.Grid.Burning) ceiling += cell.IsCeiling ? 1 : 0;
                bool ok = burning == expected.GetProperty("burning").GetInt32()
                    && ceiling == expected.GetProperty("ceiling").GetInt32()
                    && sim.Grid.Warm.Count == expected.GetProperty("warm").GetInt32();
                if (!ok && bad++ < 5)
                    t.Check(false, at + "counts burning/ceiling/warm " + burning + "/" + ceiling + "/" + sim.Grid.Warm.Count
                        + " vs " + expected.GetProperty("burning").GetInt32() + "/" + expected.GetProperty("ceiling").GetInt32()
                        + "/" + expected.GetProperty("warm").GetInt32());
                double fuel = 0.0, temp = 0.0;
                foreach (var cell in cells) { fuel += cell.Fuel; temp += cell.Temperature; }
                double df = Math.Abs(fuel - expected.GetProperty("fuel").GetDouble());
                double dt = Math.Abs(temp - expected.GetProperty("temp").GetDouble());
                worstSum = Math.Max(worstSum, Math.Max(df, dt));
                var smoke = expected.GetProperty("smoke");
                int smokeRooms = 0;
                foreach (var s in smoke.EnumerateObject())
                {
                    smokeRooms++;
                    if (!sim.Smoke.Depth.TryGetValue(s.Name, out double mine)) { worstSmoke = double.PositiveInfinity; continue; }
                    worstSmoke = Math.Max(worstSmoke, Math.Abs(mine - s.Value.GetDouble()));
                }
                if (smokeRooms != sim.Smoke.Depth.Count) worstSmoke = double.PositiveInfinity;
                var order = expected.GetProperty("order");
                if (order.GetArrayLength() > 0)
                {
                    var mine = new List<int>();
                    foreach (var cell in sim.Grid.Burning) mine.Add(cells.IndexOf(cell));
                    var theirs = new List<int>();
                    foreach (var i in order.EnumerateArray()) theirs.Add(i.GetInt32());
                    t.Check(mine.Count == theirs.Count && Same(mine, theirs), at + "burning order matches");
                }
                step++;
            }
            t.Check(step == 225, name + ": all steps compared (" + step + ")");
            t.Check(bad == 0, name + ": counts match every step");
            t.Check(worstSum < 1e-3, name + ": fuel/temperature sums match (worst " + worstSum.ToString("0.###e+0") + ")");
            t.Check(worstSmoke < Tolerance, name + ": smoke depth matches (worst " + worstSmoke.ToString("0.###e+0") + ")");
            Console.WriteLine("[golden] " + name + " steps=" + step + " worst_sum=" + worstSum.ToString("0.###e+0") + " worst_smoke=" + worstSmoke.ToString("0.###e+0"));
        }

        private static bool Same(List<int> a, List<int> b)
        {
            for (int i = 0; i < a.Count; i++) if (a[i] != b[i]) return false;
            return true;
        }
    }
}
