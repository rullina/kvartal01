using System;

namespace Kvartal.Story
{
    /// <summary>
    /// Порт skip_hold.gd: удержание пробела 0,85 с пропускает кадр, короткое нажатие даёт tapped.
    /// Нажатие до показа и автоповтор клавиши отсчёт не запускают.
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

        /// <summary>Окно потеряло фокус.</summary>
        public void FocusLost() => Reset();

        /// <summary>Событие пробела. Возвращает true, если оно поглощено (пока кнопка видна).</summary>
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

        /// <param name="dt">Секунды кадра.</param>
        /// <param name="timeScale">Масштаб времени игры; удержание считается по реальному времени.</param>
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

        /// <summary>Доля заполнения полоски 0..1.</summary>
        public float Progress => Mathx.Clamp01(Held / HoldSeconds);
    }
}
