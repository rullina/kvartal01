using System;
using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.Vehicles.Police.UnityAdapters
{
    /// <summary>Приёмник визуальных и звуковых событий полицейской машины (УАЗ / SWAT).</summary>
    public interface IPoliceCarEffectsSink
    {
        void OnCarEffect(CarFx fx, Vector3 unityPos, Vector3 unityNormal, string source);
        void OnCarEngineDamaged(int engineHits, int maxHits, bool smoking);
        void OnCarExploded(Vector3 unityPos, float power);
        void OnCarArrived(Vector3 unityPos);
    }

    /// <summary>Приёмник визуальных, звуковых и HUD-событий вертолёта (EC135 / Ми-35).</summary>
    public interface IPoliceHeliEffectsSink
    {
        void OnHeliEffect(HeliFx fx, Vector3 unityPos);
        void OnHeliDamaged(double hp, int stage);
        void OnHeliMessage(string text, double duration);
        void OnHeliShake(float amount);
        void OnHeliShot(Vector3 unityOrigin, Vector3 unityVelocity, string source, float distance, bool playFar, bool playReport, float muzzleHeat);
        void OnHeliDestroyed(Vector3 unityPos);
        void OnHeliCrashed(Vector3 unityPos);
    }

    /// <summary>Приёмник выстрелов пушки/пулемёта вертолёта (подключается к баллистике и трассерам Unity).</summary>
    public interface IPoliceBallisticsSink
    {
        void FireHeliShot(
            Vector3 unityOrigin,
            Vector3 unityVelocity,
            float gravity,
            float drag,
            float damage,
            string source,
            bool tracer);
    }

    /// <summary>
    /// Реализация <see cref="ICarEnvironment"/> для Unity: опрашивает землю лучом <see cref="Physics.Raycast"/>
    /// по слою <see cref="PoliceAxes.WorldMask"/> или через пользовательский делегат <see cref="GroundSampler"/>.
    /// </summary>
    public sealed class UnityPoliceGroundProbe : ICarEnvironment
    {
        public Func<Vector3, float, float> GroundSampler { get; set; }
        public float ProbeHeight { get; set; } = 30f;
        public float MaxDistance { get; set; } = 80f;

        public UnityPoliceGroundProbe(Func<Vector3, float, float> groundSampler = null)
        {
            GroundSampler = groundSampler;
        }

        public double GroundY(Vec3 position, double fallback)
        {
            Vector3 uPos = PoliceAxes.ToUnity(position);
            if (GroundSampler != null)
                return GroundSampler(uPos, (float)fallback);

            Vector3 origin = new Vector3(uPos.x, uPos.y + ProbeHeight, uPos.z);
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, MaxDistance, PoliceAxes.WorldMask))
                return hit.point.y;
            return fallback;
        }
    }
}
