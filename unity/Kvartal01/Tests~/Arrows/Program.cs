using System;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.DemoPistol;

sealed class Program : IBulletWorld, IBulletTarget, IBulletCollider
{
    static int checks;
    static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException(label);
        checks++;
    }

    readonly BulletSimulator sim = new BulletSimulator();
    int rays, hits, landed, surfaces;
    BulletHitInfo last;
    float plane = float.NegativeInfinity;
    Vec3 feet, end;
    bool missing, blocked;
    public string SurfaceMeta { get; set; }
    public bool IsVehicle { get; set; }
    public IBulletTarget Target { get; set; }

    public bool TryGetPlayerPosition(out Vec3 position)
    {
        position = feet;
        return !missing;
    }

    public bool Raycast(Vec3 from, Vec3 to, bool excludePlayer, out RayHit hit)
    {
        if (!excludePlayer) throw new Exception("Shot or pickup included shooter");
        rays++;
        end = to;
        hit = default;
        if (blocked) return true;
        if (from.Z <= plane || to.Z > plane) return false;
        float t = (plane - from.Z) / (to.Z - from.Z);
        hit = new RayHit(Vec3.Lerp(from, to, t), Vec3.Back, this, 4);
        return true;
    }

    public bool BulletHit(BulletHitInfo hit)
    {
        hits++;
        hit.Zone = "torso";
        return true;
    }

    static ArrowPath New(bool bolt = false, float draw = 1) =>
        ArrowPath.Create(bolt, draw, Vec3.Up, Vec3.Forward * 2);

    void Run()
    {
        sim.HitLanded += hit => { last = hit; landed++; };
        sim.SurfaceImpact += (_, surface) => { Check(surface == "stone", "wall fallback"); surfaces++; };
        Check(New(false, 0) == null && New(false, float.NaN) == null, "invalid draw");
        Check(ArrowPath.Create(true, 1, Vec3.Zero, Vec3.Zero) == null &&
              ArrowPath.Create(true, 1, Vec3.PositiveInfinity, Vec3.Up) == null, "invalid vectors");
        var arrow = New();
        arrow.Advance(0, this, sim);
        arrow.Advance(float.PositiveInfinity, this, sim);
        Check(rays == 0 && arrow.Tip == Vec3.Up, "paused or invalid step");
        arrow.Advance(.2f, this, sim);
        Check(rays == 10 && arrow.Tip == end, "bounded substeps");
        Check(Math.Abs(end.Y - (1 - 9.81 * .02)) < 1e-5 && Math.Abs(end.Z + 10.8) < 1e-5, "gravity and speed");
        Check(New(false, .5f).Velocity.Length == 35 && New(true).Velocity.Length == 78, "draw and bolt speeds");
        arrow.Advance(20, this, sim);
        Check(arrow.Expired && arrow.Tip.Y < BulletSimulator.MinY && landed == 0, "below world");
        var high = ArrowPath.Create(true, 1, Vec3.Up, Vec3.Up);
        high.Advance(20, this, sim);
        Check(high.Expired && high.Tip.Y > 0, "lifetime");

        plane = -.62f;
        arrow = New();
        arrow.Advance(.02f, this, sim);
        arrow.Advance(3, this, sim);
        Check(arrow.Stuck && surfaces == 1 && landed == 1 && hits == 0, "wall blocks once");
        Check(last.Source == "arrow" && last.Damage == 50 && last.ShapeIndex == 4, "wall metadata");
        Check(Math.Abs(last.Position.Z - plane) < 1e-5 && Math.Abs(last.Velocity.Y + 9.81 * .62 / 54) < .0001,
            "contact velocity at swept fraction");

        Target = this;
        SurfaceMeta = SurfaceKinds.Glass;
        var glass = New(true);
        glass.Advance(.5f, this, sim);
        glass.Advance(.5f, this, sim);
        Check(glass.Expired && !glass.Stuck && landed == 2 && hits == 1 && surfaces == 1, "glass stops and consumes");
        Check(last.Source == "bolt" && last.Damage == 65 && last.Zone == "torso" && last.Collider == this, "shared target handler");
        SurfaceMeta = null;
        IsVehicle = true;
        var car = New(true);
        car.Advance(.02f, this, sim);
        Check(car.Stuck && landed == 3 && hits == 2 && sim.Shots.Count == 0, "one vehicle contact without firearm");

        int calls = 0;
        bool accept = false;
        bool Recover(bool bolt) { Check(bolt, "bolt ammo"); calls++; return accept; }
        var exposed = car.Tip + Vec3.Back * .015f;
        car.TryRecover(.2f, exposed, this, Recover);
        missing = true;
        car.TryRecover(.5f, exposed, this, Recover);
        missing = false;
        feet = Vec3.Right * 5;
        car.TryRecover(.5f, exposed, this, Recover);
        feet = Vec3.Zero;
        blocked = true;
        car.TryRecover(.5f, exposed, this, Recover);
        blocked = false;
        Check(calls == 0, "delay, absent, far or behind cover");
        car.TryRecover(.02f, exposed, this, Recover);
        Check(!car.Expired && calls == 1, "rejected pickup retained");
        accept = true;
        car.TryRecover(.02f, exposed, this, Recover);
        car.TryRecover(.02f, exposed, this, Recover);
        Check(car.Expired && calls == 2 && landed == 3, "single successful pickup");
        arrow.TryRecover(120, exposed, this, Recover);
        Check(arrow.Expired && calls == 2, "stale arrow removed");
        var light = New(false, .5f);
        light.Advance(.02f, this, sim);
        Check(last.Damage == 31 && hits == 3, "draw damage");
        light.TryRecover(.5f, exposed, this, bolt => !bolt);
        Check(light.Expired, "arrow returned to arrow inventory");
    }

    sealed class ActorWorld : IActorBulletWorld
    {
        public object Actor;
        public int ActorRays, PlainRays;
        public bool TryGetPlayerPosition(out Vec3 position) { position = default; return false; }
        public bool Raycast(Vec3 from, Vec3 to, bool excludePlayer, out RayHit hit)
        {
            PlainRays++;
            Check(excludePlayer, "player exclusion preserved");
            hit = default;
            return false;
        }
        public bool RaycastExcept(object shooter, Vec3 from, Vec3 to, bool excludePlayer, out RayHit hit)
        {
            ActorRays++;
            Check(ReferenceEquals(shooter, Actor), "exclude exactly this actor");
            Check(!excludePlayer, "return fire can still hit the player");
            hit = default;
            return false;
        }
    }

    static void ShooterIsolation()
    {
        var world = new ActorWorld { Actor = new object() };
        var flight = new BulletSimulator();
        flight.Fire(Vec3.Up, Vec3.Forward, 0, 0, 1, "fighter").Shooter = world.Actor;
        flight.Fire(Vec3.Up, Vec3.Forward, 0, 0, 1, "rifle");
        flight.Step(.02, world);
        flight.Step(.02, world);
        Check(world.PlainRays == 2 && world.ActorRays == 2, "per-projectile filtering across ticks");
        var fallback = new Program();
        var plain = new BulletSimulator();
        plain.Fire(Vec3.Up, Vec3.Forward, 0, 0, 1, "rifle").Shooter = world.Actor;
        plain.Step(.02, fallback);
        Check(fallback.rays == 1, "ordinary world still queried");
    }

    static void Main()
    {
        ShooterIsolation();
        new Program().Run();
        Console.WriteLine($"PASS {checks} arrow physics checks");
    }
}
