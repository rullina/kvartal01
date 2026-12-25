using System.Collections.Generic;
using Kvartal.Contracts;

namespace Kvartal.Actors.AI.Tests
{
    public static class PoliceTests
    {
        const double Dt = 1.0 / 60.0;

        static PoliceAI Make(IRandom rng, out FakePoliceSpawner spawner, out FakeLos los, out FakeTarget player, FakeMap map = null)
        {
            spawner = new FakePoliceSpawner(rng);
            los = new FakeLos();
            player = new FakeTarget { Pos = Vec3.Zero };
            var p = player;
            return new PoliceAI(rng, los, spawner, map) { FindPlayer = () => p };
        }

        public static void Run(TestContext t)
        {
            Waves(t);
            CoverChoice(t);
            StateCycle(t);
            LostCoverAndDeath(t);
            GotUpAndDown(t);
            MaxCover(t);
        }

        static void Waves(TestContext t)
        {
            t.Check(PoliceAI.Waves[1].Police == 4 && PoliceAI.Waves[1].Swat == 0, "wave 1: 4 patrol officers");
            t.Check(PoliceAI.Waves[2].Police == 4 && PoliceAI.Waves[2].Swat == 8, "wave 2: 4 patrol officers and 8 SWAT officers");
            // Constant 0.5 gives randf_range(-1.5, 1.5) = 0, so x = marker x and z = e.z + (i - cnt/2) * 1.1.
            var rng = new ConstRandom(0.5);
            var map = new FakeMap();
            map.Markers["PoliceEntry"] = new Vec3(40, 0, -30);
            map.Markers["PoliceStop1"] = new Vec3(1, 0, 2);
            var ai = Make(rng, out var spawner, out _, out _, map);
            WaveSpawnedCount = 0;
            ai.WaveSpawned += (n, list) => WaveSpawnedCount = list.Count;
            var made = ai.StartWave(1);
            t.Check(made.Count == 4 && WaveSpawnedCount == 4, "wave 1 spawns and reports 4 officers");
            for (int i = 0; i < 4; i++)
            {
                var p = made[i].Position;
                t.Near(p.X, 40.0, 1e-4, "patrol officer " + i + " x");
                t.Near(p.Y, 0.05, 1e-4, "patrol officer " + i + " y");
                t.Near(p.Z, -30.0 + (i - 2) * 1.1, 1e-4, "patrol officer " + i + " z");
                t.Check(made[i].Kind == "police", "patrol officer type");
            }
            // Unknown wave numbers act like wave 2, with 12 officers and SWAT at the fallback point (40, 0, -30).
            var ai2 = Make(new ConstRandom(0.5), out var sp2, out _, out _);
            var wave9 = ai2.StartWave(9);
            t.Check(wave9.Count == 12, "wave 9 = wave 2, expected 12 officers (got " + wave9.Count + ")");
            int swat = 0;
            foreach (var a in wave9) if (a.Kind == "swat") swat++;
            t.Check(swat == 8, "wave 2 has eight SWAT officers");
            t.Near(wave9[0].Position.X, 40.0, 1e-4, "entry defaults to (40, 0, -30) without a marker");
        }

        static int WaveSpawnedCount;

        static void CoverChoice(TestContext t)
        {
            var rng = new ConstRandom(0.0); // No random offset. Choose by distance.
            var ai = Make(rng, out var spawner, out _, out var player);
            player.Pos = new Vec3(0, 0, 0);
            var near = new FakeCover(10, 0, 0);
            var far = new FakeCover(30, 0, 0);
            ai.Setup(new[] { far, near });
            var a1 = new FakePolice(rng, "police") { Position = new Vec3(11, 0, 0) };
            var a2 = new FakePolice(rng, "police") { Position = new Vec3(11, 0, 1) };
            var u1 = ai.Add(a1);
            var u2 = ai.Add(a2);
            t.Check(u1.Cover == near, "first officer takes nearest cover");
            t.Check(u2.Cover == far, "second officer skips occupied cover");
            // Take cover opposite the player. Player at (0,0,0), cover at (10,0,0) gives x = 10 + (0.9 + 0.55).
            t.Near(a1.LastCoverPoint.X, 10.0 + 0.9 + 0.55, 1e-3, "cover point is farther from the player");
            t.Check(u1.State == PoliceAI.UnitState.Moving, "officer enters the moving state when sent to cover");
            t.Check(a1.AimNode == null && !a1.AimHold, "weapon lowered en route");
        }

        static void StateCycle(TestContext t)
        {
            // At constant 0.5, hide for 0.8 s (0.4–1.2) after running, then 1.85 s (1.45–2.25) for patrol or 1.12 s for SWAT.
            var rng = new ConstRandom(0.5);
            var ai = Make(rng, out var spawner, out var los, out var player);
            player.Pos = new Vec3(0, 0, 0);
            ai.Setup(new[] { new FakeCover(5, 0, 0), new FakeCover(-5, 0, 0) });
            var cop = new FakePolice(rng, "police") { Position = new Vec3(5, 0, 8) };
            var swat = new FakePolice(rng, "swat") { Position = new Vec3(-5, 0, 8) };
            var uc = ai.Add(cop);
            var us = ai.Add(swat);
            for (int i = 0; i < 600; i++) { ai.Step(Dt); cop.Step(Dt); swat.Step(Dt); if (uc.State == PoliceAI.UnitState.Cover) break; }
            t.Check(uc.State == PoliceAI.UnitState.Cover && cop.Crouch, "crouches in cover on arrival");
            t.Check(cop.AimNode == player && !cop.AimHold, "aims at player without holding in cover");
            t.Near(uc.T, 0.8, 0.03, "hides for 0.8 s after running");
            // Track state changes by elapsed time.
            double tCover = 0;
            while (uc.State == PoliceAI.UnitState.Cover && tCover < 5) { ai.Step(Dt); tCover += Dt; }
            t.Check(uc.State == PoliceAI.UnitState.Peek, "peeks when time expires");
            t.Check(!cop.Crouch && cop.Shots >= 1, "stands to peek and fires a burst (1–2 shots for patrol)");
            t.Near(uc.T, 0.95 - Dt, 0.02, "Patrol peeks for 0.95 s.");
            double tPeek = 0;
            while (uc.State == PoliceAI.UnitState.Peek && tPeek < 5) { ai.Step(Dt); tPeek += Dt; }
            t.Near(tPeek, 0.95, 0.03, "patrol peek duration");
            t.Check(uc.State == PoliceAI.UnitState.Cover, "returns to cover");
            t.Near(uc.T, 1.85, 0.03, "Patrol hides for 1.45–2.25 s (midpoint 1.85).");
            t.Check(cop.Crouch, "crouches when hidden");
            // SWAT uses different timings.
            for (int i = 0; i < 600; i++) { ai.Step(Dt); swat.Step(Dt); if (us.State == PoliceAI.UnitState.Cover) break; }
            while (us.State == PoliceAI.UnitState.Cover) ai.Step(Dt);
            t.Near(us.T, 1.25 - Dt, 0.02, "SWAT peeks for 1.25 s");
            t.Check(swat.Shots >= 3, "SWAT fires a three-shot burst");
            // With no line of sight, hold aim without firing.
            los.Clear = false;
            int shotsBefore = cop.Shots;
            while (uc.State != PoliceAI.UnitState.Cover) ai.Step(Dt);
            while (uc.State == PoliceAI.UnitState.Cover) ai.Step(Dt);
            t.Check(cop.Shots == shotsBefore && cop.AimHold, "holds aim without firing when line of sight is blocked");
        }

        static void LostCoverAndDeath(TestContext t)
        {
            var rng = new ConstRandom(0.0);
            var ai = Make(rng, out _, out _, out _);
            var c1 = new FakeCover(5, 0, 0);
            var c2 = new FakeCover(-12, 0, 0);
            ai.Setup(new[] { c1, c2 });
            var a = new FakePolice(rng, "police") { Position = new Vec3(4, 0, 4) };
            var u = ai.Add(a);
            t.Check(u.Cover == c1, "takes nearest cover");
            c1.Valid = false; // WorldBreaker removed the cover from the group.
            ai.Step(Dt);
            t.Check(u.Cover == c2 && !u.LostCover, "switches cover when the current one is destroyed");
            t.Check(ai.Covers.Count == 1, "destroyed cover removed from list");
            a.IsAlive = false;
            ai.Step(Dt);
            t.Check(ai.Units.Count == 0, "dead officer removed from list");
            var b = new FakePolice(rng, "police") { Position = new Vec3(-10, 0, 0) };
            var ub = ai.Add(b);
            t.Check(ub.Cover == c2, "vacated cover available again");
        }

        static void GotUpAndDown(TestContext t)
        {
            var rng = new ConstRandom(0.5);
            var ai = Make(rng, out _, out _, out var player);
            ai.Setup(new[] { new FakeCover(5, 0, 0) });
            var a = new FakePolice(rng, "swat") { Position = new Vec3(5, 0, 6) };
            var u = ai.Add(a);
            for (int i = 0; i < 300; i++) { ai.Step(Dt); a.Step(Dt); if (u.State == PoliceAI.UnitState.Cover) break; }
            a.State = "down";
            double before = u.T;
            for (int i = 0; i < 120; i++) ai.Step(Dt);
            t.Near(u.T, before, 1e-9, "timer stops while down");
            a.State = "rising";
            for (int i = 0; i < 30; i++) ai.Step(Dt);
            t.Near(u.T, before, 1e-9, "timer also stops while getting up");
            a.State = "idle";
            int shots = a.Shots;
            a.RaiseGotUp();
            t.Check(u.State == PoliceAI.UnitState.Peek && !a.Crouch, "peeks immediately after getting up");
            t.Check(a.Shots == shots + 3, "SWAT immediately fires a burst");
            t.Near(u.T, 1.25, 1e-9, "SWAT peek lasts 1.25 s");
            // Dead officers ignore recovery.
            var b = new FakePolice(rng, "police") { Position = new Vec3(5, 0, 6) };
            var ub = ai.Add(b);
            b.IsAlive = false;
            var stateBefore = ub.State;
            b.RaiseGotUp();
            t.Check(ub.State == stateBefore, "dead officer neither rises nor fires");
        }

        static void MaxCover(TestContext t)
        {
            var rng = new ConstRandom(0.0);
            var ai = Make(rng, out _, out _, out _);
            ai.Setup(new[] { new FakeCover(50, 0, 0) });
            var a = new FakePolice(rng, "police") { Position = new Vec3(0, 0, 0) };
            var u = ai.Add(a, new Vec3(0, 0, 0), 20.0);
            t.Check(u.Cover == null, "ignore cover beyond the limit");
            t.Near(a.LastCoverPoint.X, 0.0, 1e-6, "without cover, run to the starting point");
            t.Check(u.Reloc == 1e9, "limit disables dashes");
        }
    }
}
