using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Audio;

namespace Kvartal.Core.State.UnityAdapters
{
    /// <summary>
    /// Реализация <see cref="IAudioMixer"/> поверх Unity <see cref="AudioMixer"/>.
    /// Управляет exposed-параметрами громкости шин (по умолчанию "<bus>Volume" или по явному словарю);
    /// при mute выставляет −80 дБ. Без микшера или exposed-параметра Master использует <see cref="AudioListener.volume"/>.
    /// </summary>
    public sealed class UnityAudioMixerAdapter : IAudioMixer
    {
        public const float MuteDb = -80f;
        public const float MaxDb = 20f;

        readonly AudioMixer _mixer;
        readonly Func<string, string> _paramName;

        public bool LastSetSucceeded { get; private set; } = true;
        public int MissingParamCount { get; private set; }
        public event Action<string, string> MissingParameter;

        /// <summary>Общая громкость через слушателя для сцены с несколькими путями вывода звука.</summary>
        public UnityAudioMixerAdapter() { }

        public UnityAudioMixerAdapter(AudioMixer mixer, Func<string, string> paramName = null)
        {
            _mixer = mixer ?? throw new ArgumentNullException(nameof(mixer));
            _paramName = paramName ?? (bus => bus + "Volume");
        }

        public UnityAudioMixerAdapter(AudioMixer mixer, IDictionary<string, string> paramMap)
            : this(mixer, bus => paramMap != null && paramMap.TryGetValue(bus, out string mapped) ? mapped : bus + "Volume")
        {
        }

        public void SetBus(string bus, bool mute, double db)
        {
            if (string.IsNullOrEmpty(bus)) return;
            float clamped = mute ? MuteDb : Mathf.Clamp((float)db, MuteDb, MaxDb);
            if (_mixer != null)
            {
                string param = _paramName(bus);
                LastSetSucceeded = _mixer.SetFloat(param, clamped);
                if (LastSetSucceeded) return;
                MissingParamCount++;
                MissingParameter?.Invoke(bus, param);
            }
            if (string.Equals(bus, "Master", StringComparison.OrdinalIgnoreCase))
                AudioListener.volume = mute ? 0f : Mathf.Clamp((float)Math.Pow(10.0, clamped / 20.0), 0f, 1f);
        }
    }

    /// <summary>
    /// Пути хранения settings.cfg, устаревшего quality.cfg и checkpoint.save в <see cref="Application.persistentDataPath"/>.
    /// </summary>
    public static class UnityCorePaths
    {
        public const string LegacyQualityFile = "quality.cfg";

        public static string SettingsPath(string rootDir = null) =>
            Path.Combine(ResolveRoot(rootDir), Settings.DefaultFile);

        public static string LegacyQualityPath(string rootDir = null) =>
            Path.Combine(ResolveRoot(rootDir), LegacyQualityFile);

        public static string CheckpointPath(string rootDir = null) =>
            Path.Combine(ResolveRoot(rootDir), CheckpointStore.DefaultFile);

        /// <summary>Настраивает пути Settings и CheckpointStore и загружает настройки с миграцией quality.cfg.</summary>
        public static void ConfigureAndLoad(Settings settings, string rootDir = null)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            string root = ResolveRoot(rootDir);
            if (!string.IsNullOrEmpty(root)) Directory.CreateDirectory(root);

            CheckpointStore.SlotPath = CheckpointPath(root);
            LoadSettings(settings, root);
        }

        /// <summary>Загружает настройки для сцены, использующей собственный жизненный цикл сохранений.</summary>
        public static void LoadSettings(Settings settings, string rootDir = null)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            settings.ConfigPath = SettingsPath(rootDir);
            string legacyPath = LegacyQualityPath(rootDir);
            ConfigFile cfg = ConfigFile.Load(settings.ConfigPath);
            ConfigFile legacy = File.Exists(legacyPath) ? ConfigFile.Load(legacyPath) : null;
            settings.Load(cfg, legacy);
        }

        static string ResolveRoot(string rootDir) =>
            !string.IsNullOrEmpty(rootDir) ? rootDir : Application.persistentDataPath;
    }

    /// <summary>Синхронизирует вертикальный FOV камеры Unity по <see cref="Settings.VerticalFov"/>.</summary>
    public sealed class UnityCameraFovSync
    {
        readonly Settings _settings;
        readonly Camera _camera;

        public UnityCameraFovSync(Settings settings, Camera camera)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _camera = camera ?? throw new ArgumentNullException(nameof(camera));
        }

        public void Apply(float aspectOverride = 0f)
        {
            float aspect = aspectOverride > 0f
                ? aspectOverride
                : (_camera.aspect > 0f ? _camera.aspect : (float)Screen.width / Math.Max(1, Screen.height));
            _camera.fieldOfView = (float)_settings.VerticalFov(aspect);
        }
    }
}
