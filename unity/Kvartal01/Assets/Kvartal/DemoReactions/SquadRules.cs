using System;
using UnityEngine;

namespace Kvartal.DemoReactions
{
    public static class SquadRules
    {
        public static bool UseSquad(string[] args, bool trace) =>
            Array.IndexOf(args, "-nivaCheck") < 0 && Array.IndexOf(args, "-kvYarikCheck") < 0 &&
            (!trace || Array.IndexOf(args, "-kvGameReplay") >= 0);

        // Check the swept segment even on long route probes. Permit a separating
        // step after external motion crowds two actors, never a shot from inside.
        public static bool Clear(Vector3 from, Vector3 to, Vector3 center, float radius, bool moving)
        {
            Vector3 start = from - center, step = to - from;
            start.y = step.y = 0;
            float along = Vector3.Dot(start, step);
            float lengthSq = step.sqrMagnitude;
            if (moving && lengthSq > 0 && along >= 0) return true;
            float t = lengthSq > 0 ? Mathf.Clamp01(-along / lengthSq) : 0;
            return (start + step * t).sqrMagnitude >= radius * radius;
        }
    }
}
