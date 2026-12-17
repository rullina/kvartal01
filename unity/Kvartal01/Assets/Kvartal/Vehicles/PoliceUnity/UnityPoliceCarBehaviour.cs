using System;
using System.Collections.Generic;
using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.Vehicles.Police.UnityAdapters
{
    /// <summary>
    /// Unity-адаптер полицейской машины (УАЗ «uaz» и броневик «swat», U-53):
    /// оборачивает <see cref="PoliceCar"/>, реализует <see cref="IBulletTarget"/> и <see cref="ISurface"/>,
    /// обновляет <see cref="Transform"/> корпуса, вращение колёс, двери и мигалки.
    /// </summary>
    public sealed class UnityPoliceCarBehaviour : MonoBehaviour, IBulletTarget, ISurface
    {
        public string carKind = "uaz";
        public int carIndex = 0;
        public Transform bodyRoot;
        public Transform[] wheelTransforms = Array.Empty<Transform>();
        public Transform leftDoorTransform;
        public Transform rightDoorTransform;
        public Light redSirenLight;
        public Light blueSirenLight;
        public float sirenBaseIntensity = 4f;

        public PoliceCar Car { get; private set; }
        public ICarEnvironment Environment { get; set; }
        public IPoliceCarEffectsSink EffectsSink { get; set; }

        public string SurfaceMeta => SurfaceKinds.Metal;
        public bool IsVehicle => true;

        /// <summary>Создаёт и связывает <see cref="PoliceCar"/>, выставляет слой <see cref="PoliceAxes.VehicleLayer"/>.</summary>
        public void Initialize(
            string kind = null,
            ICarEnvironment environment = null,
            IPoliceCarEffectsSink effectsSink = null,
            IRandom random = null,
            int? index = null)
        {
            if (!string.IsNullOrEmpty(kind)) carKind = kind;
            if (index.HasValue) carIndex = index.Value;
            Environment = environment ?? Environment ?? new UnityPoliceGroundProbe();
            EffectsSink = effectsSink ?? EffectsSink;

            gameObject.layer = PoliceAxes.VehicleLayer;
            Car = new PoliceCar(carKind, random ?? new SystemRandomSource(5300 + carIndex), Environment, carIndex);
            Car.Arrived += HandleArrived;
            Car.Exploded += HandleExploded;
            Car.EngineDamaged += HandleEngineDamaged;
            Car.Effect += HandleEffect;
            SyncVisuals();
        }

        public void DrivePathUnity(IReadOnlyList<Vector3> unityPoints, double cruiseSpeed = -1.0)
        {
            EnsureInitialized();
            if (unityPoints == null || unityPoints.Count == 0) return;
            var pts = new Vec3[unityPoints.Count];
            for (int i = 0; i < unityPoints.Count; i++)
                pts[i] = PoliceAxes.ToGodot(unityPoints[i]);
            Car.DrivePath(pts, cruiseSpeed);
            SyncVisuals();
        }

        public void ParkUnity(Vector3 unityPosition, float unityYawDeg)
        {
            EnsureInitialized();
            Car.Park(PoliceAxes.ToGodot(unityPosition), PoliceAxes.UnityYawDegToGodotRad(unityYawDeg));
            SyncVisuals();
        }

        public void StepPhysics(double dt)
        {
            if (Car == null) return;
            Car.Step(dt);
            SyncVisuals();
        }

        public bool BulletHit(BulletHitInfo info)
        {
            if (Car == null || info == null) return false;
            bool handled = Car.BulletHit(info);
            SyncVisuals();
            return handled;
        }

        /// <summary>Удобный вход из Unity-лучей: переводит позицию/нормаль/скорость в оси ядра.</summary>
        public bool BulletHitUnity(
            Vector3 unityPos,
            Vector3 unityNormal,
            Vector3 unityVelocity,
            double damage,
            string source,
            int shapeIndex = 1)
        {
            return BulletHit(PoliceAxes.MakeBulletHit(unityPos, unityNormal, unityVelocity, damage, source, shapeIndex));
        }

        public void Explode(bool force = false)
        {
            if (Car == null) return;
            Car.Explode(force);
            SyncVisuals();
        }

        void FixedUpdate()
        {
            StepPhysics(Time.fixedDeltaTime);
        }

        public void SyncVisuals()
        {
            if (Car == null) return;
            Transform root = bodyRoot != null ? bodyRoot : transform;
            Vector3 pos = PoliceAxes.ToUnity(Car.Position);
            pos.y += (float)Car.SwayY;
            root.position = pos;
            root.rotation = PoliceAxes.CarRotationUnity(Car);

            if (wheelTransforms != null)
            {
                float wheelDeg = (float)(Car.WheelSpin * PoliceAxes.Rad2Deg);
                for (int i = 0; i < wheelTransforms.Length; i++)
                {
                    if (wheelTransforms[i] != null)
                        wheelTransforms[i].localEulerAngles = new Vector3(wheelDeg, 0f, 0f);
                }
            }

            float doorDeg = (float)(Car.DoorAngle * PoliceAxes.Rad2Deg);
            if (leftDoorTransform != null)
                leftDoorTransform.localEulerAngles = new Vector3(0f, -doorDeg, 0f);
            if (rightDoorTransform != null)
                rightDoorTransform.localEulerAngles = new Vector3(0f, doorDeg, 0f);

            bool sirensActive = !Car.IsExploded;
            float pulse = (float)(Car.LightPulse * sirenBaseIntensity);
            if (redSirenLight != null)
            {
                redSirenLight.enabled = sirensActive;
                redSirenLight.intensity = sirensActive ? (Car.RedPhase ? pulse : pulse * 0.15f) : 0f;
            }
            if (blueSirenLight != null)
            {
                blueSirenLight.enabled = sirensActive;
                blueSirenLight.intensity = sirensActive ? (!Car.RedPhase ? pulse : pulse * 0.15f) : 0f;
            }
        }

        void EnsureInitialized()
        {
            if (Car == null) Initialize();
        }

        void HandleArrived()
        {
            EffectsSink?.OnCarArrived(PoliceAxes.ToUnity(Car.Position));
        }

        void HandleExploded(PoliceCar car)
        {
            EffectsSink?.OnCarExploded(PoliceAxes.ToUnity(car.Position), (float)car.Spec.ExplosionPower);
        }

        void HandleEngineDamaged(PoliceCar car, double hits)
        {
            bool smoking = hits >= 1.0 && !car.IsExploded;
            EffectsSink?.OnCarEngineDamaged((int)Math.Round(hits), (int)Math.Round(car.Spec.EngineHits), smoking);
        }

        void HandleEffect(CarFx fx, BulletHitInfo info)
        {
            Vector3 pos = info != null ? PoliceAxes.ToUnity(info.Position) : PoliceAxes.ToUnity(Car.Position);
            Vector3 norm = info != null ? PoliceAxes.ToUnity(info.Normal) : Vector3.up;
            EffectsSink?.OnCarEffect(fx, pos, norm, info?.Source ?? "");
        }
    }
}
