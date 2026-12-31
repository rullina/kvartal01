using System;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.DemoPistol;
using Kvartal.DemoReactions;
using Kvartal.Weapons;

// Pure C# only. This exercises the real D1Loop and SwatTactics, with a scripted world in place of PhysX.
sealed class Program : IWeaponUser, IBulletWorld, IBulletCollider, IBulletTarget
{
    static int checks;
    static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception(name);
        checks++;
        Console.WriteLine("OK " + name);
    }

    const double Dt = 1.0 / 60;
    SwatTactics unit;
    int hits;
    bool collide;
    public IBulletTarget Target => this;
    public string SurfaceMeta => null;
    public bool IsVehicle => false;
    public double Crouch => 0;
    public double Zoom => 0;
    public bool Held => false;
    public double Pitch { get; set; }
    public double Yaw { get; set; }
    public Vec3 CamPosition => Vec3.Up;
    public Vec3 CamForward => Vec3.Forward;
    public Vec3 CamRight => Vec3.Right;
    public Vec3 CamUp => Vec3.Up;
    public bool TryGetPlayerPosition(out Vec3 position) { position = Vec3.Zero; return false; }
    public bool Raycast(Vec3 from, Vec3 to, bool exclude, out RayHit hit)
    {
        hit = new RayHit(to, Vec3.Back, this, 0);
        return collide && to.Z <= -2;
    }
    public bool BulletHit(BulletHitInfo info)
    {
        hits++;
        info.Zone = "torso";
        info.IsTarget = unit.Alive;
        info.Killed = unit.Damage(info.Damage, info.Zone);
        return true;
    }

    void Run()
    {
        CoverRouteChecks.Run(Check);
        DecisionChecks.Run(Check);
        var d1 = new D1Loop(this, new SystemRandomSource(42));
        int events = 0, surface = 0;
        d1.Simulation.SurfaceImpact += (_, __) => surface++;
        d1.Simulation.HitLanded += h => {
            events++;
            Check(h.IsTarget && !h.Killed && h.Zone == "torso" && h.Damage == D1Loop.TargetDamage, "D1 notification follows target");
        };
        void Frames(int n, bool press = false)
        {
            for (int i = 0; i < n; i++)
            {
                bool tap = press && i == 0;
                d1.Frame(true, tap, false, false, tap, false, true, Dt);
                d1.Step(Dt, this);
            }
        }
        for (int pass = 1; pass <= 2; pass++)
        {
            unit = new SwatTactics(Vec3.Zero, Vec3.Forward, Vec3.Right, (_, __) => true);
            d1.Reset();
            hits = events = surface = 0;
            collide = false;
            Frames(60);
            Frames(250, true);
            Check(d1.Shots == 1 && d1.Simulation.Shots.Count == 0 && events == 0 && hits == 0, "miss, pass " + pass);
            collide = true;
            Frames(30, true);
            Check(d1.Shots == 2 && hits == 1 && events == 1 && surface == 0 && Math.Abs(unit.Hp - 281.25) < 1e-6, "one hit with torso damage and no duplicate effect");
            Check(!unit.Alert && !unit.Aiming, "idle");
            unit.Hear(Vec3.Zero, Vec3.Back, "rifle", 28);
            unit.Hear(Vec3.Zero, Vec3.Up, "rifle", 28);
            Check(unit.HasGoal && unit.Goal == Vec3.Right, "single goal");
            unit.Arrive();
            void Step(bool visible, bool down = false, bool rising = false) => unit.Advance(Dt, Vec3.Right, visible ? Vec3.Back : null, down, rising);
            Step(false);
            Check(unit.CrouchWanted, "cover");
            int shots = 0;
            for (int i = 0; i < 160; i++) { Step(false); if (unit.TryRound(true, true)) shots++; }
            Check(shots == 0, "no burst through occluder");
            for (int i = 0; i < 250 && shots == 0; i++) { Step(true); if (unit.TryRound(true, true)) shots++; }
            Check(shots == 1, "delayed peek with visible target");
            for (int i = 0; i < 10; i++) Step(true);
            Check(!unit.TryRound(true, false) && !unit.TryRound(true, true), "occlusion cancels pending rounds");
            for (int i = 0; i < 160; i++) Step(true, true);
            Check(!unit.Aiming && !unit.TryRound(true, true), "interrupted");
            Step(true, false, true);
            Check(!unit.TryRound(true, true), "no fire during recovery");
            shots = 0;
            for (int i = 0; i < 60; i++) { Step(true); if (unit.TryRound(true, true)) shots++; }
            Check(shots == 3, "one burst after recovery");
            unit.Damage(20, "torso"); unit.Damage(20, "arm"); unit.Damage(20, "leg");
            Check(Math.Abs(unit.Hp - 245.25) < 1e-6, "zone weights");
            Check(unit.Damage(66, "head") && !unit.Damage(10, "torso") && !unit.Alive, "one terminal transition");
        }
        Console.WriteLine("D2 HOST PASS checks=" + checks + " (scripted world, no Unity)");
    }
    public static void Main() => new Program().Run();
}
