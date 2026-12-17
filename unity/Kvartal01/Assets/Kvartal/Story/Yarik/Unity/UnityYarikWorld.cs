using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.Story.Yarik.UnityAdapters
{
    /// <summary>
    /// Запросы к физике Unity (<see cref="IYarikWorld"/>) с точным переводом слоёв Godot → Unity
    /// из <see cref="CollisionLayers"/> и <see cref="LayerMasks"/>:
    /// GroundY: слой мира (Godot 1 → Unity 8).
    /// Blocked: мир и обломки (Godot 1|16 → Unity 8|12); стекло (<see cref="IGlass"/>) и обломки легче 6 кг не блокируют.
    /// </summary>
    public sealed class UnityYarikWorld : IYarikWorld
    {
        public const float LightDebrisMassLimitKg = 6.0f;

        public readonly int GroundLayerMask;
        public readonly int BlockedLayerMask;

        public UnityYarikWorld()
            : this(
                CollisionLayers.ToUnityMask(LayerMasks.WorldOnly),
                CollisionLayers.ToUnityMask(LayerMasks.SchoolDebris))
        {
        }

        public UnityYarikWorld(int groundLayerMask, int blockedLayerMask)
        {
            GroundLayerMask = groundLayerMask;
            BlockedLayerMask = blockedLayerMask;
        }

        public float? GroundY(Vec3 p, float up, float down)
        {
            Vector3 origin = YarikAxes.ToUnity(p) + Vector3.up * up;
            float distance = up + down;
            if (distance <= 0f) return null;
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, distance, GroundLayerMask))
                return hit.point.y;
            return null;
        }

        public bool Blocked(Vec3 from, Vec3 dir, float length)
        {
            if (length <= 0f) return false;
            Vector3 origin = YarikAxes.ToUnity(from);
            Vector3 unityDir = YarikAxes.ToUnity(dir).normalized;
            if (unityDir.sqrMagnitude < 1e-8f) return false;

            RaycastHit[] hits = Physics.RaycastAll(origin, unityDir, length, BlockedLayerMask);
            if (hits == null || hits.Length == 0) return false;

            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null) continue;
                if (col.GetComponent<IGlass>() != null) continue;
                Rigidbody rb = col.attachedRigidbody;
                if (rb != null && rb.mass < LightDebrisMassLimitKg) continue;
                return true;
            }
            return false;
        }
    }
}
