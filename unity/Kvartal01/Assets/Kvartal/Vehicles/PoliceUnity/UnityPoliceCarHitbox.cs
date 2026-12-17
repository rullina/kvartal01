using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.Vehicles.Police.UnityAdapters
{
    /// <summary>
    /// Дочерний хитбокс полицейской машины (U-53): пробрасывает <see cref="shapeIndex"/>
    /// (<c>0 = engine</c>, <c>1 = body</c>, <c>2..3 = wheel</c>) в <see cref="UnityPoliceCarBehaviour.BulletHit"/>.
    /// Позволяет разбивать составной коллайдер машины на отдельные дочерние GameObject в Unity.
    /// </summary>
    public sealed class UnityPoliceCarHitbox : MonoBehaviour, IBulletTarget, ISurface
    {
        public UnityPoliceCarBehaviour car;
        public int shapeIndex = 1;

        public string SurfaceMeta => SurfaceKinds.Metal;
        public bool IsVehicle => true;

        public void Bind(UnityPoliceCarBehaviour owner, int zoneShapeIndex)
        {
            car = owner;
            shapeIndex = zoneShapeIndex;
            gameObject.layer = PoliceAxes.HitboxLayer;
        }

        void Awake()
        {
            gameObject.layer = PoliceAxes.HitboxLayer;
        }

        public bool BulletHit(BulletHitInfo info)
        {
            if (car == null || info == null) return false;
            info.ShapeIndex = shapeIndex;
            return car.BulletHit(info);
        }

        public bool BulletHitUnity(Vector3 unityPos, Vector3 unityNormal, Vector3 unityVelocity, double damage, string source)
        {
            return BulletHit(PoliceAxes.MakeBulletHit(unityPos, unityNormal, unityVelocity, damage, source, shapeIndex: shapeIndex));
        }
    }
}
