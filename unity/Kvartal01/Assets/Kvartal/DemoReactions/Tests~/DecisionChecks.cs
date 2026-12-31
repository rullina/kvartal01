using System;
using System.Collections.Generic;
using Kvartal.Contracts;
using Kvartal.DemoReactions;

static class DecisionChecks
{
    public static void Run(Action<bool, string> check)
    {
        var home = Vec3.Zero;
        var clue = new Vec3(1, 1.6f, -6);
        var shelter = Vec3.Right;
        bool open = true;
        SwatTactics Spawn() => new SwatTactics(home, Vec3.Forward, shelter, (_, __) => open);
        var officer = Spawn();
        var changes = new List<SwatDecision>();
        officer.Changed += (from, to, why) =>
        {
            if (from == to || string.IsNullOrWhiteSpace(why)) throw new Exception("invalid decision record");
            changes.Add(to);
        };
        Vec3 at = home;
        void Tick(int count, Vec3? seen = null)
        {
            for (int i = 0; i < count; i++) officer.Advance(.02, at, seen, false, false);
        }
        void Arrive()
        {
            at = officer.Goal;
            officer.Arrive();
        }

        Tick(31);
        check(officer.Decision == SwatDecision.Patrol && !officer.Alert && officer.Goal == Vec3.Forward * 2,
            "bound patrol leaves home without acquiring a target");
        Arrive();
        Tick(31);
        check(officer.HasGoal && officer.Goal == home && changes.Count == 0, "patrol returns without spamming transitions");
        Arrive();
        check(!officer.Hear(at, Vec3.Right * 28.01f, "rifle", 28) &&
            !officer.Hear(at, clue, "swat", 28) && !officer.Hear(at, clue, "police", 28) &&
            !officer.Hear(at, Vec3.PositiveInfinity, "rifle", 28) && !officer.Alert, "reject remote, friendly and invalid noise");
        check(officer.Hear(at, Vec3.Right * 28, "rifle", 28) && officer.Goal == shelter,
            "hearing includes range boundary and sends officer to assigned cover");
        officer.Hear(at, clue, "rifle", 28);
        Arrive();
        Tick(185);
        check(officer.Decision == SwatDecision.Investigate && officer.HasGoal &&
            officer.Goal == clue.WithY(0) && !officer.TryRound(true, true), "approach noise without blind fire");
        Arrive();
        Tick(5);
        check(officer.Decision == SwatDecision.Search && officer.Scanning && officer.LastKnown == clue,
            "inspect the sound location, retain only the original clue");
        var sight = new Vec3(2, 1.6f, -3);
        officer.Hear(at, Vec3.Right, "rifle", 28);
        Tick(1, sight);
        check(officer.Peeking && officer.LastKnown == sight && !officer.TryRound(true, true),
            "sight takes priority and starts a reaction delay");
        Tick(12, sight);
        check(officer.TryRound(true, true), "fresh sight opens burst");
        Tick(12);
        check(!officer.TryRound(true, true) && officer.LastKnown == sight, "lost sight cancels burst and freezes evidence");
        Tick(55);
        check(officer.Decision == SwatDecision.Search && officer.Goal == sight.WithY(0), "search uses last seen ground point");
        Tick(650);
        check(!officer.Alert && officer.Decision == SwatDecision.Patrol && !officer.LastKnown.HasValue &&
            !officer.TryRound(true, true), "stale evidence expires even if blocked");
        check(changes.Contains(SwatDecision.Investigate) && changes.Contains(SwatDecision.Search) &&
            changes.Contains(SwatDecision.Peek) && changes[changes.Count - 1] == SwatDecision.Patrol,
            "transitions carry reasons, including expiry");

        officer = Spawn();
        at = home;
        officer.Hear(home, clue, "rifle", 28);
        Arrive();
        for (int i = 0; i < 24; ++i)
        {
            officer.Hear(at, clue, "rifle", 28);
            Tick(10);
        }
        check(officer.Decision == SwatDecision.Investigate && officer.HasGoal && officer.Goal == clue.WithY(0),
            "repeated gunfire at the same point does not restart the investigation timer");
        var second = new Vec3(-2, 1.6f, -5);
        officer.Hear(at, second, "rifle", 28);
        Tick(1);
        check(officer.Goal == second.WithY(0) && officer.LastKnown == second,
            "a different shot updates the investigation without waiting again");

        officer = Spawn();
        at = home;
        Tick(1, sight);
        check(officer.Decision == SwatDecision.Cover && officer.Goal == shelter, "sight alone starts a response");
        Arrive();
        int shots = 0;
        for (int i = 0; i < 300 && officer.Decision != SwatDecision.Flank; i++)
        {
            Tick(1, sight);
            if (officer.HasGoal && officer.Decision == SwatDecision.Cover) Arrive();
            if (officer.TryRound(true, true)) shots++;
        }
        var lane = (sight.WithY(0) - at).Normalized();
        check(shots == 6 && officer.Decision == SwatDecision.Flank &&
            Math.Abs((officer.Goal - at).Dot(lane.CrossUp())) > 2.9, "two bursts then a lateral flank");
        Arrive();
        officer.Damage(195, null);
        Tick(1, sight);
        check(officer.Decision == SwatDecision.Retreat && officer.Goal.DistanceTo(sight) > at.DistanceTo(sight)
            && !officer.TryRound(true, true), "35 percent HP triggers withdrawal away from known danger");
        Arrive();
        Tick(150, sight);
        check(officer.Decision == SwatDecision.Retreat && officer.CrouchWanted && !officer.HasGoal,
            "wounded officer holds fallback after checking the lane instead of running back to the threat");
        officer.Advance(.02, at, clue, true, false);
        check(officer.Decision == SwatDecision.Down && !officer.HasGoal && officer.LastKnown == sight,
            "down cancels movement and rejects visual samples");
        Tick(710);
        check(!officer.Alert, "recovery never refreshes evidence on its own");
        officer.Damage(200, null);
        Tick(200, sight);
        check(officer.Decision == SwatDecision.Dead && !officer.Alert && !officer.HasGoal &&
            !officer.Hear(at, clue, "rifle", 28), "no movement, hearing or reacquisition after death");
        officer = Spawn();
        open = false;
        officer.Damage(200, null);
        Tick(1, sight);
        check(officer.Decision == SwatDecision.Cover && officer.Goal == shelter && !officer.CrouchWanted,
            "blocked withdrawal retains assigned cover without claiming arrival");

        open = true;
        officer = Spawn();
        at = home;
        Tick(1, sight);
        Arrive();
        Tick(60, sight);
        check(officer.TryRound(true, true), "initial peek fires");
        Tick(1);
        Tick(1, second);
        check(!officer.TryRound(true, true), "same-peek reacquisition cannot reuse the old shot");
        Tick(10, second);
        check(officer.Peeking && officer.LastKnown == second && officer.TryRound(true, true),
            "reacquisition during a peek starts a fresh delayed burst");

        int rays = 0;
        bool laneOpen = false;
        officer = new SwatTactics(home, Vec3.Forward, shelter, (_, __) => true,
            (_, __) => { rays++; return laneOpen; });
        Vec3? Look(Vec3 candidate) => officer.Look(home, Vec3.Forward, candidate, 18, 65);
        check(!Look(Vec3.Back).HasValue && !Look(Vec3.Forward * 18.01f).HasValue &&
            !Look(Vec3.Zero).HasValue && !Look(Vec3.PositiveInfinity).HasValue && rays == 0,
            "reject rear, distant, zero and invalid sight before probing the world");
        check(!Look(Vec3.Forward).HasValue && rays == 1 && !officer.Alert,
            "wall rejects sight without storing the target");
        laneOpen = true;
        check(Look(Vec3.Forward * 18) == Vec3.Forward * 18 &&
            !Look(Vec3.Forward.RotatedAroundY(66 * Math.PI / 180)).HasValue &&
            Look(Vec3.Forward.RotatedAroundY(64 * Math.PI / 180)).HasValue,
            "18 m sight limit and 65 degree half cone");

        at = home;
        officer.Impact(at, Vec3.Up, "rifle");
        check(!officer.Alert, "surface impact never supplies shooter coordinates");
        Tick(1, sight);
        Arrive();
        officer.Impact(at, at + Vec3.Up, "rifle");
        Tick(50);
        check(officer.CrouchWanted && officer.LastKnown == sight, "nearby shot extends shelter without revealing target");
        Tick(27);
        check(officer.Peeking, "pressure does not indefinitely suppress peeking");

        // An unobstructed eye alone cannot authorize a blocked muzzle. After two denials
        // the only clear angle is to the right of the officer in Contracts coordinates.
        officer = new SwatTactics(home, Vec3.Forward, home, (_, __) => true, (from, _) => from.X > 1);
        at = home;
        var front = new Vec3(0, 1.6f, -6);
        for (int i = 0; i < 250 && officer.Decision != SwatDecision.Flank; i++)
        {
            Tick(1, front);
            if (officer.HasGoal && officer.Decision == SwatDecision.Cover) Arrive();
            if (officer.RoundDue && officer.TryRound(true, false)) throw new Exception("fired through cover");
        }
        check(officer.Decision == SwatDecision.Flank && officer.Goal.X > 1 && officer.Rounds == 30,
            "two denied peeks select the clear flank and consume no rounds");

        officer = new SwatTactics(home, Vec3.Forward, home, (_, __) => true, (from, _) => from.X < 0);
        officer.Damage(200, null);
        Tick(1, front);
        check(officer.Decision == SwatDecision.Retreat && officer.Goal.X > 0 &&
            officer.Goal.DistanceTo(front) > at.DistanceTo(front), "prefer a concealed retreat over an open escape");

        officer = Spawn();
        shots = 0;
        for (int i = 0; i < 2400 && officer.Decision != SwatDecision.Reload; i++)
        {
            Tick(1, front);
            if (officer.HasGoal) Arrive();
            if (officer.TryRound(true, true)) shots++;
        }
        check(shots == 30 && officer.Rounds == 0 && officer.Decision == SwatDecision.Reload && officer.CrouchWanted,
            "reload only after 30 actual shots");
        Tick(119, front);
        check(officer.Rounds == 0 && !officer.TryRound(true, true), "no early reload or shot");
        Tick(2);
        check(officer.Rounds == 30 && !officer.TryRound(true, true), "reload completes after 2.4 s without blind fire");
    }
}
