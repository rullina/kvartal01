using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.Vehicles.Police.UnityAdapters
{
    /// <summary>
    /// Хитбокс зоны вертолёта (U-53): «body», «engine» (×1.5), «tail» (×2.0), «boom», «wing».
    /// Проставляет <see cref="BulletHitInfo.Zone"/> и перенаправляет попадание в <see cref="UnityPoliceHeliBehaviour"/>.
    /// </summary>
    public sealed class UnityPoliceHeliHitbox : MonoBehaviour, IBulletTarget, ISurface
    {
        public UnityPoliceHeliBehaviour heli;
        public string zone = "body";

        public string SurfaceMeta => SurfaceKinds.Metal;
        public bool IsVehicle => true;

        public void Bind(UnityPoliceHeliBehaviour owner, string hitboxZone)
        {
            heli = owner;
            zone = string.IsNullOrEmpty(hitboxZone) ? "body" : hitboxZone;
            gameObject.layer = PoliceAxes.HitboxLayer;
        }

        void Awake()
        {
            gameObject.layer = PoliceAxes.HitboxLayer;
        }

        public bool BulletHit(BulletHitInfo info)
        {
            if (heli == null || info == null) return false;
            info.Zone = string.IsNullOrEmpty(zone) ? "body" : zone;
            return heli.OnBullet(info);
        }

        /// <summary>Удобный вход для Unity-тестов и лучей баллистики.</summary>
        public bool BulletHitUnity(Vector3 unityPos, Vector3 unityNormal, Vector3 unityVelocity, double damage, string source)
        {
            return BulletHit(PoliceAxes.MakeBulletHit(unityPos, unityNormal, unityVelocity, damage, source, shapeIndex: 0, zone: zone));
        }
    }
}
