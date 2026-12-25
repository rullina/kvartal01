#if UNITY_5_3_OR_NEWER
using System.Collections.Generic;
using UnityEngine;

namespace Kvartal.Core.Player.Adapter
{
    /// <summary>
    /// Fire escape zone (Godot Area3D in "ladder" with bottom/top/exit/facing metadata).
    /// Attach to a trigger Collider. Use empty Transforms in Unity coordinates for bottom/top/exit.
    /// </summary>
    public sealed class PlayerLadder : MonoBehaviour
    {
        public static readonly List<PlayerLadder> All = new List<PlayerLadder>();

        public Collider zone;
        public Transform bottom;
        public Transform top;
        public Transform exit;
        /// <summary>Ladder facing in Unity world space. Godot default FORWARD (−Z) becomes +Z.</summary>
        public Vector3 facing = new Vector3(0, 0, 1);

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        public LadderZone ToCore() => new LadderZone(
            UnityPlayerWorld.ToCore(bottom.position), UnityPlayerWorld.ToCore(top.position),
            UnityPlayerWorld.ToCore(exit.position), UnityPlayerWorld.ToCore(facing));
    }
}
#endif
