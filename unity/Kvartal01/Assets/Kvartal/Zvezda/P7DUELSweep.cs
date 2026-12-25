using UnityEngine;

namespace Kvartal.I13
{
    public static class P7DuelSweep
    {
        // First overlap of two moving spheres within one tick, in relative coordinates.
        public static float ContactTime(Vector3 fistStart, Vector3 fistEnd,
            Vector3 targetStart, Vector3 targetEnd, float radius)
        {
            Vector3 start = fistStart - targetStart;
            Vector3 travel = fistEnd - targetEnd - start;
            float approach = Vector3.Dot(start, travel);
            float outside = start.sqrMagnitude - radius * radius;
            if (outside <= 0f)
                return 0f;

            float speedSquared = travel.sqrMagnitude;
            float discriminant = approach * approach - speedSquared * outside;
            if (approach >= 0f || discriminant < 0f)
                return float.PositiveInfinity;

            // This form of the entry root avoids subtracting two nearly equal values at contact.
            float time = outside / (-approach + Mathf.Sqrt(discriminant));
            return time <= 1f ? time : float.PositiveInfinity;
        }
    }
}
