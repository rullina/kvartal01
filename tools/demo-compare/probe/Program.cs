using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Kvartal.DemoCompare.BackendArsa;
using Kvartal.DemoCompare.BackendOpen;
using Kvartal.DemoCompare.Contracts;

// Usage: Probe <folder with the pinned Open Delirium++ library, or "-" for ARSA only> [layout]
// The ARSA bridge is found by the normal native library search path.
// Layout "sandbox" checks only the room's settings, damage and car.
var sdk = args[0] == "-" ? null : new OpenSdk(Path.Combine(args[0], OpenSdk.FileName));
if (args.Length > 1 && args[1] == "sandbox")
{
    Sandbox.Run(sdk, Failures);
    sdk?.Dispose();
    Console.WriteLine(Failures.Count == 0 ? "\nPASS" : "\nFAIL " + Failures.Count);
    return Failures.Count == 0 ? 0 : 1;
}
foreach (var engine in sdk == null ? new[] { "arsa" } : new[] { "arsa", "open" })
{
    DemoSession New(out IRoomBackend backend)
    {
        backend = engine == "arsa" ? new ArsaBackend() : new OpenBackend(sdk);
        var session = new DemoSession(backend);
        var init = session.Init(new SessionConfig(60, 0, "flat-lab",
            engine == "arsa" ? ArsaBackend.Standard : OpenBackend.Lead, "probe"));
        if (!init.Ok) throw new InvalidOperationException(engine + " init: " + init.Reason);
        return session;
    }
    Vec3[] Read(DemoSession s)
    {
        var reply = s.Snapshot(out var snapshot);
        if (!reply.Ok) throw new InvalidOperationException(reply.Reason);
        return snapshot.Parts.Select(p => p.Position).ToArray();
    }
    float Distance(Vec3 a, Vec3 b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) + (a.Z - b.Z) * (a.Z - b.Z));
    float Top(Vec3[] p) => p.Max(v => v.Y);
    float Drift(Vec3[] a, Vec3[] b) => Enumerable.Range(0, a.Length).Max(i => Distance(a[i], b[i]));
    Vec3[] Run(DemoSession s, int steps, Action<int> each = null)
    {
        for (int i = 0; i < steps; i++)
        {
            var r = s.Step(s.Tick + 1);
            if (!r.Ok) throw new InvalidOperationException(r.Reason);
            each?.Invoke(i);
        }
        return Read(s);
    }

    // Standing with no input: the control run.
    var control = New(out _);
    var start = Read(control);
    var frames = new List<Vec3[]>();
    var rest = Run(control, 600, _ => frames.Add(Read(control)));
    Console.WriteLine($"\n== {engine}: {start.Length} parts, top {Top(start):F2} m at start, {Top(rest):F2} m after 10 s idle, max idle drift {Drift(start, rest):F3} m");
    if (args.Length > 1)
        for (int i = 0; i < start.Length; i++)
            Console.WriteLine($"   part {i}: ({start[i].X:F2}, {start[i].Y:F2}, {start[i].Z:F2})");
    control.Dispose();

    // One straight shot through every part from the front (+Z), at room strengths.
    float[] strengths = engine == "arsa" ? new[] { 44f, 62f, 190f } : new[] { 42f, 44f, 62f };
    Console.WriteLine("strength | aimed part -> hit part | part moved 0.5 s | lowest top in 10 s | top at 10 s");
    var seen = new HashSet<(float, int)>();
    foreach (var strength in strengths)
    foreach (var aimed in Enumerable.Range(0, start.Length))
    {
        var session = New(out var backend);
        var before = Read(session);
        var at = before[aimed];
        var reply = session.Contact(new ContactCommand(session.Epoch, session.Tick, 1,
            new Vec3(at.X, at.Y, at.Z + 3), new Vec3(at.X, at.Y, at.Z - 3), strength));
        if (!reply.Ok) { Console.WriteLine($"{strength,8} | {aimed,2} -> {reply.Status}: {reply.Reason}"); session.Dispose(); continue; }
        var hit = reply.Event.Value.PartId;
        if (!seen.Add((strength, hit))) { session.Dispose(); continue; }
        float lowest = float.MaxValue, moved = 0;
        var end = Run(session, 600, i =>
        {
            var now = Read(session);
            lowest = Math.Min(lowest, Top(now));
            if (i == 29) moved = Distance(now[hit], frames[29][hit]);
        });
        Console.WriteLine($"{strength,8} | {aimed,2} -> {hit,2}             | {moved,14:F3} m | {lowest,16:F2} m | {Top(end):F2} m");
        session.Dispose();
    }

    // Miss leaves the pose untouched; reset repeats the same result; repeated commands are refused.
    var s = New(out var room);
    var miss = s.Contact(new ContactCommand(0, 0, 1, new Vec3(2, 1.3f, 3), new Vec3(2, 1.3f, -3), 44));
    var afterMiss = Run(s, 60);
    Check(miss.Status == Status.Miss && Drift(afterMiss, frames[59]) < 1e-4f, "miss changes nothing");
    s.Reset();
    var chest = new ContactCommand(s.Epoch, 0, 1, new Vec3(0, 1.3f, 3), new Vec3(0, 1.3f, -3), 62);
    var first = s.Contact(chest);
    Check(first.Ok && s.Contact(chest).Status == Status.Invalid, "repeated command refused");
    var one = Run(s, 180);
    s.Reset();
    s.Contact(new ContactCommand(s.Epoch, 0, 1, chest.From, chest.To, 62));
    var two = Run(s, 180);
    Check(Drift(one, two) < 1e-4f, $"reset replays the same hit (difference {Drift(one, two):F4} m)");

    // Grab the chest, pull 1 m sideways for 2 s, release.
    s.Reset();
    var home = Read(s);
    var grab = room.BeginGrab(new Vec3(0, 1.3f, 3), new Vec3(0, 1.3f, -3));
    bool grabbed = grab.Ok;
    Vec3[] pulled = home;
    if (grabbed)
    {
        var p = grab.Event.Value.Point.Value;
        var part = grab.Event.Value.PartId;
        room.MoveGrab(new Vec3(p.X + 1, p.Y, p.Z));
        pulled = Run(s, 120);
        Console.WriteLine($"   grabbed part {part}: moved {pulled[part].X - home[part].X:F2} m toward a 1 m target");
        Check(room.EndGrab().Ok, "grab released");
        Run(s, 120);
    }
    Check(grabbed, "grab starts" + (grabbed ? "" : ": " + grab.Reason));
    s.Dispose();

    // The room's torso impulse for plate and vest: one hit, then a 15-round burst at 10 shots a second.
    int chestPart = engine == "arsa" ? 2 : 10;
    Console.WriteLine("torso strength | single: lowest top | burst: hits landed before the fall");
    foreach (var strength in new[] { 44f, 50f, 62f, 70f, 80f, 100f })
    {
        var line = $"{strength,14} |";
        foreach (var shots in new[] { 1, 15 })
        {
            var session = New(out var backend);
            var arsa = backend as ArsaBackend;
            var open = backend as OpenBackend;
            float lowest = float.MaxValue;
            int landed = 0, fellAfter = 0, fired = 0;
            Run(session, 60);
            for (int i = 0; i < 600; i++)
            {
                if (fired < shots && i % 6 == 0)
                {
                    var c = Read(session)[chestPart];
                    Vec3 from = new(c.X, c.Y, c.Z + 3), to = new(c.X, c.Y, c.Z - 3);
                    var probe = backend.Probe(from, to);
                    fired++;
                    if (probe.Ok)
                    {
                        var command = new ContactCommand(session.Epoch, session.Tick, fired, from, to, strength);
                        var at = probe.Event.Value.Point.Value;
                        var hit = arsa != null ? arsa.Strike(command, chestPart, at) : open.Strike(command, chestPart, at);
                        if (hit.Ok) landed++;
                    }
                }
                Run(session, 1);
                var top = Top(Read(session));
                lowest = Math.Min(lowest, top);
                if (top < 1f && fellAfter == 0) fellAfter = landed;
            }
            line += shots == 1 ? $" {lowest,18:F2} |" : $" {(fellAfter == 0 ? "stays up" : fellAfter.ToString())} of {landed}";
            session.Dispose();
        }
        Console.WriteLine(line);
    }
}
Sandbox.Run(sdk, Failures);
sdk?.Dispose();
Console.WriteLine(Failures.Count == 0 ? "\nPASS" : "\nFAIL " + Failures.Count);
return Failures.Count == 0 ? 0 : 1;

static void Check(bool ok, string what)
{
    Console.WriteLine($"   {(ok ? "ok  " : "FAIL")} {what}");
    if (!ok) Failures.Add(what);
}

partial class Program { static readonly List<string> Failures = new(); }
