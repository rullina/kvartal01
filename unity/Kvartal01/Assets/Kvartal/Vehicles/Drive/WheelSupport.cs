using System;
using System.Collections.Generic;
using System.Numerics;

namespace Kvartal.Vehicles.Drive
{
    // World coordinates in Drive axes. Travel is unconstrained suspension displacement (m).
    public struct WheelSupport
    {
        public int ActorId, PartId, WheelIndex;
        public Vector3 Point, Normal, Impulse;
        public double Travel, LoadN, Rise, SuspensionTravel;
    }

    public readonly struct SupportBall
    {
        public readonly Vector3 Center;
        public readonly float Radius;
        public readonly int PartId;

        public SupportBall(int partId, Vector3 center, float radius)
        {
            PartId = partId;
            Center = center;
            Radius = radius;
        }
    }

    // Each chassis owns a set. A single winning patch replaces road contact at a wheel.
    // No speed sign, camera, actor root, renderer or global registry enters the query.
    public sealed class WheelSupportSet
    {
        readonly Dictionary<int, List<SupportBall>> bodies = new Dictionary<int, List<SupportBall>>();
        readonly WheelSupport[] pending = new WheelSupport[4];
        int mask;
        readonly HashSet<int> candidates = new HashSet<int>();

        public Action Prepare;
        public Action<WheelSupport> Loaded;
        public Action<int, int, bool> Rejected;

        public void BeginStep() => mask = 0;

        public void Clear()
        {
            BeginStep();
            bodies.Clear();
        }

        public void Remove(int actorId)
        {
            bodies.Remove(actorId);
            for (int i = 0; i < pending.Length; ++i)
                if (pending[i].ActorId == actorId) mask &= ~(1 << i);
        }

        // Borrow one actor-owned buffer until Remove. Publish and query on the physics thread.
        public void Replace(int actorId, List<SupportBall> balls)
        {
            Remove(actorId);
            if (balls != null && balls.Count != 0) bodies.Add(actorId, balls);
        }

        public bool TrySupport(int index, Vector3 center, Vector3 heading, Vector3 up,
            double radius, double halfWidth, double roadTravel, out WheelSupport hit)
        {
            hit = default;
            if ((uint)index >= pending.Length) return false;
            int bit = 1 << index;
            mask &= ~bit;
            if (bodies.Count == 0 || !(radius > 0 && halfWidth > 0) || up.Y < .45f) return false;

            Vector3 side = Vector3.Cross(heading, up);
            if (Rejected != null) candidates.Clear();
            double best = roadTravel;
            foreach (var actor in bodies)
            {
                foreach (var ball in actor.Value)
                {
                    // Slice the sphere at the nearest point across the finite tread.
                    Vector3 offset = ball.Center - center;
                    double x = Vector3.Dot(offset, heading);
                    double b = ball.Radius;
                    if (!(b > 0 && Math.Abs(x) < radius + b)) continue;
                    double z = Vector3.Dot(offset, side);
                    double edge = z - Mathf.Clamp(z, -halfWidth, halfWidth);
                    if (Math.Abs(edge) >= b) continue;

                    double slice = Math.Sqrt(b * b - edge * edge);
                    double reach = radius + slice;
                    if (Math.Abs(x) >= reach) continue;
                    // External tangency of the tyre circle and sphere slice, along suspension up.
                    double arc = Math.Sqrt(reach * reach - x * x);
                    double vertical = Vector3.Dot(offset, up);
                    double gap = vertical + arc - roadTravel;
                    double ny = arc / reach * slice / b;
                    if (!(ny > .45 && gap > 0 && vertical < 0)) continue;

                    // Fade in load-bearing area at the tread edge. Compress the soft surface
                    // by up to 40% of its radius. The existing spring and bump stop do the rest.
                    double fraction = Mathf.Smoothstep(.45, .75, ny);
                    double rise = gap - Math.Min(.40 * b, .25 * gap);
                    double travel = roadTravel + fraction * rise;
                    if (!(travel > roadTravel + .0001)) continue;
                    if (Rejected != null) candidates.Add(actor.Key);
                    if (travel < best || (travel == best && (actor.Key > hit.ActorId ||
                        (actor.Key == hit.ActorId && ball.PartId >= hit.PartId)))) continue;
                    Vector3 normal = up * (float)ny - heading * (float)(x / reach * slice / b)
                        - side * (float)(edge / b);
                    hit = new WheelSupport
                    {
                        ActorId = actor.Key, PartId = ball.PartId, WheelIndex = index,
                        Point = ball.Center + normal * ball.Radius - up * (float)(gap - fraction * rise),
                        Normal = normal, Travel = travel, Rise = travel - roadTravel
                    };
                    best = travel;
                }
            }
            if (Rejected != null)
                foreach (var actor in bodies)
                    if (!(best > roadTravel) || actor.Key != hit.ActorId)
                        Rejected(actor.Key, index, candidates.Contains(actor.Key));
            if (!(best > roadTravel)) return false;
            pending[index] = hit;
            mask |= bit;
            return true;
        }

        // Called after anti-roll and the normal-load clamp, once for each tyre.
        public void Load(int index, double loadN, double dt, double? suspensionTravel = null)
        {
            if ((uint)index >= pending.Length || (mask & (1 << index)) == 0) return;
            mask &= ~(1 << index);
            var hit = pending[index];
            if (!(loadN > 0 && dt > 0) || double.IsInfinity(loadN) || double.IsInfinity(dt))
            {
                Rejected?.Invoke(hit.ActorId, index, true);
                return;
            }
            hit.LoadN = loadN;
            hit.SuspensionTravel = suspensionTravel ?? hit.Travel;
            // Most normal force closes through the floor. Pass only the compliant part
            // to a native limb, bounded well below both adapters' impulse limits.
            double impulse = Math.Min(6, Math.Min(360, .05 * loadN) * dt);
            hit.Impulse = -hit.Normal * (float)impulse;
            Loaded?.Invoke(hit);
        }
    }
}
