#if UNITY_5_3_OR_NEWER
using System;
using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.Core.Ballistics
{
    /// <summary>
    /// Object tag for impact sound surface and vehicle status
    /// (Godot "surface" metadata and "vehicle" group, including the parent).
    /// </summary>
    public sealed class BulletSurface : MonoBehaviour
    {
        public string surface;      // wood, metal, glass, etc. Empty defaults to stone.
        public bool vehicle;
    }

    /// <summary>BulletSimulator world adapter uses Physics raycasts with LayerMask.</summary>
    public sealed class UnityBulletWorld : IBulletWorld
    {
        /// <summary>Bullet mask excludes movement capsules (Godot layer 21).</summary>
        public LayerMask mask = ~0;
        public Transform playerRoot;
        public Collider ignoredCollider;

        RaycastHit[] buffer = new RaycastHit[16];

        public bool TryGetPlayerPosition(out Vec3 position)
        {
            if (playerRoot == null) { position = Vec3.Zero; return false; }
            position = UnityAxes.ToCore(playerRoot.position);
            return true;
        }

        public bool Raycast(Vec3 from, Vec3 to, bool excludePlayer, out RayHit hit)
        {
            hit = default;
            Vector3 a = UnityAxes.ToUnity(from), b = UnityAxes.ToUnity(to);
            Vector3 d = b - a;
            float length = d.magnitude;
            if (length < 1e-6f) return false;
            int n;
            // A full NonAlloc result can omit the nearest wall. Retry and reuse the larger buffer.
            while ((n = Physics.RaycastNonAlloc(a, d / length, buffer, length, mask,
                QueryTriggerInteraction.Collide)) == buffer.Length)
                System.Array.Resize(ref buffer, buffer.Length * 2);
            int best = -1;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                Collider collider = buffer[i].collider;
                if (collider == ignoredCollider) continue;
                if (excludePlayer && playerRoot != null && collider.transform.IsChildOf(playerRoot)) continue;
                if (buffer[i].distance < bestDistance) { bestDistance = buffer[i].distance; best = i; }
            }
            if (best < 0) return false;
            RaycastHit h = buffer[best];
            hit = new RayHit(UnityAxes.ToCore(h.point), UnityAxes.ToCore(h.normal), new UnityBulletCollider(h.collider), 0);
            return true;
        }
    }

    /// <summary>Unity collider data for bullets includes hit handler, surface and vehicle status.</summary>
    public sealed class UnityBulletCollider : IBulletCollider
    {
        public readonly Collider Collider;

        public UnityBulletCollider(Collider collider) { Collider = collider; }

        public IBulletTarget Target => Collider.GetComponentInParent<IBulletTarget>();

        public string SurfaceMeta
        {
            get
            {
                var s = Collider.GetComponentInParent<BulletSurface>();
                return s != null && !string.IsNullOrEmpty(s.surface) ? s.surface : null;
            }
        }

        public bool IsVehicle
        {
            get
            {
                var s = Collider.GetComponentInParent<BulletSurface>();
                return s != null && s.vehicle;
            }
        }
    }

    /// <summary>Run BulletSimulator in FixedUpdate. Set Project Settings → Time → Fixed Timestep = 1/60 to match Godot.</summary>
    public sealed class BulletSystem : MonoBehaviour
    {
        public readonly BulletSimulator simulator = new BulletSimulator();
        public UnityBulletWorld world = new UnityBulletWorld();

        void FixedUpdate() => simulator.Step(Time.fixedDeltaTime, world);
    }
}
#endif
