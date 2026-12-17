#if UNITY_5_3_OR_NEWER
using System.Collections.Generic;
using UnityEngine;

namespace Kvartal.Core.Player.Adapter
{
    /// <summary>
    /// Зона пожарной лестницы (в Godot — Area3D в группе "ladder" с метаданными bottom/top/exit/facing).
    /// Повесить на объект с Collider (триггер). Точки bottom/top/exit — пустые Transform в осях Unity.
    /// </summary>
    public sealed class PlayerLadder : MonoBehaviour
    {
        public static readonly List<PlayerLadder> All = new List<PlayerLadder>();

        public Collider zone;
        public Transform bottom;
        public Transform top;
        public Transform exit;
        /// <summary>Куда смотрит лестница в мире Unity. Умолчание Godot FORWARD (−Z) в осях Unity — +Z.</summary>
        public Vector3 facing = new Vector3(0, 0, 1);

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        public LadderZone ToCore() => new LadderZone(
            UnityPlayerWorld.ToCore(bottom.position), UnityPlayerWorld.ToCore(top.position),
            UnityPlayerWorld.ToCore(exit.position), UnityPlayerWorld.ToCore(facing));
    }
}
#endif
