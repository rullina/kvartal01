namespace Kvartal.Core.Controls
{
    /// <summary>Масштаб времени игры (Unity: Time.timeScale).</summary>
    public interface ITimeScale
    {
        float Scale { get; set; }
    }

    /// <summary>
    /// Пауза через масштаб времени. Хранит «игровой» масштаб (например, замедление Q), пока мир заморожен:
    /// пауза не затирает замедление, а замедление, запрошенное во время паузы, не снимает паузу.
    /// В Godot пауза дерева (get_tree().paused); в Unity мир стоит при Time.timeScale = 0, а Update и uGUI работают.
    /// </summary>
    public sealed class TimeScaleGate
    {
        readonly ITimeScale _time;
        float _game = 1f;

        public TimeScaleGate(ITimeScale time)
        {
            _time = time ?? throw new System.ArgumentNullException(nameof(time));
            if (time.Scale > 0f) _game = time.Scale;
        }

        public bool Frozen { get; private set; }

        /// <summary>Масштаб, который вернётся после паузы.</summary>
        public float GameScale => _game;

        public void Freeze()
        {
            if (Frozen) return;
            Frozen = true;
            if (_time.Scale > 0f) _game = _time.Scale;   // подхватить замедление, выставленное кем-то помимо шлюза
            _time.Scale = 0f;
        }

        public void Resume()
        {
            if (!Frozen) return;
            Frozen = false;
            _time.Scale = _game;
        }

        /// <summary>Игровой масштаб (замедление Q). Во время паузы только запоминается.</summary>
        public void SetGameScale(float scale)
        {
            if (scale < 0f) scale = 0f;
            _game = scale;
            if (!Frozen) _time.Scale = scale;
        }
    }
}
