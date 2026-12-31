using System;
using Kvartal.Game.Checks;
using static Kvartal.Game.Checks.ReplayRoute;

static class RouteTests
{
    static int checks;
    static void Check(bool value)
    {
        checks++;
        if (!value) throw new Exception("fixture failed at check " + checks);
    }

    static void Reject(Action action)
    {
        try { action(); }
        catch (InvalidOperationException) { Check(true); return; }
        throw new Exception("accepted invalid route");
    }

    static Sample Fresh(int scene = 1) => new Sample
    {
        Scene = scene, Ready = true, Walking = true, Hp = 100, TargetHp = 100, Magazine = 8
    };

    static Command Repeat(ReplayRoute route, Sample s, int count = 3)
    {
        for (int i = 1; i < count; i++) Check(route.Step(s) == Command.None);
        return route.Step(s);
    }

    static ReplayRoute Start(bool resume)
    {
        var route = new ReplayRoute(resume);
        Check(Repeat(route, Fresh()) == (resume ? Command.Load : Command.None));
        return route;
    }

    static void Main()
    {
        var bad = Fresh();
        bad.Bullets = 1;
        Reject(() => Repeat(new ReplayRoute(false), bad));
        var stuck = Start(false);
        Reject(() => { for (int i = 0; i <= 900; ++i) stuck.Step(Fresh()); });
        Reject(() => Start(false).Step(Fresh(2)));
        // Keep every frame of the D10 preview and exit blend. Never infer readiness from parking.
        var r = Start(false);
        var s = Fresh();
        Check(r.Step(s) == Command.Forward);
        s.Walked = 3.4f;
        Check(r.Step(s) == Command.Interact);
        s.Driving = true;
        s.Ready = s.Walking = false;
        r.Step(s);
        Check(r.Current == Stage.Enter);
        s.Checkpoint = 1;
        r.Step(s);
        s.Remaining = 14;
        Check(r.Step(s) == Command.Forward);
        s.Speed = 3.7f;
        Check(r.Step(s) == Command.None);
        s.Remaining = 1.2f;
        Reject(() => r.Step(s));
        s.Driven = 14;
        Check(r.Step(s) == Command.Brake);
        s.Speed = .13f;
        Check(r.Step(s) == Command.Brake);
        s.Speed = .1f;
        Check(r.Step(s) == Command.Interact);
        s.Driving = false;
        s.Walking = true;
        s.Checkpoint = 2;
        s.Officers = 4;
        Check(r.Step(s) == Command.None);
        for (int i = 1; i < 230; i++) Check(r.Step(s) == Command.None);
        Check(r.Current == Stage.Exit && r.Frames == 230);
        s.Ready = true;
        Check(r.Step(s) == Command.Save);
        Check(r.Frames == 0);
        s.ToLine = 3;
        s.AimError = 60;
        Check(r.Step(s) == Command.Look);
        s.AimError = 0;
        Check(r.Step(s) == Command.Forward);
        s.ToLine = .3f;
        r.Step(s);
        Check(Repeat(r, s) == Command.None);
        Check(r.Current == Stage.AimPlate);
        s.Drawn = true;
        Check(r.Step(s) == Command.Fire);
        s.Shots = s.Hits = 1;
        s.Magazine--;
        s.TargetHp = 75;
        r.Step(s);
        Check(r.Current == Stage.HitPlate);
        s.Checkpoint = 3;
        s.TargetHp = 100;
        r.Step(s);
        Check(r.Current == Stage.HitPlate);
        s.TargetHp = 75;
        r.Step(s);
        s.WaitingForTrigger = true;
        Check(Repeat(r, s, 14) == Command.None);
        s.WaitingForTrigger = false;
        Check(r.Step(s) == Command.Fire);
        s.Shots = 2;
        s.Magazine--;
        s.Broken = true;
        r.Step(s);
        Check(r.Current == Stage.Shatter);
        s.Shards = 4;
        r.Step(s);
        Check(r.Current == Stage.Shatter);
        s.PaneHit = true;
        r.Step(s);
        Check(r.Current == Stage.ReturnFire);
        s.Alert = true;
        s.Hp = 88;
        Check(r.Step(s) == Command.None);
        s.Damaged = true;
        Check(r.Step(s) == Command.None);
        s.Replies = 1;
        Check(r.Step(s) == Command.None);
        s.PoliceHit = true;
        Check(r.Step(s) == Command.Reset);
        Repeat(r, Fresh());
        Check(r.Current == Stage.ReloadScene);
        bad = Fresh(2);
        bad.Walked = 4;
        Reject(() => r.Step(bad));
        r.Step(Fresh(2));
        Check(r.Current == Stage.Restarted);
        var restored = Fresh(3);
        restored.Officers = 4;
        Reject(() => Repeat(Start(true), restored));
        restored.Checkpoint = 2;
        restored.ToLine = 3;
        Reject(() => Repeat(Start(true), restored));
        restored.ToLine = .1f;
        r = Start(true);
        restored.Officers = 3;
        Repeat(r, restored);
        Check(r.Current == Stage.LoadScene);
        restored.Officers = 4;
        r.Step(restored);
        Check(r.Current == Stage.Resumed);
        Console.WriteLine($"{checks} replay fixture assertions passed");
    }
}
