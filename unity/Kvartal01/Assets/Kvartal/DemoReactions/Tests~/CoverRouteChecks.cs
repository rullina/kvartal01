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
    }
}
