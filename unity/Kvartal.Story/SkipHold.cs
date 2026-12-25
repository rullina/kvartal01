using System;

namespace Kvartal.Story
{
    /// <summary>
    /// As in skip_hold.gd, hold Space for 0.85 s to skip the shot or tap briefly to trigger tapped.
    /// Presses before the button appears and key repeats do not start the timer.
    /// </summary>
    public sealed class SkipHold
    {
        public const float HoldSeconds = 0.85f;

        public event Action Skipped;
        public event Action Tapped;

        public float Held { get; private set; }
        public bool Visible { get; private set; }
        bool _processing;

        public bool Counting => _processing;

        public void Show()
        {
            if (Visible) return;
            Visible = true;
            Reset();
        }

        public void Hide()
        {
            if (!Visible) return;
            Visible = false;
            Reset();
        }

        public void Reset()
        {
            Held = 0f;
            _processing = false;
        }

        /// <summary>The window lost focus.</summary>
        public void FocusLost() => Reset();

        /// <summary>Handle a Space event. Return true when the visible button consumes the event.</summary>
        public bool HandleSpace(bool pressed, bool echo)
        {
            if (!Visible) return false;
            if (echo) return true;
            if (pressed)
            {
                _processing = true;
            }
            else if (_processing)
            {
                Reset();
                Tapped?.Invoke();
            }
            return true;
        }

        /// <param name="dt">Frame duration in seconds.</param>
        /// <param name="timeScale">Game time scale. Measure the hold in real time.</param>
        public void Tick(float dt, float timeScale = 1f)
        {
            if (!_processing) return;
            Held += dt / (timeScale > 0f ? timeScale : 1f);
            if (Held >= HoldSeconds)
            {
                Reset();
                Skipped?.Invoke();
            }
        }

        /// <summary>Progress bar fill fraction from 0 to 1.</summary>
        public float Progress => Mathx.Clamp01(Held / HoldSeconds);
    }
}
