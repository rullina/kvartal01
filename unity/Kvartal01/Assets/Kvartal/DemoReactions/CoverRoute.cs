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

            if (clear(at, at))
            {
                while (path.Count > 1 && at.DistanceTo(path[path.Count - 1]) <= Arrival)
                    path.RemoveAt(path.Count - 1);
                if (path.Count > 0 && clear(at, path[path.Count - 1]))
                {
                    next = path[path.Count - 1];
                    return true;
                }

                path.Clear();
                if (clear(goal, goal) && Plan(at, goal))
                {
                    next = path[path.Count - 1];
                    return true;
                }
            }

            // Keep the goal pending. PoliceAI treats a cleared goal as actual arrival.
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
