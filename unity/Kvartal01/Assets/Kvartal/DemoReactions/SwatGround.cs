using System;
using System.Collections.Generic;
using Kvartal.Contracts;

namespace Kvartal.DemoReactions
{
    // Picks tactical foot points from physical probes, so a parked car or a moved prop counts as it stands.
    // Contracts axes, metres. "eye" is the remembered eye point of the threat, never its live position.
    internal sealed class SwatGround
    {
        public const float CrouchChest = .75f, CrouchHead = 1.15f, Eye = 1.62f;
        const int Angles = 16, Reach = 4;

        static readonly float[] CoverRings = { 0, 1, 1.8f, 2.6f, 3.4f, 4.2f, 5, 6, 7 };
        static readonly float[] Sidesteps = { .8f, -.8f, 1.25f, -1.25f };

        readonly Func<Vec3, Vec3, bool> walk; // Equal ends test whether the body fits and has floor.
        readonly Func<Vec3, Vec3, bool> see;
        readonly CoverRoute probe;
        readonly List<(float score, Vec3 point, Vec3 peek)> found = new List<(float, Vec3, Vec3)>();

        public SwatGround(Func<Vec3, Vec3, bool> walk, Func<Vec3, Vec3, bool> see)
        {
            this.walk = walk;
            this.see = see;
            probe = new CoverRoute(walk);
        }

        static Vec3 Around(Vec3 centre, float radius, int i) =>
            centre + new Vec3(radius, 0, 0).RotatedAroundY(i * Math.PI * 2 / Angles);

        public bool Stands(Vec3 p) => walk(p, p);
        public bool Sees(Vec3 from, Vec3 to) => see(from, to);

        public bool Hidden(Vec3 feet, Vec3 eye) =>
            !see(eye, feet + Vec3.Up * CrouchChest) && !see(eye, feet + Vec3.Up * CrouchHead);

        bool Reachable(Vec3 from, Vec3 to)
        {
            if (from.DistanceTo(to) <= CoverRoute.Arrival) return true;
            probe.Reset();
            return probe.TryWaypoint(from, to, 1, out _);
        }

        bool Best(Vec3 origin, out Vec3 point, out Vec3 peek)
        {
            found.Sort((a, b) => a.score.CompareTo(b.score));
            for (int i = 0; i < found.Count && i < Reach; i++)
                if (Reachable(origin, found[i].point))
                {
                    point = found[i].point;
                    peek = found[i].peek;
                    return true;
                }
            point = peek = origin;
            return false;
        }

        // Hidden while crouched, with a shooting lane either standing up or one step aside.
        public bool Cover(Vec3 origin, Vec3 eye, Vec3? authored, Func<Vec3, float> penalty,
            out Vec3 hide, out Vec3 peek)
        {
            found.Clear();
            foreach (float radius in CoverRings)
                for (int i = 0; i < (radius == 0 ? 1 : Angles); i++)
                    Consider(Around(origin, radius, i), 0);
            if (authored.HasValue) Consider(authored.Value.WithY(origin.Y), -1);
            return Best(origin, out hide, out peek);

            void Consider(Vec3 p, float bonus)
            {
                float range = Vec3.Flat(p.X - eye.X, p.Z - eye.Z);
                if (range < 3 || !Stands(p) || !Hidden(p, eye)) return;
                float extra = penalty(p);
                if (float.IsPositiveInfinity(extra)) return;
                if (!Lane(p, eye, out var lane)) return;
                float score = origin.DistanceTo(p) + Math.Abs(range - 9) * .35f + extra + bonus;
                found.Add((score, p, lane));
            }
        }

        bool Lane(Vec3 hide, Vec3 eye, out Vec3 lane)
        {
            lane = hide;
            if (see(hide + Vec3.Up * Eye, eye)) return true;
            var side = (eye - hide).WithY(0).Normalized().CrossUp();
            foreach (float step in Sidesteps)
            {
                var q = hide + side * step;
                if (!walk(hide, q) || !see(q + Vec3.Up * Eye, eye)) continue;
                lane = q;
                return true;
            }
            return false;
        }

        // A side angle on the remembered point, from the officer's current bearing.
        public bool Flank(Vec3 origin, Vec3 eye, Func<Vec3, float> penalty, out Vec3 point)
        {
            found.Clear();
            var centre = eye.WithY(origin.Y);
            var out_ = (origin - centre).WithY(0);
            float range = Math.Clamp(out_.Length, 4, 8);
            out_ = out_.Length > .1f ? out_.Normalized() : Vec3.Right;
            foreach (float degrees in new[] { 65f, -65f, 90f, -90f, 120f, -120f })
                foreach (float radius in new[] { range, range - 1.5f, range + 1.5f })
                {
                    var p = centre + out_.RotatedAroundY(degrees * Math.PI / 180) * radius;
                    if (radius < 3 || !Stands(p) || !see(p + Vec3.Up * Eye, eye)) continue;
                    float extra = penalty(p);
                    if (float.IsPositiveInfinity(extra)) continue;
                    found.Add((origin.DistanceTo(p) + extra + Math.Abs(Math.Abs(degrees) - 90) * .02f, p, p));
                }
            return Best(origin, out point, out _);
        }

        public bool Retreat(Vec3 origin, Vec3 eye, out Vec3 point)
        {
            found.Clear();
            foreach (float radius in new[] { 3f, 5f, 7f })
                for (int i = 0; i < Angles; i++)
                {
                    var p = Around(origin, radius, i);
                    float gain = Vec3.Flat(p.X - eye.X, p.Z - eye.Z) - Vec3.Flat(origin.X - eye.X, origin.Z - eye.Z);
                    if (gain < 1.5f || !Stands(p)) continue;
                    found.Add((-gain - (Hidden(p, eye) ? 4 : 0), p, p));
                }
            return Best(origin, out point, out _);
        }

        // The point itself, or the nearest spot a body fits.
        public bool Near(Vec3 origin, Vec3 target, out Vec3 point)
        {
            found.Clear();
            var at = target.WithY(origin.Y);
            foreach (float radius in new[] { 0f, .8f, 1.6f, 2.4f })
                for (int i = 0; i < (radius == 0 ? 1 : Angles); i++)
                {
                    var p = Around(at, radius, i);
                    if (Stands(p)) found.Add((radius * 10 + origin.DistanceTo(p), p, p));
                }
            return Best(origin, out point, out _);
        }

        // Where someone could have gone: the remembered spot first, then nearby places out of view.
        public void SearchPoints(Vec3 origin, Vec3 eye, List<Vec3> result)
        {
            result.Clear();
            if (Near(origin, eye, out var first)) result.Add(first);
            var watch = origin + Vec3.Up * Eye;
            var centre = eye.WithY(origin.Y);
            found.Clear();
            foreach (float radius in new[] { 2.2f, 3.5f })
                for (int i = 0; i < Angles; i += 2)
                {
                    var p = Around(centre, radius, i);
                    if (!Stands(p) || see(watch, p + Vec3.Up)) continue;
                    found.Add((origin.DistanceTo(p), p, p));
                }
            found.Sort((a, b) => a.score.CompareTo(b.score));
            var last = result.Count > 0 ? result[0] : origin;
            foreach (var candidate in found)
            {
                if (result.Count >= 4) break;
                bool near = false;
                foreach (var chosen in result) near |= chosen.DistanceTo(candidate.point) < 2.2f;
                if (near || !Reachable(last, candidate.point)) continue;
                result.Add(candidate.point);
                last = candidate.point;
            }
        }
    }
}
