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

    static int Main()
    {
        var mind = new CivilianMind(.4f);
        Check(!mind.Tick(1, true) && mind.State == CivilianState.Calm, "calm adults do not plan");
        mind.Hear(At(40, 0), At(0, 0));
        Check(!mind.Alarmed, "a distant shot is not heard");
        mind.Hear(new Vec3(float.NaN, 0, 0), At(0, 0));
        Check(!mind.Alarmed, "a broken origin is ignored");

        mind.Hear(At(5, 0), At(0, 0));
        Check(mind.State == CivilianState.Startled, "a near shot startles");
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
        mind.Stumble();
        Check(!mind.Alarmed, "a calm adult's fall is not an alarm");

        Check(Math.Abs(CivilianMind.LegDistance(At(0, 1), At(-2, 0), At(2, 0)) - 1) < 1e-4f, "leg middle");
        Check(Math.Abs(CivilianMind.LegDistance(At(5, 0), At(-2, 0), At(2, 0)) - 3) < 1e-4f, "leg end");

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

        Console.WriteLine($"{checks - failed}/{checks} civilian checks passed");
        return failed == 0 ? 0 : 1;
    }
}
