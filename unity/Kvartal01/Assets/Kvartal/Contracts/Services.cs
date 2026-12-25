using System;

namespace Kvartal.Contracts
{
    // Godot autoloads (Sfx, Ballistics, Settings, Objectives in project.godot) were globally accessible by name.
    // C# uses the contracts below. Bootstrap (U-10) installs implementations and tests install fakes.

    /// <summary>Sound controllable after playback starts (Godot AudioStreamPlayer).</summary>
    public interface ISoundHandle
    {
        bool IsPlaying { get; }
        float VolumeDb { get; set; }
        void Stop();
    }

    /// <summary>
    /// Audio facade from scripts/sound/sound.gd (Godot Sfx autoload). Keep Godot clip and bus names.
    /// Sound/Data/sfx_usage.json lists actual game calls (U-70). Kvartal.Sound uses this interface
    /// through the ISfxClipBank extension of ISfxService.
    /// </summary>
    public interface ISfxService
    {
        bool HasClip(string clip);
        /// <summary>Number of Yarik voice clips currently playing (Sfx.voice_count).</summary>
        int VoiceCount { get; }
        /// <summary>Sfx.play(name, db, loop). Null if the clip is missing.</summary>
        ISoundHandle Play(string clip, float volumeDb = 0f, bool loop = false);
        /// <summary>Sfx.play_at.</summary>
        ISoundHandle PlayAt(string clip, Vec3 position, float volumeDb = 0f);
        /// <summary>Play nonspatial UI audio (Sfx.play_ui).</summary>
        ISoundHandle PlayUi(string clip, float volumeDb = 0f);
        /// <summary>Recorded voice only. The owner prohibits synthetic speech. If missing, return null and keep subtitles.</summary>
        ISoundHandle Voice(string clip);
        /// <summary>Attach sound to a moving object (Sfx.attach).</summary>
        ISoundHandle Attach(string clip, IPositionSource source, float volumeDb = 0f, Vec3 offset = default);

        void HitConfirm(string kind = "hit");
        void Hurt(float amount = 10f);
        void Shot(Vec3 position, string kind = "rifle", float volumeDb = 0f);
        void Explosion(Vec3 position, float power = 1f);
        void Concussion(float strength);
        void Impact(Vec3 position, string surface = SurfaceKinds.Stone, float volumeDb = 0f);
        void Whiz(Vec3 position);
        /// <summary>Wall echo (Sfx._echo_tail) used for helicopter machine gun bursts.</summary>
        void EchoTail(Vec3 source, float volumeDb, float pitch, string tailName = "far");
        ISoundHandle ScreamAt(Vec3 position, float volumeDb = 0f);
        void CrowdPanic(Vec3 center, float radius = 12f, float seconds = 20f);

        /// <summary>Vehicle audio on the body (Sfx.vehicle). Return the adapter's control object or null.</summary>
        object Vehicle(IPositionSource body, string kind = "car");
        /// <summary>Helicopter audio (Sfx.heli).</summary>
        object Heli(IPositionSource body, string kind = "police");
        void SetRain(float k);
        void SetWind(float k);
        /// <summary>Reset scene audio on chapter change (Sfx.reset_scene).</summary>
        void ResetScene();
        /// <summary>Silence after combat (Sfx.calm).</summary>
        void Calm();
    }

    /// <summary>Bullet facade from scripts/ballistics.gd (Godot Ballistics autoload).</summary>
    public interface IBallisticsService
    {
        /// <summary>Ballistics.fire simulates drag and gravity. Sources include "rifle", "mg", "yarik" and "police".</summary>
        void Fire(Vec3 origin, Vec3 velocity, double gravity, double drag, double damage, string source, bool tracer = false);
        /// <summary>Remove all bullets in flight (Ballistics.clear).</summary>
        void Clear();
    }

    /// <summary>Settings exposed to the game (Godot scripts/core/settings.gd).</summary>
    public interface ISettingsService
    {
        int Fov { get; }
        double Sensitivity { get; }
        bool InvertY { get; }
        /// <summary>Subtitles default to on by owner requirement.</summary>
        bool Subtitles { get; }
        bool Bob { get; }
        bool Shake { get; }
        bool Marker { get; }
        int Quality { get; }
        int AutoLevel { get; }
        /// <summary>Channel volume as a percentage (0..100) from settings.cfg. Unknown channels return 100.</summary>
        double Volume(string channel);
        /// <summary>Check the physical action key regardless of keyboard layout.</summary>
        bool Held(int action);
        string KeyName(int action);
        event Action Changed;
    }

    /// <summary>On-screen objective (Godot Objectives.goal = {"text", "target", "cinematic"}).</summary>
    public sealed class ObjectiveGoal
    {
        public static readonly ObjectiveGoal None = new ObjectiveGoal("");

        public readonly string Text;
        /// <summary>Point or moving object. Null means no marker.</summary>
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

    /// <summary>On-screen objective from scripts/core/objectives.gd (Godot Objectives autoload).</summary>
    public interface IObjectivesService
    {
        ObjectiveGoal Current { get; }
        void Set(ObjectiveGoal goal);
        void Clear();
        event Action<string> Changed;
    }

    /// <summary>
    /// Autoload access. Until Install supplies implementations, audio is silent, bullets cannot fire
    /// and settings use defaults. Reset restores these stubs for tests and scene changes.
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

    /// <summary>Defaults from settings.gd.</summary>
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
