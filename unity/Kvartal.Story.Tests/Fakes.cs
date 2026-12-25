using System.Collections.Generic;
using Kvartal.Contracts;
using Kvartal.Story;

namespace Kvartal.Story.Tests
{
    public sealed class FakeHost : ITimelineHost
    {
        public bool ControlsEnabled = true, HudVisible = true, Invulnerable, PlayerVisible = true, PlayerPhysics = true;
        public bool OnPlayerCamera = true;
        public Vec3 CameraEye; public Vec3 CameraFocus; public float CameraFov;
        public int Begins, Ends;
        public List<string> Log = new List<string>();

        public object Begin()
        {
            Begins++;
            var before = new[] { ControlsEnabled, HudVisible, Invulnerable, PlayerVisible, PlayerPhysics };
            ControlsEnabled = false; Invulnerable = true; PlayerVisible = false; PlayerPhysics = false; HudVisible = false;
            OnPlayerCamera = false;
            return before;
        }

        public void End(object snapshot)
        {
            Ends++;
            var b = (bool[])snapshot;
            ControlsEnabled = b[0]; HudVisible = b[1]; Invulnerable = b[2]; PlayerVisible = b[3]; PlayerPhysics = b[4];
            OnPlayerCamera = true;
        }

        public void SetCamera(Vec3 eye, Vec3 focus, float fov) { CameraEye = eye; CameraFocus = focus; CameraFov = fov; }
    }

    public sealed class FakeSound : ISoundHandle
    {
        public bool Stopped;
        public bool IsPlaying => !Stopped;
        public float VolumeDb { get; set; }
        public void Stop() { Stopped = true; }
    }

    public sealed class FakeSfx : ISfxService
    {
        public readonly List<FakeSound> Played = new List<FakeSound>();
        public readonly List<(string clip, float db, Vec3? pos)> Calls = new List<(string, float, Vec3?)>();

        public bool HasClip(string clip) => true;
        public int VoiceCount => 0;

        public ISoundHandle Play(string clip, float volumeDb = 0f, bool loop = false)
        {
            var s = new FakeSound { VolumeDb = volumeDb };
            Played.Add(s);
            Calls.Add((clip, volumeDb, null));
            return s;
        }

        public ISoundHandle PlayAt(string clip, Vec3 position, float volumeDb = 0f)
        {
            var s = new FakeSound { VolumeDb = volumeDb };
            Played.Add(s);
            Calls.Add((clip, volumeDb, position));
            return s;
        }

        public ISoundHandle PlayUi(string clip, float volumeDb = 0f) => Play(clip, volumeDb);
        public ISoundHandle Voice(string clip) => null;
        public ISoundHandle Attach(string clip, IPositionSource source, float volumeDb = 0f, Vec3 offset = default) => null;
        public void HitConfirm(string kind = "hit") { }
        public void Hurt(float amount = 10f) { }
        public void Shot(Vec3 position, string kind = "rifle", float volumeDb = 0f) { }
        public void Explosion(Vec3 position, float power = 1f) { }
        public void Concussion(float strength) { }
        public void Impact(Vec3 position, string surface = SurfaceKinds.Stone, float volumeDb = 0f) { }
        public void Whiz(Vec3 position) { }
        public void EchoTail(Vec3 source, float volumeDb, float pitch, string tailName = "far") { }
        public ISoundHandle ScreamAt(Vec3 position, float volumeDb = 0f) => null;
        public void CrowdPanic(Vec3 center, float radius = 12f, float seconds = 20f) { }
        public object Vehicle(IPositionSource body, string kind = "car") => null;
        public object Heli(IPositionSource body, string kind = "police") => null;
        public void SetRain(float k) { }
        public void SetWind(float k) { }
        public void ResetScene() { }
        public void Calm() { }
    }

    /// <summary>Voice recordings map keys to durations. An empty map means no recordings, as in the current project.</summary>
    public sealed class FakeVoice : IVoiceOutput
    {
        public Dictionary<string, float> Recordings = new Dictionary<string, float>();
        public List<string> Played = new List<string>();
        public int Stops;
        public float? Play(string key)
        {
            if (!Recordings.TryGetValue(key, out float len)) return null;
            Played.Add(key);
            return len;
        }
        public void Stop() { Stops++; }
    }

    public sealed class Rig
    {
        public readonly FakeHost Host = new FakeHost();
        public readonly FakeSfx Sfx = new FakeSfx();
        public readonly FakeVoice Voice = new FakeVoice();
        public readonly SpeechService Speech;
        public readonly Timeline Film;

        public Rig()
        {
            Speech = new SpeechService(Voice);
            Film = new Timeline(Host, Sfx, Speech);
        }

        public const float Dt = 1f / 60f;

        public void Frames(int n) { for (int i = 0; i < n; i++) Film.Tick(Dt); }

        public void Key(StoryKey key, bool pressed = true, bool echo = false) => Film.HandleKey(key, pressed, echo);
    }
}
