using System;
using Kvartal.Contracts;
using Kvartal.DemoReactions;

static class FootingChecks
{
    public static void Run(Action<bool, string> check)
    {
        var push = new Vec3(0, -.1f, 1);
        var feet = new Footing();
        check(feet.Hit("torso", 25, true, push) == HitReaction.Flinch && !feet.Stumbling, "one plate hit only flinches");

        // Automatic fire at 10 rounds per second.
        int rounds = 1;
        HitReaction last = HitReaction.Flinch;
        bool stumbled = false;
        while (last != HitReaction.Fall && rounds < 20)
        {
            for (int i = 0; i < 6; ++i) feet.Step(1.0 / 60);
            last = feet.Hit("torso", 25, true, push);
            stumbled |= last == HitReaction.Stumble && feet.Drift.Z > 0 && feet.Drift.Y == 0;
            rounds++;
        }
        check(rounds == 5 && stumbled, "a long plate series stumbles, then drops");

        feet.Reset();
        for (int i = 0; i < 12; ++i)
        {
            check(feet.Hit("torso", 25, true, push) == HitReaction.Flinch, "slow plate hit " + i);
            for (int tick = 0; tick < 60; ++tick) feet.Step(1.0 / 60);
        }

        feet.Reset();
        check(feet.Hit("head", 25, true, push) == HitReaction.Fall, "a head hit drops");
        feet.Reset();
        check(feet.Hit("arm", 50, true, push) == HitReaction.Fall, "a heavy hit drops");
        feet.Reset();
        check(feet.Hit("leg", 25, true, push) == HitReaction.Flinch &&
            feet.Hit("leg", 25, true, push) == HitReaction.Stumble &&
            feet.Hit("leg", 25, true, push) == HitReaction.Fall, "quick leg hits take the feet away");
        feet.Reset();
        check(feet.Hit("torso", 25, false, push) == HitReaction.Flinch &&
            feet.Hit("torso", 25, false, push) == HitReaction.Stumble &&
            feet.Hit("torso", 25, false, push) == HitReaction.Fall, "no plate, three quick rounds drop");

        feet.Reset();
        feet.Hit("leg", 25, true, push);
        feet.Hit("leg", 25, true, push);
        feet.Step(.01);
        check(feet.SwayYaw != 0, "unsteady aim sways");
        int ticks = 0;
        while (feet.Stumbling && ticks < 600) { feet.Step(1.0 / 60); ticks++; }
        check(ticks > 30 && ticks < 120 && feet.Drift == Vec3.Zero, "footing recovers within two seconds");
        feet.Stand();
        check(!feet.Stumbling && feet.Load == Footing.Shaken, "shaken after getting up");
        feet.Step(2);
        check(feet.Load == 0 && feet.SwayYaw == 0, "steady again");

        // Flat floor at 0 and a wall that fills x >= 1.
        bool Floor(Vec3 above, out float height) { height = 0; return true; }
        bool Free(Vec3 at) => at.X < .76f;
        bool Reach(Vec3 from, Vec3 to) => (from.X < 1) == (to.X < 1) && to.X < 1;
        check(StandSpot.TryFind(new Vec3(0, .2f, 0), Floor, Free, Reach, out var spot) &&
            spot == Vec3.Zero, "stands up where he lies");
        check(StandSpot.TryFind(new Vec3(.95f, .2f, 0), Floor, Free, Reach, out spot) &&
            spot.X < .76f && spot.Y == 0 && spot.DistanceTo(new Vec3(.95f, 0, 0)) <= .5f, "steps clear of the wall");
        check(!StandSpot.TryFind(new Vec3(9, .2f, 0), Floor, Free, Reach, out spot), "no spot reports failure");
    }
}
