using System;
using Kvartal.Contracts;

namespace Kvartal.DemoReactions
{
    // Geometry only. The caller owns the observation, engagement rules and route lifetime.
    internal static class SwatCover
    {
        const float Chest = .75f, Crouched = 1.15f, Standing = 1.62f;
        // D2 crouch projects the helmet up to 0.547 m from the pivot. Keep the
        // actor inside the 0.92 m post clearance, even with the 0.015 m arrival tolerance.
        const float BarrierStep = .30f, HeadOffset = .22f;

        static bool ValidRay(Vec3 a, Vec3 b)
        {
            float lengthSq = (b - a).LengthSquared;
            return float.IsFinite(lengthSq) && lengthSq > .0001f;
        }

        public static bool HasLine(Vec3 from, Vec3 to, Func<Vec3, Vec3, bool> see) =>
            see != null && ValidRay(from, to) && see(from, to);

        public static bool Hidden(Vec3 feet, Vec3 threat, Func<Vec3, Vec3, bool> see)
        {
            // Sample the main head area on the threat side. The crown can still be exposed.
            var forward = (threat.WithY(feet.Y) - feet).Normalized();
            var head = feet + Vec3.Up * Crouched + forward * HeadOffset;
            var chest = feet + Vec3.Up * Chest;
            // A missing probe or a degenerate ray provides no evidence of protection.
            return see != null && ValidRay(head, threat) && ValidRay(chest, threat) &&
                !see(head, threat) && !see(chest, threat);
        }

        public static bool TryChoose(Vec3 at, Vec3 assigned, Vec3 threat,
            Func<Vec3, Vec3, bool> clear, Func<Vec3, Vec3, bool> see, bool retreat, out Vec3 goal)
        {
            goal = at;
            if (clear == null || see == null || !at.IsFinite || !assigned.IsFinite || !threat.IsFinite)
                return false;

            var danger = threat.WithY(at.Y);
            var post = assigned.WithY(at.Y);
            if (!ValidRay(danger, at) || !float.IsFinite((post - at).LengthSquared) || !clear(at, at))
                return false;
            var away = (at - danger).Normalized();
            var side = away.CrossUp();
            var front = (danger - post).Normalized();
            var edge = front.CrossUp();

            // Try the reserved post first. The 1.18 m barrier can expose a crouched
            // head at short range, so also test a step toward its protected face.
            bool found = false;
            float best = float.PositiveInfinity;
            for (int i = 0; i < 10; ++i)
            {
                float sign = i % 2 == 0 ? 1 : -1;
                Vec3 point = i switch
                {
                    0 => post,
                    1 => retreat ? at + away * 4 : post + front * BarrierStep,
                    2 or 3 => retreat ? at + away * 4 + side * (sign * 1.4f)
                        : post + edge * (sign * .8f),
                    4 or 5 => retreat ? at + away * 2 + side * (sign * 1.4f)
                        : post + front * BarrierStep + edge * (sign * .8f),
                    6 or 7 => at + away * .8f + side * (sign * 1.45f),
                    8 => at + away * 2,
                    _ => retreat ? at + away : at
                };
                Vec3 leg = point - at;
                float travel = leg.Length;
                float gain = leg.Dot(away);
                if (!float.IsFinite(travel) || (retreat && gain < .5f)) continue;
                // Do not run through the last known threat to reach the far side.
                if (gain < 0 && (point - danger).Dot(away) <= 0) continue;

                // Shorter approaches and staying near the assignment break ties.
                // A retreat values separation and has no need for a firing lane.
                float score = retreat ? travel - 2 * Math.Min(gain, 4f)
                    : travel + .5f * point.DistanceTo(post);
                if (score >= best || !Hidden(point, threat, see)) continue;
                if (point != at && (!clear(point, point) || !clear(at, point))) continue;
                if (retreat && score <= -4f) { goal = point; return true; }
                if (!retreat)
                {
                    bool lane = HasLine(point + Vec3.Up * Standing, threat, see);
                    if (lane && i == 0) { goal = point; return true; }
                    if (!lane) score += 5;
                }
                if (score >= best) continue;
                found = true;
                best = score;
                goal = point;
            }
            return found;
        }
    }
}
