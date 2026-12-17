using System;
using System.Collections.Generic;

namespace Kvartal.Route
{
    // Test driver shared by the standalone PhysX runner and --verify-route in
    // the Win64 player. It can only issue mouse turns, W and key releases.
    public sealed class RouteWalk
    {
        public readonly struct Target
        {
            public readonly string Name;
            public readonly Feet At;
            public Target(string name, float x, float y, float z)
            {
                Name = name; At = new Feet(x, y, z);
            }
        }

        public static IEnumerable<Target> Path(bool via103, bool fromStairs = false)
        {
            if (!fromStairs)
            {
                yield return new Target("entrance", 15, .6f, 12.35f);
                yield return new Target("lobby", 15, .6f, 3.65f);
                if (via103)
                {
                    // Leave room for the open leaf to swing shut before entering 103.
                    yield return new Target("outside103", 1.5f, .6f, 3.35f);
                    yield return new Target("inside103", 1.5f, .6f, 6.24f);
                    yield return new Target("back103", 1.5f, .6f, 3.65f);
                }
                yield return new Target("turn", 10.05f, .6f, 3.65f);
                yield return new Target("stairs", 10.05f, .6f, 5.68f);
            }
            yield return new Target("flight1", 10.05f, 1.5375f, 8.25f);
            yield return new Target("landing", 10.05f, 2.475f, 11.42f);
            yield return new Target("switchback", 8.35f, 2.475f, 11.42f);
            yield return new Target("flight2", 8.35f, 3.4125f, 8.25f);
            yield return new Target("upper", 8.35f, 4.35f, 4.32f);
            yield return new Target("outside203", 1.5f, 4.35f, 4.32f);
            yield return new Target("inside203", 1.5f, 4.35f, 7.24f);
        }

        public static IEnumerable<Target> Descent()
        {
            yield return new Target("back203", 1.5f, 4.35f, 4.32f);
            yield return new Target("returnTop", 8.35f, 4.35f, 4.32f);
            yield return new Target("returnLanding", 8.35f, 2.475f, 11.42f);
            yield return new Target("returnTurn", 10.05f, 2.475f, 11.42f);
            yield return new Target("returnBottom", 10.05f, .60f, 3.65f);
            yield return new Target("returnLobby", 15, .6f, 3.65f);
            yield return new Target("returnYard", 15, .038f, 20.55f);
        }

        readonly RouteRun run;
        readonly int placements;
        readonly Action<string> log;
        public float Travel { get; private set; }
        public float MaxStep { get; private set; }
        public float MaxRise { get; private set; }
        public RouteWalk(RouteRun session, Action<string> output)
        {
            run = session;
            log = output;
            placements = run.Placements;
        }

        // The caller advances one physics step per yielded command.
        public IEnumerable<float> Approach(Target target)
        {
            var dest = target.At;
            bool braking = false;
            int settled = 0;
            for (int i = 0; i < 520; i++)
            {
                Feet old = run.At;
                if (old.DistanceXZ(dest.X, dest.Z) <= .345f) braking = true;
                float desired = (float)(Math.Atan2(dest.X-old.X, old.Z-dest.Z) * 180/Math.PI);
                float turn = (desired - run.Yaw + 900) % 360 - 180;
                if (!braking) run.Look(Math.Max(-6, Math.Min(6, turn)), -run.Pitch);
                int tick = run.Steps;
                yield return braking || Math.Abs(turn) > 7 ? 0 : 1;
                Feet p = run.At;
                float step = p.DistanceXZ(old.X, old.Z);
                float rise = Math.Abs(p.Y - old.Y);
                Travel += step;
                MaxStep = Math.Max(MaxStep, step);
                MaxRise = Math.Max(MaxRise, rise);
                if (run.Placements != placements || run.Steps != tick+1 || !run.Controlling ||
                    !(step <= RouteRun.Speed * RouteRun.Dt + .006f && rise <= .21f))
                    throw new InvalidOperationException($"Discontinuity {target.Name} {old} -> {p}");
                if (braking && ++settled >= 32)
                {
                    if (p.DistanceXZ(dest.X, dest.Z) < .14f && Math.Abs(p.Y-dest.Y) < .09f)
                    {
                        log($"{target.Name} feet={p} steps={run.Steps}");
                        yield break;
                    }
                    break;
                }
            }
            throw new InvalidOperationException($"Did not reach {target.Name} {dest}, stopped at {run.At}");
        }
    }
}
