using System;
using System.IO;
using System.Linq;
using Kvartal.Route;

static class Program
{
    static int checks;
    static void Check(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException(detail);
        checks++;
    }

    static void Tick(RouteRun run, int n, float forward = 0)
    {
        for (int i=0; i<n; i++) run.Tick(0, forward);
    }

    static void Freeze(RouteRun run)
    {
        var stage = run.Stage;
        var pos = run.At;
        int ticks = run.Ticks, moves = run.Steps;
        float yaw = run.Yaw;
        run.Pause(true);
        run.Skip();
        run.Look(92, -6);
        Tick(run, 120, 1);
        Check(run.Paused && !run.Controlling && run.Stage == stage && run.Ticks == ticks &&
              pos.Equals(run.At) && run.Steps == moves && run.Yaw == yaw, "Pause leaked into "+stage);
        run.Pause(false);
    }

    static RouteRun Travel(string file, PhysXBody body, bool skip)
    {
        var run = new RouteRun(file);
        int start = body.Moves;
        Check(run.Stage == Phase.Title && run.Begin(false) && !run.Begin(false), "Title and double start");
        run.Skip();
        Tick(run, 200, 1);
        Check(!run.CanRetry && !run.Controlling && run.Stage == Phase.Loading, "Loading owns controls");
        run.Loaded(body);
        Tick(run, 45, 1);
        Check(run.Stage == Phase.Driving && run.Distance > 0 && run.Distance < 17 && !run.CanRetry,
            "Drive did not start");
        Freeze(run);
        if (skip) run.Skip();
        else
        {
            Tick(run, 338, 1);
            Check(run.Stage == Phase.Driving && run.Ticks == 383, "Drive ended early");
            run.Tick(0, 1);
        }
        Check(run.Stage == Phase.Parked && run.Distance == 17 && run.Ticks == 0 &&
              !run.Controlling && !run.CanRetry && run.Placements == 0, "Park before handover");
        Freeze(run);
        if (skip) run.Skip(); // immediately
        Tick(run, 53, 1);
        if (skip) run.Skip(); // one tick too early
        Check(run.Stage == Phase.Parked && run.Ticks == 53, "Early skip must be discarded");
        run.Tick(0, 1);
        Check(run.Stage == Phase.Parked && body.Moves == start, "No buffered skip or movement");
        if (skip) run.Skip();
        else
        {
            Tick(run, 44);
            Check(run.Stage == Phase.Parked && run.Ticks == 98, "Reveal ended early");
            run.Tick(0, 0);
        }
        run.Skip();
        Check(run.Controlling && run.Placements == 1 && run.Saves == 1 && run.Stored &&
              run.Checkpoint.Id == PointId.Yard && run.At.DistanceXZ(15,20.55f)<.001f &&
              body.Moves == start && run.BootTime == 1.65f, "Handover");
        Freeze(run);
        return run;
    }

    static void Walk(PhysXBody body, RouteRun run, bool via, bool fromStairs, bool returnTrip)
    {
        int initial = body.Resets, steps = body.Moves;
        var driver = new RouteWalk(run, Console.WriteLine);
        var path = RouteWalk.Path(via, fromStairs);
        if (returnTrip) path = path.Concat(RouteWalk.Descent());
        foreach (var target in path)
        {
            foreach (float w in driver.Approach(target)) run.Tick(0,w);
            Check(body.Grounded, "Airborne at "+target.Name);
            if (target.Name == "inside103") Check(run.Visited103, "Did not enter 103");
            if (target.Name == "stairs")
                Check(run.Checkpoint.Id == (via ? PointId.Stairs : PointId.Yard), "Checkpoint timing at foot");
            if (target.Name == "flight1")
            {
                Check(run.Checkpoint.Id == PointId.Stairs && run.Stored && run.Visited103 == via,
                    "Stairs unavailable on this path");
                var saved = run.Checkpoint.At;
                // Measured in Godot at 60 Hz with reference.sh. Half a step of
                // drift between controllers is normal on the inclined plane.
                var reference = via ? new Feet(10.070f,.601f,4.494f) : new Feet(10.050f,1.314f,7.664f);
                Check(saved.DistanceXZ(reference.X,reference.Z)<.09f && Math.Abs(saved.Y-reference.Y)<.05f,
                    "Drift from reference stairs checkpoint: "+saved);
                Console.WriteLine($"PASS stairs via103={via} actual={saved} reference={reference}");
            }
            if (target.Name == "landing") Freeze(run);
            if (target.Name == "outside203") Check(!run.Reached203, "203 registered in corridor");
            if (target.Name == "inside203") Check(run.Reached203, "No arrival at 203");
        }
        Check(run.Visited103 == via && run.Saves == (fromStairs ? 0 : 2), "Route state");
        Check(body.Resets == initial && body.Moves-steps == run.Steps, "Wrong number of Move/Restore calls");
        Check(driver.Travel > (fromStairs ? 17 : via ? 55 : 38), "Implausibly short route");
        Console.WriteLine(FormattableString.Invariant(
            $"PASS walk via103={via} fromStairs={fromStairs} return={returnTrip} distance={driver.Travel:F3}m moves={run.Steps} maxXZ={driver.MaxStep:F4} maxY={driver.MaxRise:F4} resets=0"));
    }

    static RouteRun Continue(string file, PhysXBody body, RouteSave expected)
    {
        var run = new RouteRun(file);
        Check(run.Checkpoint?.Id == expected.Id && run.Begin(true) && run.Stage == Phase.Loading, "Continue menu");
        run.Loaded(body);
        Check(run.Controlling && run.Placements==1 && run.Saves==0 && run.At.DistanceXZ(expected.At.X, expected.At.Z)<.001f &&
              Math.Abs(run.At.Y-expected.At.Y)<.001f && run.Yaw==expected.Yaw && run.Pitch==expected.Pitch &&
              run.Visited103 == expected.Visited103 && body.Door103 == expected.Door103 &&
              body.Door203 == expected.Door203, "Cold restore lost the snapshot");
        return run;
    }

    static void Retry(RouteRun run, PhysXBody body)
    {
        var point = run.Checkpoint;
        int placements=run.Placements;
        run.Look(127, 21);
        Tick(run, 10, 1);
        body.Door103 = body.Door203 = 0;
        run.Pause(true);
        run.Retry();
        Check(run.Controlling && run.Placements == placements+1 && run.Yaw == point.Yaw && run.Pitch == point.Pitch &&
              body.Door103==point.Door103 && body.Door203==point.Door203 &&
              run.At.DistanceXZ(point.At.X,point.At.Z)<.001f && !run.Reached203, "Retry from pause");
        Tick(run, 25);
        Check(run.At.DistanceXZ(point.At.X,point.At.Z)<.01f, "Velocity survived retry");
    }

    static void CheckGeometry()
    {
        var plan = new RoutePlan();
        var pieces = new SchoolDetails(plan).Pieces;
        Check(pieces.All(p => p.Finish!=null && p.Size.X>0 && p.Size.Y>0 && p.Size.Z>0 &&
            float.IsFinite(p.Centre.X+p.Centre.Y+p.Centre.Z+p.Pitch)), "Bad school geometry");
        Check(pieces.Count(p=>p.Finish=="nosing")==24,"Missing treads");
        foreach (var slab in plan.Solids.Where(b=>b.Finish=="tile"))
        {
            float y = slab.Centre.Y+slab.Size.Y/2;
            Check(pieces.Any(p=>p.Finish=="tile" && p.Size.Y<.02f &&
                p.Centre.X==slab.Centre.X && p.Centre.Z==slab.Centre.Z &&
                Math.Abs(p.Centre.Y+p.Size.Y/2-y)<.0001f), "Floor finish displaced: "+slab.Name);
        }
        Console.WriteLine($"PASS school: {plan.Solids.Count} boxes, {pieces.Count} details, 24 treads");
    }

    static void SinglePress(string file, PhysXBody body)
    {
        var run = new RouteRun(file);
        run.Begin(false);
        run.Loaded(body);
        run.Skip();
        Tick(run,98,1);
        Check(run.Stage==Phase.Parked && !run.Controlling && run.Placements==0, "One press bypassed reveal");
        Tick(run,1,1);
        Check(run.Controlling && run.Placements==1 && run.Steps==0,"One press lost automatic handover");
        Console.WriteLine("PASS one skip, automatic handover after 99 parked ticks");
    }

    static void Main()
    {
        var directory = Directory.CreateTempSubdirectory("kv-route-");
        try
        {
            NivaCheck.Run();
            CheckGeometry();
            using var body = new PhysXBody();
            foreach (bool skip in new[] { false, true })
            foreach (bool via in new[] { false, true })
            {
                string file = Path.Combine(directory.FullName, $"save-{skip}-{via}");
                Check(!new RouteRun(file).Begin(true), "Empty slot accepted");
                Console.WriteLine($"TEST drive={(skip?"skip":"full")} via103={via}");
                var run = Travel(file, body, skip);
                Walk(body, run, via, false, false);
                var stairs = run.Checkpoint;
                Retry(run, body);
                var cold = Continue(file, body, stairs);
                Walk(body, cold, via, true, true);
            }
            SinglePress(Path.Combine(directory.FullName,"one"),body);
            string save = Path.Combine(directory.FullName, "yard");
            var yard = Travel(save, body, true);
            Retry(yard, body);
            var reload = Continue(save, body, yard.Checkpoint);
            // Press and hold against the solid left jamb instead of entering 103.
            var driver = new RouteWalk(reload, Console.WriteLine);
            foreach (var t in new[] {new RouteWalk.Target("vestibule",15,.6f,3.65f),
                                     new RouteWalk.Target("side",0,.6f,3.65f)})
                foreach (float w in driver.Approach(t)) reload.Tick(0,w);
            reload.Look(180-reload.Yaw, 0);
            Tick(reload, 140, 1);
            Check(reload.At.Z > 4.5f && reload.At.Z < 4.7f && !reload.Visited103,
                  "Wall collision missing at 103: "+reload.At);
            Console.WriteLine("PASS jamb blocks capsule at "+reload.At);

            byte[] original=File.ReadAllBytes(save);
            original[10]^=1;
            File.WriteAllBytes(save, original);
            Check(!new RouteRun(save).Begin(true), "Checksum ignored");
            File.WriteAllBytes(save, new byte[8]);
            Check(!new RouteRun(save).Begin(true), "Truncated file accepted");
            Check(!new RouteSave(PointId.Stairs, new Feet(0,0,0), 0,0,false,1,1).Write(save), "Invalid point");
            Check(!new RouteSave(PointId.Yard, RouteRun.Yard, float.NaN,0,false,1,1).Write(save), "Bad angle");
            var failed = new RouteRun(Path.Combine(directory.FullName, "missing", "slot"));
            failed.Begin(false); failed.Loaded(body);
            Tick(failed, 483);
            Check(!failed.Stored && failed.CanRetry, "Disk failure lost the memory checkpoint");
            Retry(failed, body);
            Console.WriteLine($"PASS pause, retry, cold continue, slot validation, IO fallback. Checks={checks}");
        }
        finally { directory.Delete(true); }
    }
}
