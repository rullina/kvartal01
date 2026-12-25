using System;
using System.Collections.Generic;
using Kvartal.Contracts;

namespace Kvartal.Story
{
    /// <summary>
    /// Port of story/cutscenes/timeline.gd with one director per world. One-shot events (At) and continuous movements
    /// (During) share the Tick(dt) clock. Call it from Unity's FixedUpdate, the equivalent of _physics_process.
    /// Skipping runs only the scene exit and discards deferred events.
    /// </summary>
    public sealed class Timeline
    {
        sealed class Cue { public float Time; public Action Action; }
        sealed class Track { public float Start, End; public Action<float> Callback; }

        readonly ITimelineHost _host;
        readonly ISfxService _sfx;
        readonly SpeechService _speech;
        readonly List<Cue> _cues = new List<Cue>();
        readonly List<Track> _tracks = new List<Track>();
        readonly List<ISoundHandle> _sounds = new List<ISoundHandle>();

        Action _exit;
        Action _abort;
        Action _interact;
        object _before;

        public readonly StoryOverlay Overlay = new StoryOverlay();

        public bool Active { get; private set; }
        public string SceneId { get; private set; } = "";
        public float Elapsed { get; private set; }
        public float Duration { get; private set; }

        /// <summary>Scene ID and skipped flag.</summary>
        public event Action<string, bool> Finished;

        public Timeline(ITimelineHost host, ISfxService sfx, SpeechService speech)
        {
            _host = host ?? throw new ArgumentNullException(nameof(host));
            _sfx = sfx;
            _speech = speech ?? throw new ArgumentNullException(nameof(speech));
            _speech.Spoken += Overlay.Subtitle;
            Overlay.Skip.Skipped += Skip;
            Overlay.Skip.Tapped += Use;
        }

        // ---------- authoring calls (before Play) ----------

        /// <summary>Events at the same time run in the order the author specified.</summary>
        public void At(float time, Action action)
        {
            int index = _cues.Count;
            while (index > 0 && _cues[index - 1].Time > time) index--;
            _cues.Insert(index, new Cue { Time = time, Action = action });
        }

        /// <summary>The callback receives progress from 0 to 1. Apply the final position
        /// even if a single tick crosses the end of a short interval.</summary>
        public void During(float start, float end, Action<float> callback)
        {
            if (!(end > start)) throw new ArgumentException("end must be greater than start");
            _tracks.Add(new Track { Start = start, End = end, Callback = callback });
        }

        public void Shot(float start, float end, Vec3 eye, Vec3 to, Vec3 focus, Vec3 target, float fov)
        {
            During(start, end, t =>
            {
                float u = Mathx.Smoothstep01(t);
                Frame(Vec3.Lerp(eye, to, u), Vec3.Lerp(focus, target, u), fov);
            });
        }

        public void Frame(Vec3 eye, Vec3 focus, float fov) => _host.SetCamera(eye, focus, fov);

        public void Line(float time, string voice, string text, float seconds) =>
            At(time, () => _speech.Say(voice, text, seconds));

        public void Sound(float time, string key, float db, Vec3? pos = null) =>
            At(time, () =>
            {
                ISoundHandle source = _sfx == null ? null : (pos.HasValue ? _sfx.PlayAt(key, pos.Value, db) : _sfx.Play(key, db));
                if (source != null) _sounds.Add(source);
            });

        // ---------- playback ----------

        public void Play(string id, float seconds, Action onEnd, Action onCancel = null)
        {
            if (Active) throw new InvalidOperationException("Scene already running: " + SceneId);
            if (!(seconds > 0f)) throw new ArgumentOutOfRangeException(nameof(seconds));
            Active = true;
            SceneId = id;
            Duration = seconds;
            Elapsed = 0f;
            _exit = onEnd;
            _abort = onCancel;
            _before = _host.Begin();
            Overlay.ClearSubtitle();
            Overlay.Skip.Show();
            Sample();
        }

        /// <summary>Scene clock. dt is the physics step. timeScale is the game time scale used for hold-to-skip.</summary>
        public void Tick(float dt, float timeScale = 1f)
        {
            if (!Active) return;
            Overlay.Skip.Tick(dt, timeScale);
            if (!Active) return; // skipping may have ended the scene
            Overlay.Tick(dt);
            Elapsed = Math.Min(Elapsed + dt, Duration);
            Sample();
            if (Active && Elapsed >= Duration) Finish(false, false);
        }

        void Sample()
        {
            while (_cues.Count > 0 && _cues[0].Time <= Elapsed)
            {
                Action action = _cues[0].Action;
                _cues.RemoveAt(0);
                action?.Invoke();
                if (!Active) return;
            }
            foreach (Track track in _tracks.ToArray())
            {
                if (!Active) return;
                if (Elapsed < track.Start) continue;
                float u = Mathx.InverseLerp(track.Start, track.End, Elapsed);
                track.Callback(Math.Min(u, 1f));
            }
            _tracks.RemoveAll(t => !(Elapsed < t.End));
        }

        /// <summary>Shorten the wait for an action while preserving the sequence that follows it (e.g. a jump).
        /// Discard events before time.</summary>
        public void AdvanceTo(float time)
        {
            if (!Active || time <= Elapsed) return;
            while (_cues.Count > 0 && _cues[0].Time < time) _cues.RemoveAt(0);
            Elapsed = Math.Min(time, Duration);
            Sample();
        }

        // ---------- input ----------

        public void Prompt(string text = "", Action callback = null)
        {
            Overlay.Prompt = text ?? "";
            _interact = callback;
        }

        void Use()
        {
            if (Active) _interact?.Invoke();
        }

        /// <summary>Return true if the key event was consumed. Space handles hold-to-skip and E triggers the scene prompt.</summary>
        public bool HandleKey(StoryKey key, bool pressed, bool echo)
        {
            if (!Active) return false;
            switch (key)
            {
                case StoryKey.Space:
                    return Overlay.Skip.HandleSpace(pressed, echo);
                case StoryKey.Interact:
                    if (pressed && !echo) Use();
                    return true;
                default:
                    return false;
            }
        }

        public void FocusLost() => Overlay.Skip.FocusLost();

        public void Skip()
        {
            if (Active) Finish(true, false);
        }

        public void Cancel()
        {
            if (Active) Finish(false, true);
            Overlay.Objective = "";
            Overlay.ClearSubtitle();
        }

        void Finish(bool skipped, bool cancelled)
        {
            string id = SceneId;
            Action onEnd = cancelled ? _abort : _exit;
            Active = false;
            _exit = null;
            _abort = null;
            _cues.Clear();
            _tracks.Clear();
            Prompt();
            Overlay.Skip.Hide();
            Overlay.ClearSubtitle();
            if (skipped || cancelled)
            {
                foreach (ISoundHandle source in _sounds) source.Stop();
            }
            _sounds.Clear();
            _speech.Stop();
            _host.End(_before);
            _before = null;
            onEnd?.Invoke();
            if (!cancelled)
            {
                Finished?.Invoke(id, skipped);
                GameEvents.Publish(new TimelineFinished(id, skipped));
            }
        }
    }
}
