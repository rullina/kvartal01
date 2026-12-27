using Kvartal.Story.Yarik.UnityAdapters;
using UnityEngine;

namespace Kvartal.DemoRange
{
    public sealed partial class YarikCompanion
    {
        /// <summary>Stand at a saved pose, following or covering as saved.</summary>
        public void Place(Vector3 position, float yawDegrees, bool follow, bool cover)
        {
            bird.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yawDegrees, 0f));
            NewLeader();
            body.TargetYaw = YarikAxes.YawToStoryRadians(yawDegrees);
            if (follow) ToggleFollow();
            covering = cover;
        }
    }
}
