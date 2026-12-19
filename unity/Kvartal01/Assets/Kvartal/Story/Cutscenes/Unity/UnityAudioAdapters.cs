using System;
using System.Collections.Generic;
using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.Story.Cutscenes.UnityAdapters
{
    /// <summary>
    /// Проигрыватель записей голоса Ярика для <see cref="SpeechService"/>.
    /// Правило владельца: синтетическим голосом НЕ заменяем — если записи по ключу нет,
    /// <see cref="Play"/> возвращает null, а субтитры остаются видны через SpeechService / StoryOverlay.
    /// </summary>
    public sealed class UnityVoiceOutput : IVoiceOutput
    {
        readonly AudioSource _source;
        readonly Func<string, AudioClip> _resolver;

        public UnityVoiceOutput(AudioSource source, Func<string, AudioClip> resolver)
        {
            _source = source ?? throw new ArgumentNullException(nameof(source));
            _resolver = resolver ?? throw new ArgumentNullException(nameof(resolver));
        }

        public UnityVoiceOutput(AudioSource source, IDictionary<string, AudioClip> clips)
            : this(source, key => clips != null && key != null && clips.TryGetValue(key, out AudioClip clip) ? clip : null)
        {
        }

        public float? Play(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            AudioClip clip = _resolver(key);
            if (clip == null) return null;
            _source.Stop();
            _source.clip = clip;
            _source.spatialBlend = 0f;
            _source.Play();
            return clip.length;
        }

        public void Stop()
        {
            _source.Stop();
        }
    }

    public sealed class UnitySoundHandle : ISoundHandle
    {
        AudioSource _source;
        readonly Action<AudioSource> _onStop;

        public UnitySoundHandle(AudioSource source, Action<AudioSource> onStop = null)
        {
            _source = source;
            _onStop = onStop;
        }

        public bool IsPlaying => _source != null && _source.isPlaying;

        public float VolumeDb
        {
            get => _source != null ? 20f * (float)Math.Log10(_source.volume) : float.NegativeInfinity;
            set
            {
                if (_source != null) _source.volume = StoryAxes.DbToLinear(value);
            }
        }

        public void Stop()
        {
            AudioSource source = _source;
            if (source == null) return;
            _source = null;
            source.Stop();
            _onStop?.Invoke(source);
        }
    }

    /// <summary>
    /// Адаптер <see cref="ISfxService"/> для клипов таймлайна. Записи голоса обслуживает <see cref="UnityVoiceOutput"/>.
    /// Timeline вызывает Stop() только при пропуске или отмене, естественное завершение звук не обрывает.
    /// </summary>
    public sealed class UnityStorySfx : ISfxService
    {
        readonly Func<string, AudioClip> _clipResolver;
        readonly Func<AudioSource> _sourceFactory;
        readonly Action<AudioSource> _onStop;

        public UnityStorySfx(
            Func<string, AudioClip> clipResolver,
            Func<AudioSource> sourceFactory,
            Action<AudioSource> onStop = null)
        {
            _clipResolver = clipResolver ?? throw new ArgumentNullException(nameof(clipResolver));
            _sourceFactory = sourceFactory ?? throw new ArgumentNullException(nameof(sourceFactory));
            _onStop = onStop;
        }

        public bool HasClip(string clip) => !string.IsNullOrEmpty(clip) && _clipResolver(clip) != null;
        public ISoundHandle Play(string clip, float volumeDb = 0f, bool loop = false) => PlayClip(clip, volumeDb, null, loop);
        public ISoundHandle PlayAt(string clip, Vec3 position, float volumeDb = 0f) => PlayClip(clip, volumeDb, position, false);
        public ISoundHandle PlayUi(string clip, float volumeDb = 0f) => Play(clip, volumeDb);

        ISoundHandle PlayClip(string key, float db, Vec3? pos, bool loop)
        {
            if (string.IsNullOrEmpty(key)) return null;
            AudioClip clip = _clipResolver(key);
            if (clip == null) return null;
            AudioSource source = _sourceFactory();
            if (source == null) return null;

            source.clip = clip;
            source.volume = StoryAxes.DbToLinear(db);
            source.loop = loop;
            if (pos.HasValue)
            {
                source.spatialBlend = 1f;
                source.transform.position = StoryAxes.ToUnity(pos.Value);
            }
            else
            {
                source.spatialBlend = 0f;
            }
            source.Play();
            return new UnitySoundHandle(source, _onStop);
        }

        int ISfxService.VoiceCount => 0;
        ISoundHandle ISfxService.Voice(string clip) => null;
        ISoundHandle ISfxService.Attach(string clip, IPositionSource source, float volumeDb, Vec3 offset) => null;
        void ISfxService.HitConfirm(string kind) { }
        void ISfxService.Hurt(float amount) { }
        void ISfxService.Shot(Vec3 position, string kind, float volumeDb) { }
        void ISfxService.Explosion(Vec3 position, float power) { }
        void ISfxService.Concussion(float strength) { }
        void ISfxService.Impact(Vec3 position, string surface, float volumeDb) { }
        void ISfxService.Whiz(Vec3 position) { }
        void ISfxService.EchoTail(Vec3 source, float volumeDb, float pitch, string tailName) { }
        ISoundHandle ISfxService.ScreamAt(Vec3 position, float volumeDb) => null;
        void ISfxService.CrowdPanic(Vec3 center, float radius, float seconds) { }
        object ISfxService.Vehicle(IPositionSource body, string kind) => null;
        object ISfxService.Heli(IPositionSource body, string kind) => null;
        void ISfxService.SetRain(float k) { }
        void ISfxService.SetWind(float k) { }
        void ISfxService.ResetScene() { }
        void ISfxService.Calm() { }
    }
}
