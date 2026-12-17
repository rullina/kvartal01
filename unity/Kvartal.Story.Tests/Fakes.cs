using System.Collections.Generic;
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

    public sealed class FakeSound : ISoundHandle { public bool Stopped; public void Stop() { Stopped = true; } }

    public sealed class FakeSfx : ISfx
    {
        public List<FakeSound> Played = new List<FakeSound>();
        public ISoundHandle Play(string key, float db, Vec3? pos) { var s = new FakeSound(); Played.Add(s); return s; }
    }

    /// <summary>Записи голоса: ключ → длина. Пусто = записей нет (текущее состояние проекта).</summary>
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
