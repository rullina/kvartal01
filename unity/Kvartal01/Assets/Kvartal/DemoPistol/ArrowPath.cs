using System;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;

namespace Kvartal.DemoPistol
{
    // Core coordinates throughout. The tip sweeps the whole path, starting at the eye.
    internal sealed class ArrowPath
    {
        const float Gravity = 9.81f;
        const float MaxStep = .02f;
        const float FlightLimit = 12f;
        public readonly bool Bolt;
        readonly double damage;
        public Vec3 Tip { get; private set; }
        public Vec3 Velocity { get; private set; }
        public bool Stuck { get; private set; }
        public bool Expired { get; private set; }
        public RayHit Contact { get; private set; }
        float age;

        ArrowPath(bool bolt, float draw, Vec3 origin, Vec3 direction)
        {
            Bolt = bolt;
            Tip = origin;
            Velocity = direction * (bolt ? 78f : 16f + 38f * draw);
            damage = bolt ? 65 : 12 + 38 * draw;
        }

        public static ArrowPath Create(bool bolt, float draw, Vec3 origin, Vec3 forward)
        {
            if (!origin.IsFinite || !float.IsFinite(forward.LengthSquared) || forward.LengthSquared < 1e-8f ||
                !float.IsFinite(draw) || (!bolt && draw <= 0)) return null;
            return new ArrowPath(bolt, Math.Clamp(draw, 0f, 1f), origin, forward.Normalized());
        }

        public void Advance(float dt, IBulletWorld world, BulletSimulator simulation)
        {
            if (Expired || Stuck || !(dt > 0) || !float.IsFinite(dt)) return;
            float duration = Math.Min(dt, FlightLimit - age);
            int steps = (int)Math.Ceiling(duration / MaxStep);
            float t = duration / steps;
            for (int step = 0; step < steps; step++)
            {
                var next = Tip + Velocity * t - Vec3.Up * (.5f * Gravity * t * t);
                if (world.Raycast(Tip, next, true, out RayHit hit))
                {
                    float fraction = Math.Min(1f, Tip.DistanceTo(hit.Position) / Math.Max(1e-6f, Tip.DistanceTo(next)));
                    Velocity -= Vec3.Up * (Gravity * t * fraction);
                    Tip = hit.Position;
                    Contact = hit;
                    age = 0;
                    // Commit the terminal state before callbacks. Breaking glass can remove its collider.
                    Expired = BulletSimulator.SurfaceOf(hit.Collider) == SurfaceKinds.Glass;
                    Stuck = !Expired;
                    simulation.Impact(hit, Velocity, damage, Bolt ? "bolt" : "arrow");
                    return;
                }
                Tip = next;
                Velocity -= Vec3.Up * (Gravity * t);
                if (Tip.Y < BulletSimulator.MinY)
                {
                    Expired = true;
                    return;
                }
            }
            age += duration;
            if (age >= FlightLimit) Expired = true;
        }

        // Check the exposed side of the contact. A wall between player and shaft blocks pickup.
        public void TryRecover(float dt, Vec3 exposedPoint, IBulletWorld world, Func<bool, bool> recover)
        {
            if (!Stuck || Expired || !(dt > 0) || !float.IsFinite(dt)) return;
            age += dt;
            if (age >= 120f) { Expired = true; return; }
            if (age < .4f || !world.TryGetPlayerPosition(out var feet)) return;
            var hand = feet + Vec3.Up;
            if ((hand - exposedPoint).LengthSquared <= 1.6f * 1.6f &&
                !world.Raycast(hand, exposedPoint, true, out _) && recover(Bolt))
                Expired = true;
        }
    }
}
