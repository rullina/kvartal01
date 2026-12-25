using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.Vehicles.Police.UnityAdapters
{
    /// <summary>
    /// U-53 police car child hitbox. Forwards <see cref="shapeIndex"/>
    /// (<c>0 = engine</c>, <c>1 = body</c>, <c>2..3 = wheel</c>) to <see cref="UnityPoliceCarBehaviour.BulletHit"/>.
    /// Allows separate child GameObjects for the car's compound collider in Unity.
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
