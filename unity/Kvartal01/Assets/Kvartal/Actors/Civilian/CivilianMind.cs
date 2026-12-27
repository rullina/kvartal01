using System;
using System.Collections.Generic;
using Kvartal.Contracts;

namespace Kvartal.Actors.Civilian
{
    public enum CivilianState { Calm, Startled, Fleeing, Hiding }

    /// <summary>A place to run to, measured by the Unity adapter.</summary>
    public readonly struct Refuge
    {
        public readonly Vec3 Point;
        /// <summary>Path length to the point.</summary>
        public readonly float Walk;
        /// <summary>Nearest flat distance between the path and the threat.</summary>
        public readonly float Closest;
        /// <summary>World geometry blocks the threat's line of sight.</summary>
        public readonly bool Hidden;

        public Refuge(Vec3 point, float walk, float closest, bool hidden)
        {
            Point = point;
            Walk = walk;
            Closest = closest;
            Hidden = hidden;
        }
    }

    /// <summary>One adult's reaction to gunfire. No Unity types: the adapter measures and moves.</summary>
    public sealed class CivilianMind
    {
        public const float Hearing = 28f;
        /// <summary>The walk clip at its 1.5x ceiling. A faster root would slide the feet.</summary>
        public const float FleeSpeed = 2.1f;
        public const float CalmAfter = 30f;
        const float ReplanSeconds = 1f, FreshSeconds = 1.5f, ThreatShift = 1.5f;
        public const float StopDistance = .07f;
        const int MaxRetries = 3;

        readonly float reaction;
        float delay, quiet, cooldown;
        int retries;
        float bestRemaining, stalled;
        Vec3 planned;

        public CivilianState State { get; private set; }
        public Vec3 Threat { get; private set; }
        public bool Alarmed => State != CivilianState.Calm;
        public bool CheckExposure => State == CivilianState.Hiding && quiet <= FreshSeconds && cooldown <= 0;

        public CivilianMind(float reaction) => this.reaction = reaction;

        public void Reset()
        {
            State = CivilianState.Calm;
            Threat = planned = Vec3.Zero;
            bestRemaining = stalled = delay = quiet = cooldown = 0;
            retries = 0;
        }

        public void Hear(Vec3 threat, Vec3 self)
        {
            if (!self.IsFinite || !threat.IsFinite || self.DistanceTo(threat) > Hearing) return;
            Threat = threat;
            quiet = 0;
            retries = 0;
            if (State == CivilianState.Calm) Startle();
        }

        /// <summary>Retry a failed route even after the shot has faded. Stop after three retries.</summary>
        public void Blocked()
        {
            if (!Alarmed) return;
            if (retries >= MaxRetries)
            {
                Go(false);
                return;
            }
            ++retries;
            State = CivilianState.Startled;
            delay = ReplanSeconds;
        }

        /// <summary>A hit or fall cancels the run. React and plan again once upright.</summary>
        public void Stumble()
        {
            if (Alarmed) Startle();
        }

        void Startle()
        {
            State = CivilianState.Startled;
            delay = reaction;
        }

        /// <summary>True when the adapter should choose a refuge and call Go or Blocked.</summary>
        public bool Tick(float dt, bool exposed)
        {
            if (!Alarmed || !(dt > 0) || !float.IsFinite(dt)) return false;
            quiet += dt;
            cooldown = Math.Max(0, cooldown - dt);
            if (quiet >= CalmAfter)
            {
                Reset();
                return false;
            }
            if (State == CivilianState.Startled) return (delay -= dt) <= 0;
            // Replan only while the fire continues.
            if (cooldown > 0 || quiet > FreshSeconds) return false;
            return planned.DistanceTo(Threat) > ThreatShift || exposed && State == CivilianState.Hiding;
        }

        public void Go(bool moving)
        {
            bestRemaining = float.PositiveInfinity;
            stalled = 0;
            planned = Threat;
            cooldown = ReplanSeconds;
            State = moving ? CivilianState.Fleeing : CivilianState.Hiding;
        }

        // A vanished path can mean either arrival or invalidation by a moving blocker.
        public void TrackRoute(float dt, float gap, bool complete, float remaining)
        {
            if (State != CivilianState.Fleeing || !(dt > 0) || !float.IsFinite(dt)) return;
            if (gap >= 0 && gap <= StopDistance + .025f) Arrived();
            else if (!complete || !float.IsFinite(gap)) Blocked();
            else if (remaining >= 0 && remaining < bestRemaining - .08f)
            {
                bestRemaining = remaining;
                stalled = 0;
            }
            else if ((stalled += dt) >= 1.25f) Blocked();
        }

        public void Arrived()
        {
            if (State == CivilianState.Fleeing) State = CivilianState.Hiding;
        }

        static float Flat(Vec3 a, Vec3 b) => Vec3.Flat(a.X - b.X, a.Z - b.Z);

        static bool Reserved(Vec3 point, IReadOnlyList<Vec3> taken)
        {
            for (int other = 0; other < taken.Count; ++other)
                if (Flat(point, taken[other]) < .9f) return true;
            return false;
        }

        /// <summary>Flat distance from the threat to the path leg a-b.</summary>
        public static float LegDistance(Vec3 threat, Vec3 a, Vec3 b)
        {
            float x = b.X - a.X, z = b.Z - a.Z;
            float length = x * x + z * z;
            float t = length < 1e-6f ? 0 : ((threat.X - a.X) * x + (threat.Z - a.Z) * z) / length;
            t = Math.Max(0, Math.Min(1, t));
            return Vec3.Flat(a.X + x * t - threat.X, a.Z + z * t - threat.Z);
        }

        /// <summary>
        /// Index of the best refuge. Entry 0 means stay. Prefer cover, then distance. Avoid long walks,
        /// paths toward the threat and places other adults took.
        /// </summary>
        public static int Choose(Vec3 self, Vec3 threat, IReadOnlyList<Refuge> refuges, IReadOnlyList<Vec3> taken)
        {
            int best = 0;
            float bestScore = float.NegativeInfinity;
            float start = Math.Min(2.5f, Flat(self, threat));
            // Allow escape from inside the danger radius, with a small margin for NavMesh projection.
            float clearance = Math.Min(1.5f, start * .95f);
            for (int i = 0; i < refuges.Count; ++i)
            {
                Refuge refuge = refuges[i];
                if (i != 0 && (refuge.Closest < clearance || Reserved(refuge.Point, taken))) continue;
                float score = (refuge.Hidden ? 8 : 0) + Flat(refuge.Point, threat)
                    - .35f * refuge.Walk - 4 * Math.Max(0, start - refuge.Closest) + (i == 0 ? 1 : 0);
                if (!float.IsFinite(score) || score <= bestScore) continue;
                bestScore = score;
                best = i;
            }
            return best;
        }
    }
}
