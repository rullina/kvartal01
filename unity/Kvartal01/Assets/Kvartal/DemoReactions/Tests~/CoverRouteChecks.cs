using System;
using System.Collections.Generic;
using Kvartal.Contracts;
using Kvartal.DemoReactions;

// Segment vs. boxes expanded for the officer. Thin walls must block even between grid points.
static class CoverRouteChecks
{
    static bool Intersects(float a, float b, float min, float max, ref float enter, ref float exit)
    {
        if (a == b) return a >= min && a <= max;
        float t1 = (min - a) / (b - a), t2 = (max - a) / (b - a);
        enter = Math.Max(enter, Math.Min(t1, t2));
        exit = Math.Min(exit, Math.Max(t1, t2));
        return enter <= exit;
    }

    public static void Run(Action<bool, string> check)
    {
        var boxes = new List<(float left, float right, float near, float far)>();
        int probes = 0;
        bool Clear(Vec3 a, Vec3 b)
        {
            probes++;
            foreach (var box in boxes)
            {
                float enter = 0, exit = 1;
                if (Intersects(a.X, b.X, box.left - .24f, box.right + .24f, ref enter, ref exit)
                    && Intersects(a.Z, b.Z, box.near - .24f, box.far + .24f, ref enter, ref exit))
                    return false;
            }
            return true;
        }

        const float dt = 1f / 60;
        var route = new CoverRoute(Clear);
        var at = Vec3.Zero;
        var goal = new Vec3(.07f, 0, 8.13f);
        bool Walk()
        {
            for (int i = 0; i < 600; i++)
            {
                if (!route.TryWaypoint(at, goal, dt, out var next) || !Clear(at, next)) return false;
                var delta = next - at;
                at += delta.Normalized() * Math.Min(.055f, delta.Length);
                if (at.DistanceTo(goal) <= CoverRoute.Arrival) return true;
            }
            return false;
        }

        check(route.TryWaypoint(at, goal, dt, out var direct) && direct == goal, "clear route to exact cover");
        boxes.Add((-1.765f, 1.765f, 2.21f, 3.79f));
        check(route.TryWaypoint(at, goal, dt, out var detour) && !Clear(at, goal) && Clear(at, detour) && Math.Abs(detour.X) > 1,
            "a car blocks the cached leg and forces a detour");
        at = detour * .15f;
        float side = Math.Sign(detour.X);
        boxes.Add(side < 0 ? (-7, 0, 1.8f, 1.85f) : (0, 7, 1.8f, 1.85f));
        check(!Clear(at, detour) && route.TryWaypoint(at, goal, dt, out var alternate)
            && alternate.X * side < 0 && Walk(), "wall blocks the chosen side mid-run, opposite route reaches cover");

        at = Vec3.Zero;
        boxes.Clear();
        boxes.Add((-8, .8f, 2.15f, 2.2f));
        boxes.Add((-.8f, 8, 5.35f, 5.4f));
        check(Walk(), "staggered walls require turns on both sides");
        at = Vec3.Zero;
        boxes.Clear();
        boxes.Add((-100, 100, 4, 4.01f));
        probes = 0;
        check(!route.TryWaypoint(at, goal, dt, out _) && probes < 5000, "bounded search rejects a sealed passage");
        int before = probes;
        for (int i = 0; i < 20; ++i) route.TryWaypoint(at, goal, dt, out _);
        check(probes == before, "no search each fixed tick when unreachable");
        boxes.Clear();
        for (int i = 0; i < 15; ++i) route.TryWaypoint(at, goal, dt, out _);
        check(Walk(), "reopened passage recovers without a new command");

        at = Vec3.Zero;
        boxes.Add((-1, 1, 8, 9));
        check(!route.TryWaypoint(at, goal, dt, out _), "occupied destination is unreachable");
        boxes.Clear();
        route.Reset();
        check(route.TryWaypoint(at, goal, dt, out direct) && direct == goal, "reset clears retry delay");
        boxes.Add((-1, 1, -1, 1));
        check(!route.TryWaypoint(at, goal, dt, out _), "no sweep out of an initial overlap");

        boxes.Clear();
        at = new Vec3(0, 2, 6);
        var clue = new Vec3(0, 3.6f, 3);
        probes = 0;
        check(route.TryApproach(at, clue, out goal) && goal == clue.WithY(at.Y) && probes == 1,
            "a free clue needs one occupancy probe at walking height");

        boxes.Add((-1.765f, 1.765f, 2.21f, 3.79f));
        check(!route.TryWaypoint(at, clue, dt, out _), "a parked Niva still blocks exact cover");
        check(route.TryApproach(at, clue, out goal) && goal == new Vec3(0, 2, 4.5f) && Walk(),
            "search reaches the nearest free ring on the officer's side of the Niva");
        at = new Vec3(0, 2, 0);
        check(route.TryApproach(at, clue, out goal) && goal == new Vec3(0, 2, 1.5f) && Walk(),
            "approaching the same clue from the opposite side changes the stopping point");

        boxes.Clear();
        boxes.Add((-.08f, .08f, 2, 4));
        at = Vec3.Zero;
        check(route.TryApproach(at, clue, out goal) && Math.Abs(goal.X) > .32f
            && Math.Abs(goal.DistanceTo(clue.WithY(at.Y)) - .5f) < .0001f
            && route.TryApproach(at, clue, out var repeated) && repeated == goal && Walk(),
            "a wall across the first sample gives a repeatable sideways approach and a safe detour");

        boxes.Clear();
        boxes.Add((-4, 4, -1, 5.5f));
        at = new Vec3(0, 2, -2);
        check(route.TryApproach(at, clue, out goal) && goal.DistanceTo(new Vec3(0, 2, 6)) < .0001f,
            "the only free sample on the far side of the outer ring remains eligible");
        boxes.Add((-4, 4, 5.5f, 7));
        probes = 0;
        check(!route.TryApproach(at, clue, out goal) && goal == at && probes <= 1 + 6 * 8,
            "a fully occupied search area stops at six rings without issuing a move");
        probes = 0;
        check(!route.TryApproach(at, Vec3.PositiveInfinity, out _)
            && !route.TryApproach(new Vec3(float.NaN, 0, 0), clue, out _) && probes == 0,
            "invalid search coordinates never reach the physics probe");

        // Issue 6. Exercise the live controller and route as one loop. Never simulate
        // arrival at a blocked point or clear an occupied marker for the controller.
        bool FindPost(int parkedAt, int clearAt)
        {
            boxes.Clear();
            var post = new Vec3(0, 0, 8);
            at = Vec3.Zero;
            bool See(Vec3 from, Vec3 to)
            {
                foreach (var car in boxes)
                {
                    float enter = 0, exit = 1;
                    if (Intersects(from.X, to.X, car.left, car.right, ref enter, ref exit)
                        && Intersects(from.Z, to.Z, car.near, car.far, ref enter, ref exit)
                        && Intersects(from.Y, to.Y, .27f, 1.45f, ref enter, ref exit)) return false;
                }
                return true;
            }
            var unit = new SwatTactics(at, Vec3.Back, post, Clear, See);
            unit.Hear(at, new Vec3(0, 1.59f, 12), "rifle", 28);
            for (int i = 0; i < 420; i++)
            {
                if (i == parkedAt) boxes.Add((-1.765f, 1.765f, 7.21f, 8.79f));
                if (i == clearAt) boxes.Clear();
                unit.Advance(dt, at, null, false, false);
                if (unit.Decision != SwatDecision.Cover || !unit.HasGoal) return false;
                if (at.DistanceTo(unit.Goal) <= CoverRoute.Arrival)
                {
                    unit.Arrive();
                    var eye = unit.LastKnown.Value;
                    return unit.CrouchWanted && Clear(at, at) &&
                        (clearAt >= 0 ? at.DistanceTo(post) <= .02f :
                            at.DistanceTo(post) is >= 1 and <= 4.02f &&
                            !See(at + Vec3.Up * 1.15f, eye) && See(at + Vec3.Up * 1.62f, eye));
                }
                if (!unit.TryWaypoint(at, dt, out var next)) continue;
                if (!Clear(at, next)) return false;
                var delta = next - at;
                at += delta.Normalized() * Math.Min(.055f, delta.Length);
            }
            return false;
        }
        var parked = FindPost(0, -1);
        var moving = FindPost(40, -1);
        var brief = FindPost(0, 18);
        check(FindPost(0, 95), "departing vehicle exposes fallback and restores assigned cover");
        Console.WriteLine($"Issue 6 parked={parked} moving={moving} brief={brief}");
        check(parked, "occupied marker selects an accessible alternative");
        check(moving, "vehicle parking during travel invalidates the cached goal");
        check(brief, "short obstruction preserves exact authored post");

        boxes.Clear();
        boxes.Add((-30, 30, 3, 3.1f));
        var sealedPost = new SwatTactics(Vec3.Zero, Vec3.Back, new Vec3(0, 0, 8), Clear, (_, __) => true);
        var eyePoint = new Vec3(0, 1.6f, 12);
        sealedPost.Hear(Vec3.Zero, eyePoint, "rifle", 28);
        for (int i = 0; i < 120 && sealedPost.Decision == SwatDecision.Cover; i++)
        {
            sealedPost.Advance(dt, Vec3.Zero, null, false, false);
            if (sealedPost.TryWaypoint(Vec3.Zero, dt, out _)) throw new Exception("walked through wall");
            if (i == 89) check(sealedPost.Decision == SwatDecision.Cover && !sealedPost.CrouchWanted,
                "sealed route preserves the existing 1.5 s reopening window");
        }
        check(sealedPost.Decision == SwatDecision.Flank && Clear(Vec3.Zero, sealedPost.Goal) &&
            sealedPost.LastKnown == eyePoint && !sealedPost.CrouchWanted,
            "a permanently sealed post permits local repositioning without pretending to arrive");
    }
}
