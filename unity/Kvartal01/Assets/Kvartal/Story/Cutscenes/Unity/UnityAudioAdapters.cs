using System;
using System.Collections.Generic;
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
        readonly AudioSource _source;
        readonly Action<AudioSource> _onStop;

        public UnitySoundHandle(AudioSource source, Action<AudioSource> onStop = null)
        {
            _source = source;
            _onStop = onStop;
        }

        public void Stop()
        {
            if (_source != null) _source.Stop();
            _onStop?.Invoke(_source);
        }
    }

    /// <summary>
    /// Адаптер <see cref="ISfx"/> для звуков таймлайна (2D при pos == null, 3D с переворотом Z при pos != null).
    /// Timeline вызывает Stop() только при пропуске или отмене, естественное завершение звук не обрывает.
    /// </summary>
    public sealed class UnityStorySfx : ISfx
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

        public ISoundHandle Play(string key, float db, Vec3? pos)
        {
            if (string.IsNullOrEmpty(key)) return null;
            AudioClip clip = _clipResolver(key);
            if (clip == null) return null;
            AudioSource source = _sourceFactory();
            if (source == null) return null;

            source.clip = clip;
            source.volume = StoryAxes.DbToLinear(db);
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
    }
}
