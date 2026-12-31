using System;

namespace Kvartal.Story.Cutscenes
{
    /// <summary>One silent objective preview. The host restores the view on every exit.</summary>
    public sealed class ObjectiveSequence
    {
        const float Duration = 3.5f;
        readonly Timeline _timeline;
        readonly Action<float, float> _sample;
        bool _spaceHeld;

        public ObjectiveSequence(Timeline timeline, Action<float, float> sample)
        {
            _sample = sample ?? throw new ArgumentNullException(nameof(sample));
            _timeline = timeline ?? throw new ArgumentNullException(nameof(timeline));
        }

        public bool Active => _timeline.Active;
        public string Subtitle => _timeline.Overlay.Text;
        public float SkipProgress => _timeline.Overlay.Skip.Progress;

        public void Play(string objective)
        {
            if (Active || string.IsNullOrWhiteSpace(objective)) return;
            _spaceHeld = true; // Require a release before accepting Space, even on replay.
            _timeline.At(0f, () => _timeline.Overlay.Subtitle("", objective, Duration));
            _timeline.During(0f, Duration, Sample);
            try
            {
                _timeline.Play("mission-objective", Duration, null);
            }
            catch
            {
                Cancel();
                throw;
            }
        }

        void Sample(float t)
        {
            // Ease in and back symmetrically. Pulse the marker while the view holds.
            float edge = Math.Min(t, 1f - t);
            float travel = Mathx.Smoothstep01(edge / 0.30f);
            float fade = Mathx.Smoothstep01((edge - 0.12f) / 0.15f);
            float pulse = 0.84f + 0.16f * (float)Math.Cos(8d * Math.PI * t);
            _sample(travel, fade * pulse);
        }

        public void Tick(float unscaledSeconds, bool spaceHeld)
        {
            if (!Active) return;
            if (_spaceHeld != spaceHeld)
            {
                _spaceHeld = spaceHeld;
                _timeline.HandleKey(StoryKey.Space, spaceHeld, false);
            }
            if (!(unscaledSeconds > 0f) || float.IsInfinity(unscaledSeconds)) return;
            try
            {
                _timeline.Tick(unscaledSeconds);
            }
            catch
            {
                Cancel();
                throw;
            }
        }

        public void Cancel() => _timeline.Cancel();
    }
}
