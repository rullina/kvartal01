using System;
using System.Collections.Generic;
using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.Vehicles.Police.UnityAdapters
{
    /// <summary>
    /// Unity-адаптер вертолётов полиции и штурмового Ми-35 («police» EC135 / «gunship» Ми-35, U-53):
    /// реализует <see cref="IHeliEnvironment"/>, оборачивает <see cref="PoliceHeli"/>,
    /// вращает винты, наводит прожектор и турель (с опциональными поправочными углами осей модели),
    /// пробрасывает выстрелы и события в Unity.
    /// </summary>
    public sealed class UnityPoliceHeliBehaviour : MonoBehaviour, IHeliEnvironment
    {
        public string heliKind = "police";
        public Transform bodyRoot;
        public Transform mainRotor;
        public Transform tailRotor;
        public Light searchLight;
        public Transform searchLightPivot;
        public Vector3 searchLightLookOffsetEuler;
        public Transform gunPivot;
        public Vector3 gunLookOffsetEuler;
        public Transform muzzlePoint;
        public Transform targetTransform;
        public float targetEyeHeight = 1.55f;
        public float mainRotorDegPerSec = 900f;
        public float tailRotorDegPerSec = 1800f;

        public PoliceHeli Heli { get; private set; }
        public IPoliceHeliEffectsSink EffectsSink { get; set; }
        public IPoliceBallisticsSink BallisticsSink { get; set; }
        public Func<Vector3, float, float> GroundSampler { get; set; }

        public float MainRotorAngleDeg { get; private set; }
        public float TailRotorAngleDeg { get; private set; }
        public Vector3 LastGunAimUnity { get; private set; }

        public void Initialize(
            string kind = null,
            IPoliceHeliEffectsSink effectsSink = null,
            IPoliceBallisticsSink ballisticsSink = null,
            IRandom random = null)
        {
            if (!string.IsNullOrEmpty(kind)) heliKind = kind;
            EffectsSink = effectsSink ?? EffectsSink;
            BallisticsSink = ballisticsSink ?? BallisticsSink;

            gameObject.layer = PoliceAxes.VehicleLayer;
            Heli = new PoliceHeli(heliKind, random ?? new SystemRandomSource(5350), this);
            Heli.Destroyed += HandleDestroyed;
            Heli.Crashed += HandleCrashed;
            Heli.Damaged += HandleDamaged;
            Heli.Message += HandleMessage;
            Heli.Effect += HandleEffect;
            Heli.Shot += HandleShot;
            Heli.Shake += HandleShake;
            SyncVisuals(0.0);
        }

        public void FlyPathUnity(IReadOnlyList<Vector3> unityPoints, double speed = 26.0)
        {
            EnsureInitialized();
            if (unityPoints == null || unityPoints.Count == 0) return;
            var pts = new Vec3[unityPoints.Count];
            for (int i = 0; i < unityPoints.Count; i++)
                pts[i] = PoliceAxes.ToGodot(unityPoints[i]);
            Heli.FlyPath(pts, speed);
            SyncVisuals(0.0);
        }

        public void HoverAtUnity(Vector3 unityPosition)
        {
            EnsureInitialized();
            Heli.HoverAt(PoliceAxes.ToGodot(unityPosition));
            SyncVisuals(0.0);
        }

        public void EngageUnity(Vector3? unityCenter = null)
        {
            EnsureInitialized();
            Heli.Engage(unityCenter.HasValue ? (Vec3?)PoliceAxes.ToGodot(unityCenter.Value) : null);
        }

        public void ApproachUnity(Vector3? unityFromDir = null)
        {
            EnsureInitialized();
            Heli.Approach(unityFromDir.HasValue ? (Vec3?)PoliceAxes.ToGodot(unityFromDir.Value) : null);
        }

        public void FireManualUnity(Vector3 unityAim, double damage = -1.0, string source = "")
        {
            EnsureInitialized();
            Heli.FireManual(PoliceAxes.ToGodot(unityAim), damage, source);
        }

        public void StepPhysics(double dt)
        {
            if (Heli == null) return;
            Heli.Step(dt);
            SyncVisuals(dt);
        }

        public bool OnBullet(BulletHitInfo info)
        {
            if (Heli == null || info == null) return false;
            bool result = Heli.OnBullet(info);
            SyncVisuals(0.0);
            return result;
        }

        void FixedUpdate()
        {
            StepPhysics(Time.fixedDeltaTime);
        }

        public void SyncVisuals(double dt)
        {
            if (Heli == null) return;
            Transform root = bodyRoot != null ? bodyRoot : transform;
            root.position = PoliceAxes.ToUnity(Heli.Position);
            root.rotation = PoliceAxes.HeliRotationUnity(Heli);

            if (dt > 0.0)
            {
                MainRotorAngleDeg = (MainRotorAngleDeg + (float)(Heli.Rpm * mainRotorDegPerSec * dt)) % 360f;
                TailRotorAngleDeg = (TailRotorAngleDeg + (float)(Heli.TailSpin * tailRotorDegPerSec * dt)) % 360f;
            }
            if (mainRotor != null)
                mainRotor.localEulerAngles = new Vector3(0f, MainRotorAngleDeg, 0f);
            if (tailRotor != null)
                tailRotor.localEulerAngles = new Vector3(TailRotorAngleDeg, 0f, 0f);

            bool lightOn = Heli.SearchOn && Heli.Alive;
            if (searchLight != null)
                searchLight.enabled = lightOn;
            if (lightOn && searchLightPivot != null)
            {
                searchLightPivot.LookAt(PoliceAxes.ToUnity(Heli.SearchAim));
                ApplyOffset(searchLightPivot, searchLightLookOffsetEuler);
            }
        }

        // ---------- IHeliEnvironment ----------

        public bool HasTarget => targetTransform != null && targetTransform.gameObject.activeSelf;

        public Vec3 TargetPosition => targetTransform != null
            ? PoliceAxes.ToGodot(targetTransform.position)
            : Vec3.Zero;

        public Vec3 TargetEye => targetTransform != null
            ? PoliceAxes.ToGodot(targetTransform.position + new Vector3(0f, targetEyeHeight, 0f))
            : Vec3.Zero;

        public double GroundY(Vec3 position, double fallback)
        {
            Vector3 uPos = PoliceAxes.ToUnity(position);
            if (GroundSampler != null)
                return GroundSampler(uPos, (float)fallback);

            Vector3 origin = new Vector3(uPos.x, uPos.y + 40f, uPos.z);
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 120f, PoliceAxes.WorldMask))
                return hit.point.y;
            return fallback;
        }

        public void AimGun(Vec3 at)
        {
            Vector3 uAt = PoliceAxes.ToUnity(at);
            LastGunAimUnity = uAt;
            if (gunPivot != null)
            {
                gunPivot.LookAt(uAt);
                ApplyOffset(gunPivot, gunLookOffsetEuler);
            }
        }

        public Vec3 MuzzlePosition
        {
            get
            {
                if (muzzlePoint != null)
                    return PoliceAxes.ToGodot(muzzlePoint.position);
                Transform root = bodyRoot != null ? bodyRoot : transform;
                return PoliceAxes.ToGodot(root.position + new Vector3(0f, -1.2f, 2.0f));
            }
        }

        public void Fire(Vec3 origin, Vec3 velocity, double gravity, double drag, double damage, string source, bool tracer)
        {
            BallisticsSink?.FireHeliShot(
                PoliceAxes.ToUnity(origin),
                PoliceAxes.ToUnity(velocity),
                (float)gravity,
                (float)drag,
                (float)damage,
                source ?? "",
                tracer);
        }

        static void ApplyOffset(Transform pivot, Vector3 eulerOffset)
        {
            if (eulerOffset.x == 0f && eulerOffset.y == 0f && eulerOffset.z == 0f) return;
            pivot.localRotation = pivot.localRotation * Quaternion.Euler(eulerOffset.x, eulerOffset.y, eulerOffset.z);
        }

        void EnsureInitialized()
        {
            if (Heli == null) Initialize();
        }

        void HandleDestroyed(PoliceHeli heli) => EffectsSink?.OnHeliDestroyed(PoliceAxes.ToUnity(heli.Position));
        void HandleCrashed(PoliceHeli heli) => EffectsSink?.OnHeliCrashed(PoliceAxes.ToUnity(heli.Position));
        void HandleDamaged(PoliceHeli heli, BulletHitInfo info) => EffectsSink?.OnHeliDamaged(heli.Health, heli.Stage);
        void HandleMessage(string text, double duration) => EffectsSink?.OnHeliMessage(text, duration);
        void HandleEffect(HeliFx fx, Vec3 pos) => EffectsSink?.OnHeliEffect(fx, PoliceAxes.ToUnity(pos));
        void HandleShot(HeliShot shot) => EffectsSink?.OnHeliShot(
            PoliceAxes.ToUnity(shot.Origin),
            PoliceAxes.ToUnity(shot.Velocity),
            shot.Source ?? "",
            (float)shot.Distance,
            shot.PlayFar,
            shot.PlayReport,
            (float)(Heli != null ? Heli.MuzzleHeat : 0.0));
        void HandleShake(double amount) => EffectsSink?.OnHeliShake((float)amount);
    }
}
