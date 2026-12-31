using System;
using System.Collections.Generic;
using Kvartal.Contracts;

namespace Kvartal.DemoReactions
{
    // The yard has a flat walking surface. Search only when a direct sweep or a cached leg fails.
    internal sealed class CoverRoute
    {
        public const float Arrival = .015f;
        const float Cell = .4f;
        const int MaxExpanded = 512;
        const float RetrySeconds = .5f;

        // A zero-length probe checks occupancy (a sweep alone can miss an initial overlap).
        readonly Func<Vec3, Vec3, bool> clear;
        readonly List<Vec3> path = new List<Vec3>(); // Goal first, next waypoint last.
        readonly SortedSet<(float score, int x, int z)> open = new SortedSet<(float, int, int)>();
        readonly Dictionary<(int x, int z), (float cost, int px, int pz)> reached =
            new Dictionary<(int, int), (float, int, int)>();
        Vec3 destination;
        float retry;

        public CoverRoute(Func<Vec3, Vec3, bool> clear) => this.clear = clear;

        public void Reset()
        {
            path.Clear();
            retry = 0;
        }

        // A car may have parked on the clue. Keep the remembered point unchanged and
        // approach the nearest free ring from this side. Exact cover never uses this fallback.
        public bool TryApproach(Vec3 at, Vec3 clue, out Vec3 goal)
        {
            goal = at;
            if (!at.IsFinite || !clue.IsFinite) return false;
            var center = clue.WithY(at.Y);
            if (clear(center, center))
            {
                goal = center;
                return true;
            }

            var toward = (at - center).Normalized();
            if (toward == Vec3.Zero) toward = Vec3.Forward;
            for (int ring = 1; ring <= 6; ++ring)
            {
                for (int i = 0; i < 8; ++i)
                {
                    int side = i % 2 == 0 ? -i / 2 : (i + 1) / 2;
                    var sample = center + toward.RotatedAroundY(side * Math.PI / 4) * (.5f * ring);
                    if (!clear(sample, sample)) continue;
                    goal = sample;
                    return true; // TryWaypoint checks the route before any step.
                }
            }
            return false;
        }

        // Adapted from #458 SwatGround. Use only the remembered eye. For an occupied
        // post, bound the work to 24 straight sweeps instead of running A* per candidate.
        public bool TryAlternate(Vec3 at, Vec3 post, Vec3 eye, Func<Vec3, Vec3, bool> see,
            out Vec3 point, out bool sheltered)
        {
            point = at;
            sheltered = false;
            if (!clear(at, at)) return false;
            float best = float.PositiveInfinity;
            var center = post.WithY(at.Y);
            var near = (at - center).Normalized();
            if (near == Vec3.Zero) near = Vec3.Forward;
            for (int ring = 1; ring <= 3; ring++)
            for (int angle = 0; angle < 8; angle++)
            {
                var candidate = center + near.RotatedAroundY(angle * Math.PI / 4) * (ring * 1.25f);
                float travel = at.DistanceTo(candidate);
                if (travel < .5f || !clear(candidate, candidate) || !clear(at, candidate)) continue;
                bool hidden = see == null || (!see(candidate + Vec3.Up * .75f, eye) &&
                    !see(candidate + Vec3.Up * 1.15f, eye));
                bool lane = see == null || see(candidate + Vec3.Up * 1.62f, eye);
                float score = travel + ring * 2 + (hidden ? 0 : 12) + (lane ? 0 : 6);
                if (score >= best) continue;
                best = score;
                point = candidate;
                sheltered = hidden;
            }
            return best < float.PositiveInfinity;
        }

        public bool TryWaypoint(Vec3 at, Vec3 goal, float dt, out Vec3 next)
        {
            next = at;
            goal = goal.WithY(at.Y);
            if (goal != destination)
            {
                Reset();
                destination = goal;
            }
            retry -= dt;
            if (retry > 0) return false;

            if (clear(at, at) && clear(goal, goal))
            {
                while (path.Count > 1 && at.DistanceTo(path[path.Count - 1]) <= Arrival)
                    path.RemoveAt(path.Count - 1);
                if (path.Count > 0 && clear(at, path[path.Count - 1]))
                {
                    next = path[path.Count - 1];
                    return true;
                }

                path.Clear();
                if (Plan(at, goal))
                {
                    next = path[path.Count - 1];
                    return true;
                }
            }

            // Only the mover can confirm arrival. Keep the goal pending during retries.
            path.Clear();
            retry = RetrySeconds;
            return false;
        }

        bool Plan(Vec3 start, Vec3 goal)
        {
            if (clear(start, goal))
            {
                path.Add(goal);
                return true;
            }

            // Bounded A* on a grid anchored to the current feet, with exact off-grid goal links.
            Vec3 Point(int x, int z) => start + new Vec3(x * Cell, 0, z * Cell);
            open.Clear();
            reached.Clear();
            open.Add((start.DistanceTo(goal), 0, 0));
            reached.Add((0, 0), (0, 0, 0));
            for (int i = 0; i < MaxExpanded && open.Count > 0; ++i)
            {
                var current = open.Min;
                open.Remove(current);
                int x = current.x, z = current.z;
                var here = Point(x, z);
                if (i > 0 && clear(here, goal))
                {
                    path.Add(goal);
                    // Skip grid corners only when the full capsule can take the shortcut.
                    while (x != 0 || z != 0)
                    {
                        var parent = reached[(x, z)];
                        var previous = Point(parent.px, parent.pz);
                        if (!clear(previous, path[path.Count - 1])) path.Add(here);
                        here = previous;
                        x = parent.px;
                        z = parent.pz;
                    }
                    return true;
                }

                float cost = reached[(x, z)].cost;
                for (int dx = -1; dx <= 1; ++dx)
                for (int dz = -1; dz <= 1; ++dz)
                {
                    if (dx == 0 && dz == 0) continue;
                    int nx = x + dx, nz = z + dz;
                    float candidate = cost + (dx == 0 || dz == 0 ? Cell : Cell * 1.41421356f);
                    bool seen = reached.TryGetValue((nx, nz), out var old);
                    if (seen && old.cost <= candidate + .0001f) continue;
                    var neighbor = Point(nx, nz);
                    if (!clear(here, neighbor)) continue;
                    float estimate = neighbor.DistanceTo(goal);
                    if (seen) open.Remove((old.cost + estimate, nx, nz));
                    reached[(nx, nz)] = (candidate, x, z);
                    open.Add((candidate + estimate, nx, nz));
                }
            }
            return false;
        }
    }
}
