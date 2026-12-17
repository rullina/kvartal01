#if UNITY_5_3_OR_NEWER
using System;
using UnityEngine;

namespace Kvartal.Core.Ballistics
{
    /// <summary>
    /// Перевод осей между Unity и ядром. Ядро считает в осях Godot (правая система, вперёд −Z), потому что
    /// тестовые векторы сняты там. Unity: левая система, вперёд +Z. Перевод — смена знака Z.
    /// Рыскание игрока для DamageOverlay: yawGodot = −(Euler Y в радианах), потому что направление вращения противоположное.
    /// </summary>
    public static class UnityAxes
    {
        public static Vec3 ToCore(Vector3 v) => new Vec3(v.x, v.y, -v.z);
        public static Vector3 ToUnity(Vec3 v) => new Vector3(v.X, v.Y, -v.Z);
        public static double YawToCore(float eulerYDegrees) => -eulerYDegrees * Math.PI / 180.0;
    }

    /// <summary>
    /// Метка на объекте: поверхность для звука попадания и признак техники
    /// (в Godot: meta "surface" и группа "vehicle", у родителя тоже).
    /// </summary>
    public sealed class BulletSurface : MonoBehaviour
    {
        public string surface;      // wood, metal, glass...; пусто — камень
        public bool vehicle;
    }

    /// <summary>Игровой мир для BulletSimulator: луч через Physics, слои задаёт LayerMask.</summary>
    public sealed class UnityBulletWorld : IBulletWorld
    {
        /// <summary>Слои, которые видит пуля. Капсулы движения (слой 21 в Godot) в маску не входят.</summary>
        public LayerMask mask = ~0;
        public Transform playerRoot;

        readonly RaycastHit[] buffer = new RaycastHit[16];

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
            int n = Physics.RaycastNonAlloc(a, d / length, buffer, length, mask, QueryTriggerInteraction.Collide);
            int best = -1;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                if (excludePlayer && playerRoot != null && buffer[i].collider.transform.IsChildOf(playerRoot)) continue;
                if (buffer[i].distance < bestDistance) { bestDistance = buffer[i].distance; best = i; }
            }
            if (best < 0) return false;
            RaycastHit h = buffer[best];
            hit = new RayHit(UnityAxes.ToCore(h.point), UnityAxes.ToCore(h.normal), new UnityBulletCollider(h.collider), 0);
            return true;
        }
    }

    /// <summary>Что пуля знает о коллайдере Unity: обработчик попадания, поверхность, техника.</summary>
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

    /// <summary>Крутит BulletSimulator в FixedUpdate. Project Settings → Time → Fixed Timestep = 1/60, как в Godot.</summary>
    public sealed class BulletSystem : MonoBehaviour
    {
        public readonly BulletSimulator simulator = new BulletSimulator();
        public UnityBulletWorld world = new UnityBulletWorld();

        void FixedUpdate() => simulator.Step(Time.fixedDeltaTime, world);
    }
}
#endif
