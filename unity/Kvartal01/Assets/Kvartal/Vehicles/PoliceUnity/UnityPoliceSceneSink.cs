using System;
using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.Vehicles.Police.UnityAdapters
{
    /// <summary>
    /// Опциональный готовый приёмник событий полиции и вертолётов (U-53) для быстрой сборки префабов в Unity:
    /// связывает <see cref="IPoliceCarEffectsSink"/>, <see cref="IPoliceHeliEffectsSink"/> и <see cref="IPoliceBallisticsSink"/>
    /// со стандартными <see cref="ParticleSystem"/>, <see cref="AudioSource"/> и делегатами сцены (HUD, камера, баллистика).
    /// Не навязывает конкретные ассеты — все поля опциональны.
    /// </summary>
    public sealed class UnityPoliceSceneSink : MonoBehaviour, IPoliceCarEffectsSink, IPoliceHeliEffectsSink, IPoliceBallisticsSink
    {
        // --- Машина (УАЗ / SWAT) ---
        public ParticleSystem engineSmokeParticles;
        public ParticleSystem explosionParticles;
        public AudioSource carAudioSource;
        public AudioClip armorSparkClip;
        public AudioClip engineHitClip;
        public AudioClip bodyHitClip;
        public AudioClip explosionClip;

        // --- Вертолёт (EC135 / Ми-35) ---
        public ParticleSystem heliDamageSmokeParticles;
        public ParticleSystem heliDamageFireParticles;
        public ParticleSystem muzzleFlashParticles;
        public AudioSource heliAudioSource;
        public AudioClip heliShotFarClip;
        public AudioClip heliShotReportClip;
        public AudioClip heliHitMetalClip;
        public AudioClip heliCrashClip;

        // --- Хуки в внешние подсистемы сцены (HUD, камера, баллистика) ---
        public event Action<string, double> OnHudMessage;
        public event Action<float> OnCameraShake;
        public event Action<Vector3, Vector3, float, float, float, string, bool> OnBallisticShot;

        public void OnCarEffect(CarFx fx, Vector3 unityPos, Vector3 unityNormal, string source)
        {
            if (carAudioSource == null) return;
            AudioClip clip = fx == CarFx.ArmorSpark ? armorSparkClip : (fx == CarFx.EngineHit ? engineHitClip : bodyHitClip);
            if (clip != null) carAudioSource.PlayOneShot(clip);
        }

        public void OnCarEngineDamaged(int engineHits, int maxHits, bool smoking)
        {
            SetParticlePlaying(engineSmokeParticles, smoking);
        }

        public void OnCarExploded(Vector3 unityPos, float power)
        {
            SetParticlePlaying(engineSmokeParticles, false);
            if (explosionParticles != null)
            {
                explosionParticles.transform.position = unityPos;
                explosionParticles.Play();
            }
            if (carAudioSource != null && explosionClip != null)
                carAudioSource.PlayOneShot(explosionClip);
        }

        public void OnCarArrived(Vector3 unityPos) { }

        public void OnHeliEffect(HeliFx fx, Vector3 unityPos)
        {
            if (fx == HeliFx.HitMetal && heliAudioSource != null && heliHitMetalClip != null)
                heliAudioSource.PlayOneShot(heliHitMetalClip);
            else if ((fx == HeliFx.CrashStart || fx == HeliFx.Impact) && heliAudioSource != null && heliCrashClip != null)
                heliAudioSource.PlayOneShot(heliCrashClip);
        }

        public void OnHeliDamaged(double hp, int stage)
        {
            SetParticlePlaying(heliDamageSmokeParticles, stage >= 1);
            SetParticlePlaying(heliDamageFireParticles, stage >= 2);
        }

        public void OnHeliMessage(string text, double duration) => OnHudMessage?.Invoke(text, duration);

        public void OnHeliShake(float amount) => OnCameraShake?.Invoke(amount);

        public void OnHeliShot(
            Vector3 unityOrigin,
            Vector3 unityVelocity,
            string source,
            float distance,
            bool playFar,
            bool playReport,
            float muzzleHeat)
        {
            if (muzzleFlashParticles != null)
            {
                muzzleFlashParticles.transform.position = unityOrigin;
                muzzleFlashParticles.Play();
            }
            if (heliAudioSource != null)
            {
                if (playFar && heliShotFarClip != null) heliAudioSource.PlayOneShot(heliShotFarClip);
                if (playReport && heliShotReportClip != null) heliAudioSource.PlayOneShot(heliShotReportClip);
            }
        }

        public void OnHeliDestroyed(Vector3 unityPos)
        {
            SetParticlePlaying(heliDamageFireParticles, true);
        }

        public void OnHeliCrashed(Vector3 unityPos)
        {
            if (explosionParticles != null)
            {
                explosionParticles.transform.position = unityPos;
                explosionParticles.Play();
            }
        }

        public void FireHeliShot(
            Vector3 unityOrigin,
            Vector3 unityVelocity,
            float gravity,
            float drag,
            float damage,
            string source,
            bool tracer)
        {
            OnBallisticShot?.Invoke(unityOrigin, unityVelocity, gravity, drag, damage, source, tracer);
        }

        static void SetParticlePlaying(ParticleSystem ps, bool play)
        {
            if (ps == null) return;
            if (play) ps.Play();
            else ps.Stop();
        }
    }
}
