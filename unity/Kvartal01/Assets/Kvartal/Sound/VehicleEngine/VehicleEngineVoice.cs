using System;
using System.Collections.Generic;
using Kvartal.SoundDsp;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

namespace Kvartal.Sound.VehicleEngine
{
    /// <summary>Локальный выход только для бензиновых петель двигателя. Хост передаёт телеметрию шасси.</summary>
    [DisallowMultipleComponent]
    public sealed class VehicleEngineVoice : MonoBehaviour
    {
        public static IReadOnlyList<string> RequiredClips { get; } = Array.AsReadOnly(new[]
        {
            Clips.Idle, Clips.Low, Clips.Pull, Clips.Power, Clips.Redline, Clips.Coast, Clips.Overrun
        });

        [SerializeField] AudioClip[] clips;
        [SerializeField] AudioMixerGroup output;

        readonly EngineMix engine = new EngineMix();
        readonly Dictionary<string, Voice> voices = new Dictionary<string, Voice>(StringComparer.Ordinal);
        LoopOutput sink;
        bool runningLastTick;
        bool invalidBank;
        CabinMix cabin;
        float cabinGain = 1f;

        /// <summary>Только существующие клипы с именами RequiredClips; источники создаются при первом звуковом такте.</summary>
        public void Configure(AudioClip[] bank, AudioMixerGroup group = null)
        {
            if (ReadBank(bank) == null)
                throw new ArgumentException("Нужны ровно семь уникальных моно-клипов двигателя с именами RequiredClips.", nameof(bank));
            Release();
            clips = (AudioClip[])bank.Clone();
            output = group;
            invalidBank = false;
        }

        /// <param name="cabinBlend">Доля салонного звучания от 0 (снаружи) до 1 (в салоне).</param>
        public void Tick(bool running, double rpm, double throttle, double shift, double cabinBlend, double dt)
        {
            if (!running || !enabled || !gameObject.activeInHierarchy || dt <= 0.0 ||
                !double.IsFinite(dt) || !double.IsFinite(rpm) || !double.IsFinite(throttle) ||
                !double.IsFinite(shift) || !double.IsFinite(cabinBlend))
            {
                Silence();
                return;
            }
            if (!EnsureVoices()) return;
            bool startLoops = !runningLastTick;
            runningLastTick = true;
            cabin = new CabinMix(Math.Clamp(cabinBlend, 0.0, 1.0));
            cabinGain = (float)Math.Pow(10.0, cabin.CarsVolumeDb / 20.0);
            engine.Mix(sink, "niva", dt, Math.Max(0.0, rpm), Math.Clamp(throttle, 0.0, 1.0),
                Math.Clamp(shift, 0.0, 1.0), 1.0);
            // Даже тихие слои идут с начала работы мотора: переход по оборотам не перезапускает петли.
            if (startLoops && Application.isPlaying)
                foreach (var voice in voices.Values) voice.Source.Play();
        }

        public void Silence()
        {
            if (!runningLastTick) return;
            runningLastTick = false;
            engine.Rpm = 850.0;
            engine.LoadFactor = 0.0;
            engine.CutTime = 0.0;
            foreach (var voice in voices.Values)
            {
                if (!voice.Source) continue;
                voice.Source.Stop();
                voice.Source.volume = 0f;
                voice.LowPass.enabled = false;
            }
        }

        void OnDisable() => Silence();
        void OnDestroy() => Release();

        bool EnsureVoices()
        {
            if (sink != null) return true;
            if (invalidBank) return false;
            var bank = ReadBank(clips);
            if (bank == null)
            {
                invalidBank = true;
                return false;
            }
            foreach (var key in RequiredClips)
            {
                var item = new GameObject("Engine · " + key);
                if (item.scene.handle != gameObject.scene.handle) SceneManager.MoveGameObjectToScene(item, gameObject.scene);
                item.transform.SetParent(transform, false);
                var source = item.AddComponent<AudioSource>();
                source.clip = bank[key];
                source.loop = true;
                source.playOnAwake = false;
                source.spatialBlend = 1f;
                source.dopplerLevel = 0f;
                source.volume = 0f;
                source.outputAudioMixerGroup = output;
                var lowPass = item.AddComponent<AudioLowPassFilter>();
                lowPass.enabled = false;
                voices.Add(key, new Voice(source, lowPass));
            }
            sink = new LoopOutput(this);
            return true;
        }

        void Release()
        {
            Silence();
            foreach (var voice in voices.Values)
            {
                if (!voice.Source) continue;
                if (Application.isPlaying) Destroy(voice.Source.gameObject);
                else DestroyImmediate(voice.Source.gameObject);
            }
            voices.Clear();
            sink = null;
        }

        static Dictionary<string, AudioClip> ReadBank(AudioClip[] bank)
        {
            if (bank == null || bank.Length != RequiredClips.Count) return null;
            var map = new Dictionary<string, AudioClip>(StringComparer.Ordinal);
            foreach (var clip in bank)
                if (!clip || clip.channels != 1 || !map.TryAdd(clip.name, clip)) return null;
            foreach (var key in RequiredClips)
                if (!map.ContainsKey(key)) return null;
            return map;
        }

        void SetLayer(string key, Vec3 at, double gain, double pitch)
        {
            var voice = voices[key];
            voice.Source.transform.localPosition = new Vector3(at.X, at.Y, -at.Z);
            voice.Source.volume = Mathf.Clamp01((float)gain * cabinGain);
            voice.Source.pitch = (float)CarAudio.ClampLayerPitch(pitch);
            voice.LowPass.enabled = cabin.Enabled;
            voice.LowPass.cutoffFrequency = (float)cabin.CarsCutoffHz;
        }

        readonly struct Voice
        {
            public readonly AudioSource Source;
            public readonly AudioLowPassFilter LowPass;
            public Voice(AudioSource source, AudioLowPassFilter lowPass) { Source = source; LowPass = lowPass; }
        }

        sealed class LoopOutput : IAudioOut
        {
            readonly VehicleEngineVoice host;
            public LoopOutput(VehicleEngineVoice value) => host = value;
            public void Layer(string clip, Vec3 at, double gain, double pitch) => host.SetLayer(clip, at, gain, pitch);
            // EngineMix не выдаёт одноразовые эффекты; тормоза, стартер и удары не входят в этот адаптер.
            public void Shot(string clip, Vec3 at, double db, double pitch, string bus) { }
        }
    }
}
