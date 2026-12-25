using UnityEngine;

namespace Kvartal.I13
{
    internal sealed class DuoPunch
    {
        // Bench.Duel uses a 60 Hz clock: 10 ticks forward, then 16 back.
        const float Forward = 10f / 60f;
        const float Return = 16f / 60f;
        const float Duration = Forward + Return;
        internal const float Radius = .075f;

        float age = Duration;
        bool resolved;
        internal bool Active => age < Duration;
        internal float Extension => Mathf.Clamp01(Mathf.Min(age / Forward, (Duration - age) / Return));

        internal bool Advance(bool canAct, bool pressed, bool reloading, float dt, out float from, out float to)
        {
            from = to = 0f;
            if (!canAct)
            {
                Reset();
                return false;
            }
            if (!Active)
            {
                if (pressed && !reloading)
                {
                    age = 0f;
                    resolved = false;
                }
                return false;
            }

            from = Mathf.Clamp01(age / Forward);
            age = Mathf.Min(age + dt, Duration);
            to = Mathf.Clamp01(age / Forward);
            return !resolved && from < to;
        }

        internal void Resolve() => resolved = true;

        internal void Reset()
        {
            age = Duration;
            resolved = false;
        }
    }

    internal readonly struct DuoPunchContact
    {
        internal readonly float Time;
        readonly float distanceSquared;

        internal DuoPunchContact(float limit)
        {
            Time = limit;
            distanceSquared = float.NegativeInfinity;
        }

        internal DuoPunchContact(Vector3 start, Vector3 end, Vector3 center, float radius)
        {
            Time = P7DuelSweep.ContactTime(start, end, center, center, DuoPunch.Radius + radius);
            distanceSquared = (center - start).sqrMagnitude;
        }

        internal bool Before(DuoPunchContact other) =>
            Time < other.Time || (Time == other.Time && distanceSquared < other.distanceSquared);

        internal Vector3 Point(Vector3 start, Vector3 end, Vector3 center, float radius, Vector3 direction)
        {
            Vector3 normal = (Vector3.Lerp(start, end, Time) - center).normalized;
            return center + (normal == Vector3.zero ? -direction : normal) * radius;
        }
    }
}
