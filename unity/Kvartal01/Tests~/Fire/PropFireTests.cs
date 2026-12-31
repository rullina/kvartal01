using System;
using System.Numerics;
using Kvartal.Contracts;

namespace Kvartal.School.Fire.Tests
{
    public static class PropFireTests
    {
        public static void Run(TestContext t)
        {
            bool clear = true;
            var loss = new double[3];
            int samples = 0;
            var shot = new DamageInfo(25, DamageKind.Bullet, source: "rifle");
            PropFire NewRun() => new PropFire(3, (a, b) => clear,
                (i, damage) => loss[i] += damage, () => samples++);
            PropFire fire = NewRun();
            void Steps(int n)
            {
                for (int i = 0; i < n; i++) fire.Advance(FireGrid.Step);
            }
            var point = new Vector3(1, .3f, 2.26f);
            fire.Sync(0, point, true);
            fire.Sync(1, point + Vector3.UnitX * .8f, true);
            fire.Sync(2, new Vector3(1.45f, .3f, 1.10f), true);
            foreach (string source in new[] { "knife", "arrow", "bolt", "police", null })
                fire.Hit(0, new DamageInfo(25, DamageKind.Bullet, source: source));
            foreach (double amount in new[] { 0, -1, double.NaN, double.PositiveInfinity })
                fire.Hit(0, new DamageInfo(amount, DamageKind.Blast));
            fire.Hit(0, new DamageInfo(10, DamageKind.Fire));
            Steps(50);
            t.Check(fire.Sleeping && samples == 0 && loss[0] == 0, "no ambient or recursive ignition");
            fire.Hit(0, shot);
            fire.Advance(0);
            t.Check(fire.BurningCount == 0, "paused hit does not advance");
            fire.Advance(60);
            t.Check(fire.BurningCount == 1 && samples == 0, "hitch capped at two steps");
            Steps(1);
            t.Check(samples == 1 && loss[0] > 0 && loss[1] == 0, "contact every third step, damage only burning prop");
            clear = false;
            Steps(24);
            t.Check(fire.BurningCount == 1 && fire.Exposure(point, true).Amount == 0, "wall blocks heat and contact");
            clear = true;
            Steps(25);
            t.Check(fire.BurningCount == 3 && loss[1] > 0 && loss[2] > 0, "three school crates spread");
            DamageInfo player = fire.Exposure(point, true);
            t.Near(player.Amount, 13.2, 1e-6, "overlapping player contact uses peak only");
            t.Check(player.Kind == DamageKind.Fire && player.Origin == Geo.ToContract(point), "shared fire and direction");
            t.Near(fire.Exposure(point, false).Amount, 18, 1e-6, "actor contact uses actor tuning");
            fire.Sync(0, Vector3.Zero, true);
            t.Check(fire.Exposure(Vector3.Zero, true).Amount > 0, "contact follows moving crate");
            for (int i = 0; i < 500; i++)
            {
                fire.Hit(0, shot);
                Steps(1);
            }
            t.Check(fire.Sleeping && fire.BurningCount == 0 && loss[0] > 75 && loss[0] < 100,
                "repeated fire cannot replenish fuel, finite damage");
            fire = NewRun();
            t.Check(fire.Sleeping && fire.Exposure(Vector3.Zero, true).Amount == 0, "fresh run clears fuel state");
            fire.Hit(0, new DamageInfo(99, DamageKind.Blast));
            fire.Sync(0, point, false);
            fire.Sync(1, point + Vector3.UnitX * .8f, false);
            fire.Sync(2, point + Vector3.UnitX * 2, true);
            Steps(35);
            t.Check(fire.BurningCount == 1 && fire.Intensity(0) > 0, "lethal hit burns, cold debris and distant prop do not");
            // Extinguish both a queued hit and a live fire without refunding consumed fuel.
            samples = 0;
            fire = new PropFire(1, (a, b) => true, (i, damage) => { }, () => samples++);
            fire.Hit(0, shot);
            fire.Advance(.19);
            fire.Extinguish();
            Steps(5);
            t.Check(fire.Sleeping && samples == 0, "pending ignition cleared");
            fire.Hit(0, shot);
            fire.Advance(.02);
            t.Check(fire.BurningCount == 0, "extinguish discards partial clock");
            Steps(41);
            fire.Extinguish();
            fire.Extinguish();
            t.Check(fire.Sleeping && fire.Exposure(Vector3.Zero, true).Amount == 0,
                "extinguish is idempotent and immediately stops contact");
            int previous = samples;
            fire.Hit(0, shot);
            Steps(2);
            t.Check(fire.BurningCount == 1 && samples == previous, "fresh contact interval after reignition");
            Steps(43);
            t.Check(fire.BurningCount == 0, "reignition uses only remaining fuel");
            fire.Extinguish();
            fire.Hit(0, shot);
            Steps(5);
            t.Check(fire.Sleeping, "burned out cell stays spent");

            var wind = PropFire.WindowDraft(Vector3.Zero, Vector3.UnitZ, -Vector3.UnitZ);
            t.Near(wind.Z, -.75 * FireSim.DraftPerWindow, 1e-6, "draft directed inward");
            t.Check(PropFire.WindowDraft(Vector3.Zero, Vector3.UnitZ, Vector3.UnitZ) == Vector3.Zero &&
                PropFire.WindowDraft(Vector3.Zero, Vector3.UnitZ, -4 * Vector3.UnitZ) == Vector3.Zero,
                "outdoor and distant sources excluded");
            int SpreadTime(Vector3 flow)
            {
                var model = new PropFire(2, (a, b) => true, (i, d) => { }, () => { }, i => flow);
                model.Sync(0, Vector3.Zero, true);
                model.Sync(1, -Vector3.UnitZ, true);
                model.Hit(0, shot);
                int n = 0;
                while (n < 80 && model.BurningCount < 2) { model.Advance(FireGrid.Step); n++; }
                model.Extinguish();
                t.Check(model.Draft(0) == Vector3.Zero && model.Sleeping, "draft clears on suppression");
                return n;
            }
            int still = SpreadTime(Vector3.Zero);
            t.Check(SpreadTime(wind) < still && still < SpreadTime(-wind), "draft affects existing grid spread");

            bool capped = false;
            try { new PropFire(4, (a, b) => true, (i, amount) => { }, () => { }); }
            catch (ArgumentOutOfRangeException) { capped = true; }
            t.Check(capped, "reject more than three slots");
        }
    }
}
