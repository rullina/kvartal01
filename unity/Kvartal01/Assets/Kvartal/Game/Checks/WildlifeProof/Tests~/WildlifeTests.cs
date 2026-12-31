using System;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.DemoPistol;
using Kvartal.Game.FirstAid;
using Kvartal.Game.Injuries;
using Kvartal.Game.PredatorDamage;
using Kvartal.Game.Predators;
using static Kvartal.Game.Checks.WildlifeEvidence;

static class WildlifeTests
{
    static void Reject(Action test)
    {
        try { test(); }
        catch (InvalidOperationException) { return; }
        throw new Exception("invalid proof accepted");
    }

    static void Main()
    {
        Require(Exclusive(new[] { "game", Flag }), "flag");
        foreach (string other in new[] { Flag, "-kvGameReplay", "-kvCombatProof", "-nographics", "-batchmode" })
            Require(!Exclusive(new[] { Flag, other }), other);
        Require(!Exclusive(Array.Empty<string>()) && !Exclusive(new[] { Flag + "x" }), "no opt-in");

        const float dt = 1f / 60;
        var dog = new PredatorLife(false);
        var brain = new PredatorBrain(false);
        var player = new PlayerHealth();
        var wound = new Bleeding();
        player.Damaged += wound.Hit;
        int warnings = 0, attempts = 0;
        for (int frame = 0; frame < 300 && player.Hp == 100; frame++)
        {
            var phase = brain.Phase;
            brain.Tick(dt, 0, 0, 0, 0, true, 0, .9f, false, 0, 0);
            if (brain.Phase == PredatorPhase.Warn && phase != brain.Phase) ++warnings;
            if (!brain.TryBite) continue;
            ++attempts;
            Require(warnings == attempts && brain.Phase == PredatorPhase.Lunge, "warning order");
            bool clear = attempts == 2;
            Require(dog.TryBite(player, Vec3.Zero, frame * dt, clear) == clear, "contact filter");
        }
        Require(attempts == 2 && player.Hp == 84, "dog damage");
        double bitten = player.Hp;
        float stain = wound.Stain01;
        player.Hp -= wound.Advance(1);
        Bleed(bitten, player.Hp, 1, 1, stain, wound.Stain01);
        Reject(() => Bleed(bitten, player.Hp, 1, 1, stain, stain));
        Reject(() => Bleed(bitten, player.Hp, 2, 1, stain, wound.Stain01));

        var hold = new TreatmentHold();
        double hp = player.Hp, remaining = wound.SecondsLeft;
        int pulses = 1;
        for (int i = 0; i <= 120; ++i)
        {
            double lost = wound.Advance(dt);
            if (lost > 0) ++pulses;
            player.Hp -= lost;
            if (hold.Step(dt, i == 0, true, false)) Require(wound.Clot(), "already clotted");
        }
        Treatment(2, remaining, 1, pulses, hp, player.Hp, wound.Active);
        Require(wound.Advance(2) == 0, "continued bleeding");
        Reject(() => Treatment(1.99, remaining, 1, pulses, hp, player.Hp, false));
        Reject(() => Treatment(2, 2, 1, pulses, hp, player.Hp, false));

        var target = new Contact();
        var simulation = new BulletSimulator();
        int contacts = 0;
        simulation.HitLanded += info =>
        {
            Require(info.IsTarget && info.Collider.Target == target, "target dispatch");
            ++contacts;
        };
        for (int i = 1; i <= 2; i++)
        {
            double before = target.Life.Hp;
            var path = ArrowPath.Create(i == 2, 1, Vec3.Zero, new Vec3(0, 0, 1));
            for (int step = 0; step < 10; step++) path.Advance(.02f, target, simulation);
            Require(path.Stuck, "missing shaft");
            Impact(i, target.Source, target.Loss, before, target.Life.Hp, i, contacts,
                target.Hits, i, target.Life.IsDead);
        }
        Reject(() => Impact(1, "rifle", 50, 90, 40, 1, 1, 1, 1, false));
        Reject(() => Impact(1, "arrow", 50, 90, 40, 1, 1, 2, 1, false));
        Reject(() => Impact(2, "bolt", 40, 40, 0, 2, 2, 2, 1, true));
        Console.WriteLine("Wildlife logic passed. Scene, devices, physics and rendering require Win64.");
    }

    // Supply one collision plane. Production ArrowPath and BulletSimulator own dispatch.
    sealed class Contact : IBulletWorld, IBulletCollider, IBulletTarget
    {
        public readonly PredatorLife Life = new PredatorLife(true);
        public string Source;
        public int Hits;
        public double Loss;
        public IBulletTarget Target => this;
        public string SurfaceMeta => SurfaceKinds.Flesh;
        public bool IsVehicle => false;
        public bool TryGetPlayerPosition(out Vec3 p) { p = default; return false; }
        public bool Raycast(Vec3 from, Vec3 to, bool excludePlayer, out RayHit hit)
        {
            hit = new RayHit(to, Vec3.Up, this, 0);
            return excludePlayer && from.Z < 2 && to.Z >= 2;
        }
        public bool BulletHit(BulletHitInfo info)
        {
            Hits++;
            Source = info.Source;
            Loss = Life.Weapon(info, "torso");
            return true;
        }
    }
}
