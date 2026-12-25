using System;
using System.Collections.Generic;
using Kvartal.Contracts;

namespace Kvartal.Actors.AI.Tests
{
    public static class CrowdTests
    {
        const double Dt = 1.0 / 60.0;

        sealed class CountingRandom : IRandom
        {
            readonly IRandom inner;
            public int Draws;
            public CountingRandom(IRandom inner) { this.inner = inner; }
            public double Randf() { Draws++; return inner.Randf(); }
        }

        static FakeMap Map()
        {
            var m = new FakeMap();
            m.Markers["CrowdCenter"] = new Vec3(100, 0, 100);
            m.Markers["Breach"] = new Vec3(100, 0, 130);
            m.Markers["BackDoor"] = new Vec3(80, 0, 95);
            return m;
        }

        static Crowd Make(IRandom rng, out FakeCivilianSpawner sp, FakeBed bed = null)
        {
            sp = new FakeCivilianSpawner(rng);
            var c = new Crowd(rng, sp);
            if (bed != null) c.CreateBed = () => bed;
            return c;
        }

        public static void Run(TestContext t)
        {
            Placement(t);
            PanicAndRunners(t);
            BreachFlow(t);
            Shots(t);
            Bed(t);
            LaneDraws(t);
        }

        static void Placement(TestContext t)
        {
            var rng = new XorShiftRandom(5);
            var c = Make(rng, out var sp);
            c.Setup(Map(), 24, 12);
            t.Check(c.People.Count == 24 && sp.Made.Count == 24, "24 civilians");
            t.Check(c.RunnersLeft == 12 && c.HasBreach && c.HasDoor, "12 runners, breach and back door found");
            bool ok = true;
            foreach (var a in sp.Made)
            {
                float dx = a.Position.X - 100f, dz = (a.Position.Z - 100f) / 0.7f;
                double r = Math.Sqrt(dx * dx + dz * dz);
                if (r < 1.49 || r > 8.01 || Math.Abs(a.Position.Y - 0.05f) > 1e-5) ok = false;
            }
            t.Check(ok, "everyone stands 1.5–8 m from the center (1:0.7 ellipse), height 0.05");
            // Without markers, the center defaults to the origin and there is no breach or door.
            var c2 = Make(new XorShiftRandom(5), out _);
            c2.Setup(null, 3, 1);
            t.Check(!c2.HasBreach && !c2.HasDoor && c2.Center.Equals(Vec3.Zero), "no markers, center (0,0,0), no breach or door");
        }

        static void PanicAndRunners(TestContext t)
        {
            var rng = new XorShiftRandom(11);
            var c = Make(rng, out var sp, new FakeBed());
            c.Setup(Map(), 10, 3);
            int panics = 0;
            c.PanicStarted += () => panics++;
            c.Step(Dt);
            t.Check(!c.Panicking && sp.Made.Count == 10, "nothing happens before panic");
            c.StartPanic(new Vec3(95, 0, 70));
            c.StartPanic(new Vec3(0, 0, 0)); // Repeated panic calls do not restart anything.
            t.Check(panics == 1 && c.Panicking, "panic starts once");
            foreach (var a in sp.Made) t.Check(a.Flee, "everyone flees");
            t.Check(c.NextRunner == 0.8, "first runner after 0.8 s");
            // Nobody runs immediately. All start within 1.2 s.
            int goalsNow = 0;
            foreach (var a in sp.Made) if (a.HasGoal) goalsNow++;
            t.Check(goalsNow == 0, "each person waits 0.15–1.2 s before fleeing");
            for (int i = 0; i < 80; i++) c.Step(Dt); // 1.33 s
            int goals = 0;
            for (int i = 0; i < 10; i++) if (sp.Made[i].HasGoal && sp.Made[i].PanicCalls > 0) goals++;
            t.Check(goals == 10, "all 10 flee after 1.2 s (" + goals + ")");
            // Three runners leave through the back door at 1.1–2.6 s intervals.
            var times = new List<double>();
            double now = 1.33;
            const int before = 10; // The first runner spawned at 0.8 s, before this sample.
            t.Check(sp.Made.Count == 11 && c.RunnersLeft == 2, "first runner left at 0.8 s");
            for (int i = 0; i < 60 * 12; i++)
            {
                int n = sp.Made.Count;
                c.Step(Dt);
                now += Dt;
                if (sp.Made.Count > n) times.Add(now);
            }
            t.Check(sp.Made.Count - before == 3 && c.RunnersLeft == 0, "exactly 3 runners, then no more (" + (sp.Made.Count - before) + ")");
            for (int i = 1; i < times.Count; i++)
            {
                double gap = times[i] - times[i - 1];
                t.Check(gap >= 1.09 && gap <= 2.62, "1.1–2.6 s between runners (" + gap.ToString("0.00") + ")");
            }
            var runner = sp.Made[before];
            t.Check(runner.Flee && Math.Abs(runner.Position.X - 80f) <= 0.31f && Math.Abs(runner.Position.Z - 95f) < 1e-4, "runner starts at the back door");
        }

        static void BreachFlow(TestContext t)
        {
            var rng = new XorShiftRandom(21);
            var c = Make(rng, out var sp, new FakeBed());
            c.Setup(Map(), 4, 0);
            var a = sp.Made[0];
            a.Place(new Vec3(100, 0, 125), 0f); // Near the breach. The far side lies farther along the axis.
            c.StartPanic(new Vec3(95, 0, 70));
            for (int i = 0; i < 80; i++) c.Step(Dt);
            c.OpenBreach();
            t.Check(c.BreachOpen, "breach open");
            // All runners target x≈100±0.8, z≈129, one meter before the breach.
            t.Near(a.GoalPos.Z, 129.0, 1e-3, "first target is 1 m before the breach");
            t.Check(Math.Abs(a.GoalPos.X - 100f) <= 0.81f, "lane offset within ±0.8 m");
            // Within 2.2 m of the breach, target a point 30 m beyond the fence.
            a.Place(new Vec3(100, 0, 129), 0f);
            c.Step(Dt);
            t.Near(a.GoalPos.Z, 160.0, 1e-3, "after crossing, target is 30 m farther");
            // Beyond 24 m, count the runner as escaped and remove them.
            int escaped = 0;
            c.Escaped += x => escaped++;
            a.Place(new Vec3(100, 0, 160), 0f);
            c.Step(Dt);
            t.Check(escaped == 1 && a.Freed && !c.People.Contains(a), "beyond 24 m, emit the escape event, free the runner and remove them from the list");
            // Downed and dead civilians stay still.
            var b = sp.Made[1];
            b.State = "down";
            b.Goal = false;
            c.Step(Dt);
            t.Check(!b.HasGoal, "downed civilian has no target");
        }

        static void Shots(TestContext t)
        {
            var rng = new XorShiftRandom(3);
            var c = Make(rng, out var sp, new FakeBed());
            c.Setup(Map(), 3, 0);
            c.OnShot("pistol", new Vec3(100, 0, 100), new Vec3(0, 0, -1));
            t.Check(!c.Panicking, "pistol causes no panic");
            c.OnShot("rifle", new Vec3(300, 0, 100), new Vec3(0, 0, -1));
            t.Check(!c.Panicking, "shots beyond 55 m cause no panic");
            c.OnShot("mg", new Vec3(100, 0, 150), new Vec3(0, 0, -1));
            t.Check(c.Panicking, "machine gun within 55 m causes panic");
            // Flee from the shooter. Without a player, use position - normalized velocity * 40.
            var c2 = Make(new XorShiftRandom(3), out var sp2, new FakeBed());
            c2.Setup(Map(), 3, 0);
            c2.OnShot("rifle", new Vec3(100, 0, 150), new Vec3(0, 0, -2));
            // Only panic and the count matter here. Shooter = (100, 0, 150) - (0,0,-1)*40 = (100, 0, 190).
            t.Check(c2.Panicking, "rifle causes panic");
            var pl = new FakeTarget { Pos = new Vec3(1, 0, 2) };
            var c3 = Make(new XorShiftRandom(3), out _, new FakeBed());
            c3.FindPlayer = () => pl;
            c3.Setup(Map(), 3, 0);
            c3.Panic();
            t.Check(c3.Panicking, "scenario triggers panic from player position");
        }

        static void Bed(TestContext t)
        {
            var bed = new FakeBed();
            var rng = new XorShiftRandom(8);
            var c = Make(rng, out var sp, bed);
            c.Setup(Map(), 12, 0);
            c.StartPanic(new Vec3(95, 0, 70));
            c.Step(Dt);
            // 12 runners target lerp(-22, -6, min(1, 12/10)) = -6 dB, rising from -60 at 20 dB/s.
            t.Near(c.BedDb, -60.0 + 20.0 * Dt, 1e-6, "crowd noise rises by 20 dB/s");
            for (int i = 0; i < 180; i++) c.Step(Dt);
            t.Near(c.BedDb, -6.0, 1e-6, "crowd noise reaches −6 dB at 10 or more runners");
            t.Near(bed.Db, -6.0, 1e-4, "volume passed to the crowd bed");
            foreach (var a in sp.Made) a.IsAlive = false;
            for (int i = 0; i < 240; i++) c.Step(Dt);
            t.Near(c.BedDb, -60.0, 1e-6, "crowd noise fades to −60 when nobody runs");
        }

        static void LaneDraws(TestContext t)
        {
            // GDScript calls randf_range(-1.6, 1.6) even with a saved lane, consuming one random draw per call.
            var rng = new CountingRandom(new XorShiftRandom(1));
            var c = Make(rng, out var sp, new FakeBed());
            c.Setup(Map(), 1, 0);
            var a = sp.Made[0];
            c.StartPanic(new Vec3(95, 0, 70));
            for (int i = 0; i < 90; i++) c.Step(Dt);
            c.OpenBreach();
            int d0 = rng.Draws;
            a.Goal = false;
            c.Step(Dt); // No target. Retargeting the breach draws exactly one lane.
            t.Check(rng.Draws - d0 == 1, "one lane draw per call, even with a saved lane (" + (rng.Draws - d0) + ")");
        }
    }
}
