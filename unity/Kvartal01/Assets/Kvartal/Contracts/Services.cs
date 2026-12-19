using System;

namespace Kvartal.Contracts
{
    // Автозагрузки Godot (Sfx, Ballistics, Settings, Objectives из project.godot) вызывались откуда угодно по имени.
    // В C# их место занимают контракты ниже; реализацию ставит Bootstrap (U-10), тесты ставят подделки.

    /// <summary>Звук, которым можно управлять после запуска (AudioStreamPlayer в Godot).</summary>
    public interface ISoundHandle
    {
        bool IsPlaying { get; }
        float VolumeDb { get; set; }
        void Stop();
    }

    /// <summary>
    /// Фасад звука. Godot: scripts/sound/sound.gd (автозагрузка Sfx). Имена клипов и шины как в Godot.
    /// Список реальных вызовов игры лежит в Sound/Data/sfx_usage.json (U-70); модуль Kvartal.Sound
    /// переключён на этот интерфейс (расширение банка клипов ISfxClipBank наследует ISfxService).
    /// </summary>
    public interface ISfxService
    {
        bool HasClip(string clip);
        /// <summary>Сколько голосов Ярика играет сейчас (Sfx.voice_count).</summary>
        int VoiceCount { get; }
        /// <summary>Sfx.play(name, db, loop). null — клипа нет.</summary>
        ISoundHandle Play(string clip, float volumeDb = 0f, bool loop = false);
        /// <summary>Sfx.play_at.</summary>
        ISoundHandle PlayAt(string clip, Vec3 position, float volumeDb = 0f);
        /// <summary>Sfx.play_ui: звук интерфейса без позиции.</summary>
        ISoundHandle PlayUi(string clip, float volumeDb = 0f);
        /// <summary>Запись голоса. Синтетика запрещена правилом владельца: нет записи — null, остаются субтитры.</summary>
        ISoundHandle Voice(string clip);
        /// <summary>Крепит звук к движущемуся объекту (Sfx.attach).</summary>
        ISoundHandle Attach(string clip, IPositionSource source, float volumeDb = 0f, Vec3 offset = default);

        void HitConfirm(string kind = "hit");
        void Hurt(float amount = 10f);
        void Shot(Vec3 position, string kind = "rifle", float volumeDb = 0f);
        void Explosion(Vec3 position, float power = 1f);
        void Concussion(float strength);
        void Impact(Vec3 position, string surface = SurfaceKinds.Stone, float volumeDb = 0f);
        void Whiz(Vec3 position);
        /// <summary>Эхо от стен (Sfx._echo_tail): его зовёт вертолёт для очереди пулемёта.</summary>
        void EchoTail(Vec3 source, float volumeDb, float pitch, string tailName = "far");
        ISoundHandle ScreamAt(Vec3 position, float volumeDb = 0f);
        void CrowdPanic(Vec3 center, float radius = 12f, float seconds = 20f);

        /// <summary>Звук машины на кузове (Sfx.vehicle); возвращает управляющий объект адаптера или null.</summary>
        object Vehicle(IPositionSource body, string kind = "car");
        /// <summary>Звук вертолёта (Sfx.heli).</summary>
        object Heli(IPositionSource body, string kind = "police");
        void SetRain(float k);
        void SetWind(float k);
        /// <summary>Сброс звуков сцены при смене главы (Sfx.reset_scene).</summary>
        void ResetScene();
        /// <summary>Тишина после боя (Sfx.calm).</summary>
        void Calm();
    }

    /// <summary>Фасад пуль. Godot: scripts/ballistics.gd (автозагрузка Ballistics).</summary>
    public interface IBallisticsService
    {
        /// <summary>Ballistics.fire: пуля с сопротивлением и гравитацией; source: "rifle", "mg", "yarik", "police"...</summary>
        void Fire(Vec3 origin, Vec3 velocity, double gravity, double drag, double damage, string source, bool tracer = false);
        /// <summary>Убрать все летящие пули (Ballistics.clear).</summary>
        void Clear();
    }

    /// <summary>Что остальной игре видно из настроек. Godot: scripts/core/settings.gd.</summary>
    public interface ISettingsService
    {
        int Fov { get; }
        double Sensitivity { get; }
        bool InvertY { get; }
        /// <summary>Субтитры включены по умолчанию (правило владельца).</summary>
        bool Subtitles { get; }
        bool Bob { get; }
        bool Shake { get; }
        bool Marker { get; }
        int Quality { get; }
        int AutoLevel { get; }
        /// <summary>Громкость канала в процентах 0..100, как в settings.cfg; неизвестный канал даёт 100.</summary>
        double Volume(string channel);
        /// <summary>Нажата ли клавиша действия (физическая, не зависит от раскладки).</summary>
        bool Held(int action);
        string KeyName(int action);
        event Action Changed;
    }

    /// <summary>Цель на экране. Godot: Objectives.goal = {"text", "target", "cinematic"}.</summary>
    public sealed class ObjectiveGoal
    {
        public static readonly ObjectiveGoal None = new ObjectiveGoal("");

        public readonly string Text;
        /// <summary>Точка или движущийся объект; null — маркера нет.</summary>
        public readonly IPositionSource Target;
        public readonly Vec3? Point;
        public readonly bool Cinematic;

        public ObjectiveGoal(string text, IPositionSource target = null, bool cinematic = false)
        {
            Text = text ?? ""; Target = target; Cinematic = cinematic;
        }

        public ObjectiveGoal(string text, Vec3 point, bool cinematic = false)
        {
            Text = text ?? ""; Point = point; Cinematic = cinematic;
        }

        public bool IsEmpty => Text.Length == 0 && Target == null && !Point.HasValue && !Cinematic;
    }

    /// <summary>Цель на экране. Godot: scripts/core/objectives.gd (автозагрузка Objectives).</summary>
    public interface IObjectivesService
    {
        ObjectiveGoal Current { get; }
        void Set(ObjectiveGoal goal);
        void Clear();
        event Action<string> Changed;
    }

    /// <summary>
    /// Точка доступа к автозагрузкам. До установки реализации стоят пустые: звук молчит, пули не летят,
    /// настройки по умолчанию. Install ставит реализацию, Reset возвращает пустые (для тестов и смены сцены).
    /// </summary>
    public static class Services
    {
        public static ISfxService Sfx { get; private set; } = NullSfx.Instance;
        public static IBallisticsService Ballistics { get; private set; } = NullBallistics.Instance;
        public static ISettingsService Settings { get; private set; } = DefaultSettings.Instance;
        public static IObjectivesService Objectives { get; private set; } = NullObjectives.Instance;

        public static void Install(ISfxService sfx) => Sfx = sfx ?? NullSfx.Instance;
        public static void Install(IBallisticsService ballistics) => Ballistics = ballistics ?? NullBallistics.Instance;
        public static void Install(ISettingsService settings) => Settings = settings ?? DefaultSettings.Instance;
        public static void Install(IObjectivesService objectives) => Objectives = objectives ?? NullObjectives.Instance;

        public static void Reset()
        {
            Sfx = NullSfx.Instance;
            Ballistics = NullBallistics.Instance;
            Settings = DefaultSettings.Instance;
            Objectives = NullObjectives.Instance;
        }
    }

    public sealed class NullSfx : ISfxService
    {
        public static readonly NullSfx Instance = new NullSfx();
        public bool HasClip(string clip) => false;
        public int VoiceCount => 0;
        public void EchoTail(Vec3 source, float volumeDb, float pitch, string tailName = "far") { }
        public object Vehicle(IPositionSource body, string kind = "car") => null;
        public object Heli(IPositionSource body, string kind = "police") => null;
        public ISoundHandle Play(string clip, float volumeDb = 0f, bool loop = false) => null;
        public ISoundHandle PlayAt(string clip, Vec3 position, float volumeDb = 0f) => null;
        public ISoundHandle PlayUi(string clip, float volumeDb = 0f) => null;
        public ISoundHandle Voice(string clip) => null;
        public ISoundHandle Attach(string clip, IPositionSource source, float volumeDb = 0f, Vec3 offset = default) => null;
        public void HitConfirm(string kind = "hit") { }
        public void Hurt(float amount = 10f) { }
        public void Shot(Vec3 position, string kind = "rifle", float volumeDb = 0f) { }
        public void Explosion(Vec3 position, float power = 1f) { }
        public void Concussion(float strength) { }
        public void Impact(Vec3 position, string surface = SurfaceKinds.Stone, float volumeDb = 0f) { }
        public void Whiz(Vec3 position) { }
        public ISoundHandle ScreamAt(Vec3 position, float volumeDb = 0f) => null;
        public void CrowdPanic(Vec3 center, float radius = 12f, float seconds = 20f) { }
        public void SetRain(float k) { }
        public void SetWind(float k) { }
        public void ResetScene() { }
        public void Calm() { }
    }

    public sealed class NullBallistics : IBallisticsService
    {
        public static readonly NullBallistics Instance = new NullBallistics();
        public void Fire(Vec3 origin, Vec3 velocity, double gravity, double drag, double damage, string source, bool tracer = false) { }
        public void Clear() { }
    }

    /// <summary>Значения settings.gd по умолчанию.</summary>
    public sealed class DefaultSettings : ISettingsService
    {
        public static readonly DefaultSettings Instance = new DefaultSettings();
        public int Fov => 94;
        public double Sensitivity => 1.0;
        public bool InvertY => false;
        public bool Subtitles => true;
        public bool Bob => true;
        public bool Shake => true;
        public bool Marker => true;
        public int Quality => -1;
        public int AutoLevel => 3;
        public double Volume(string channel) => 100.0;
        public bool Held(int action) => false;
        public string KeyName(int action) => "";
        public event Action Changed { add { } remove { } }
    }

    public sealed class NullObjectives : IObjectivesService
    {
        public static readonly NullObjectives Instance = new NullObjectives();
        public ObjectiveGoal Current => ObjectiveGoal.None;
        public void Set(ObjectiveGoal goal) { }
        public void Clear() { }
        public event Action<string> Changed { add { } remove { } }
    }
}
