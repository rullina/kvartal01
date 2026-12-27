using System;
using System.Collections.Generic;
using Kvartal.Actors.Civilian;
using Kvartal.Contracts;

static class Program
{
    static int checks, failed;

    static void Check(bool ok, string name)
    {
        ++checks;
        if (ok) return;
        ++failed;
        Console.WriteLine("FAIL " + name);
    }

    static Vec3 At(float x, float z) => new Vec3(x, 0, z);

    // Ticks until a plan is due; -1 if none within the limit.
    static float Due(CivilianMind mind, float limit, bool exposed = false)
    {
        for (float t = .02f; t <= limit; t += .02f)
            if (mind.Tick(.02f, exposed)) return t;
        return -1;
    }

    static void CheckInterruptions()
    {
        var mind = new CivilianMind(.5f);
        var origin = At(CivilianMind.Hearing, 0);
        mind.Hear(origin, Vec3.Zero);
        Check(!mind.Tick(.25f, false), "a shot at the hearing limit starts a reaction");
        mind.Hear(origin, Vec3.Zero);
        Check(mind.Tick(.25f, false), "sustained fire does not restart the delay");
        for (int attempt = 1; attempt <= 3; ++attempt)
        {
            mind.Go(true);
            mind.Blocked();
            Check(mind.State == CivilianState.Startled && !mind.Tick(.75f, true) && mind.Tick(.25f, true),
                "blocked path retries after a second, attempt " + attempt);
        }
        mind.Blocked();
        Check(mind.State == CivilianState.Hiding && Due(mind, 3, true) < 0, "failed retries stop safely");
        mind.Hear(origin, Vec3.Zero);
        Check(mind.Tick(.1f, true), "new gunfire wakes an exposed adult");
        mind.Blocked();
        Check(mind.Tick(1, false), "a fresh shot restores the retry budget");
        mind.Go(true);
        mind.Reset();
        mind.Arrived();
        mind.Blocked();
        Check(!mind.Alarmed && mind.Threat == Vec3.Zero && !mind.Tick(1, true),
            "restart discards the old route and ignores late path callbacks");
        mind.Hear(origin, Vec3.Zero);
        Check(!mind.Tick(.25f, false) && mind.Tick(.25f, false), "restart restores the initial delay");
        mind.Go(false);
        mind.Tick(CivilianMind.CalmAfter - 1, false);
        mind.Hear(origin, Vec3.Zero);
        Check(!mind.Tick(1, false) && mind.Alarmed, "a shot refreshes quiet time even behind cover");
    }

    static void CheckProgress()
    {
        var mind = new CivilianMind(0);
        mind.Hear(At(1, 2), Vec3.Zero);
        mind.Go(true);
        mind.TrackRoute(.1f, 2, false, 0);
        Check(mind.State == CivilianState.Startled, "losing the path far away triggers a retry");
        mind.Go(true);
        mind.TrackRoute(.1f, .08f, false, float.PositiveInfinity);
        Check(mind.State == CivilianState.Hiding, "path cleared inside arrival tolerance");
        mind.Go(true);
        mind.TrackRoute(.1f, 2, true, 3);
        mind.TrackRoute(1, 2, true, 2.98f);
        mind.TrackRoute(0, 2, false, 0);
        Check(mind.State == CivilianState.Fleeing, "brief queues and pauses preserve a route");
        mind.TrackRoute(.25f, 2, true, 2.96f);
        Check(mind.State == CivilianState.Startled, "jitter at a bottleneck does not mask a stall");
        mind.Go(true);
        for (int step = 0; step < 10; step++)
            mind.TrackRoute(.5f, 2, true, 4 - step * .1f);
        Check(mind.State == CivilianState.Fleeing, "a progressing detour can initially lead away");
        mind.TrackRoute(1.25f, 2, true, float.PositiveInfinity);
        Check(mind.State == CivilianState.Startled, "unknown remaining distance cannot stall forever");
        mind.Reset();
        mind.TrackRoute(1, 0, true, 0);
        Check(mind.State == CivilianState.Calm, "a canceled route cannot finish after reset");
    }

    static int Main()
    {
        CheckInterruptions();
        CheckProgress();
        var mind = new CivilianMind(.4f);
        Check(!mind.Tick(1, true) && mind.State == CivilianState.Calm, "calm adults do not plan");
        mind.Hear(At(40, 0), At(0, 0));
        Check(!mind.Alarmed, "a distant shot is not heard");
        mind.Hear(new Vec3(float.NaN, 0, 0), At(0, 0));
        Check(!mind.Alarmed, "a broken origin is ignored");
        mind.Hear(At(0, 0), new Vec3(float.NaN, 0, 0));
        Check(!mind.Alarmed, "a broken listener position is ignored");

        mind.Hear(At(5, 0), At(0, 0));
        Check(mind.State == CivilianState.Startled, "a near shot startles");
        Check(!mind.Tick(0, true), "pause preserves the reaction delay");
        float wait = Due(mind, 2);
        Check(wait >= .39f && wait <= .45f, "the reaction delay precedes the plan: " + wait);
        mind.Go(true);
        Check(mind.State == CivilianState.Fleeing, "moving means fleeing");

        mind.Hear(At(-5, 0), At(0, 0));
        Check(!mind.Tick(.02f, false), "replans are rate limited");
        mind.Hear(At(-5, 0), At(0, 0));
        float again = Due(mind, 1.2f);
        Check(again > .9f && again <= 1.05f, "a moved shooter replans after a second: " + again);
        mind.Go(true);
        mind.Arrived();
        Check(mind.State == CivilianState.Hiding, "arrival means hiding");
        Check(Due(mind, 3, true) < 0, "old fire does not move a hidden adult");
        mind.Hear(At(-5, 0), At(0, 0));
        Check(Due(mind, .5f) < 0, "a covered adult stays put under the same fire");
        Check(Due(mind, .5f, true) > 0, "an exposed adult moves again");
        mind.Go(false);
        Check(mind.State == CivilianState.Hiding, "staying means hiding");

        mind.Stumble();
        Check(mind.State == CivilianState.Startled && Due(mind, 1) > 0, "a fall is followed by a new plan");
        mind.Go(true);
        for (int i = 0; i < 31 * 50; ++i) mind.Tick(.02f, false);
        Check(mind.State == CivilianState.Calm, "quiet calms");
        Check(mind.Threat == Vec3.Zero, "quiet clears the remembered threat");
        mind.Stumble();
        Check(!mind.Alarmed, "a calm adult's fall is not an alarm");

        Check(Math.Abs(CivilianMind.LegDistance(At(0, 1), At(-2, 0), At(2, 0)) - 1) < 1e-4f, "leg middle");
        Check(Math.Abs(CivilianMind.LegDistance(At(5, 0), At(-2, 0), At(2, 0)) - 3) < 1e-4f, "leg end");
        Check(CivilianMind.LegDistance(At(0, 4), Vec3.Zero, Vec3.Up) == 4, "vertical leg uses flat distance");

        Vec3 self = At(0, 0), threat = At(3, 0);
        var none = new List<Vec3>();
        var refuges = new List<Refuge>
        {
            new Refuge(self, 0, 3, false),
            new Refuge(At(-3, 0), 3, 3, false),
            new Refuge(At(-1, 2), 4, 2.8f, true),
        };
        Check(CivilianMind.Choose(self, threat, refuges, none) == 2, "cover beats open distance");
        Check(CivilianMind.Choose(self, threat, refuges, new List<Vec3> { At(-1, 2.3f) }) == 1,
            "a taken refuge is skipped");
        refuges[2] = new Refuge(At(-1, 2), 4, .3f, true);
        Check(CivilianMind.Choose(self, threat, refuges, none) == 1, "no path past the shooter");
        Check(CivilianMind.Choose(self, threat, new List<Refuge> { new Refuge(self, 0, 3, true),
            new Refuge(At(-.5f, 0), .5f, 3, true) }, none) == 0, "no shuffling inside cover");

        var options = new[] { refuges[0], new Refuge(At(-6, 0), 6, 3, true) };
        Check(CivilianMind.Choose(self, threat, options, new[] { At(-6, .89f) }) == 0,
            "even excellent cover cannot override a reservation");
        Check(CivilianMind.Choose(self, threat, options, new[] { At(-6, .9f) }) == 1,
            "the exact spacing threshold is allowed");
        options[1] = new Refuge(At(12, 0), 12, 0, true);
        Check(CivilianMind.Choose(self, threat, options, none) == 0, "no crossing through the muzzle for cover");
        options[0] = new Refuge(self, 0, .5f, false);
        options[1] = new Refuge(At(-4, 0), 4, .5f, false);
        Check(CivilianMind.Choose(self, At(.5f, 0), options, none) == 1, "escape from a close shooter");
        options[1] = new Refuge(At(4, 0), 4, 0, true);
        Check(CivilianMind.Choose(self, At(.5f, 0), options, none) == 0, "no crossing a close shooter");
        options[0] = new Refuge(self, 0, 20, false);
        options[1] = new Refuge(At(-4, 0), 4, 20, false);
        Check(CivilianMind.Choose(self, At(20, 0), options, none) == 1,
            "a distant audible shot still prompts escape across open ground");

        Console.WriteLine($"{checks - failed}/{checks} civilian checks passed");
        return failed == 0 ? 0 : 1;
    }
}
