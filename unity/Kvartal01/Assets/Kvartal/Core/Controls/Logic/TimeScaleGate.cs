namespace Kvartal.Core.Controls
{
    /// <summary>Game time scale (Unity Time.timeScale).</summary>
    public interface ITimeScale
    {
        float Scale { get; set; }
    }

    /// <summary>
    /// Pause by freezing the world and saving the gameplay time scale (e.g. Q slow motion).
    /// Pausing preserves slow motion and requesting slow motion during pause keeps the world frozen.
    /// Godot pauses the tree (get_tree().paused). Unity Time.timeScale = 0 stops the world while Update and uGUI run.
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

        /// <summary>Time scale to restore on resume.</summary>
        public float GameScale => _game;

        public void Freeze()
        {
            if (Frozen) return;
            Frozen = true;
            if (_time.Scale > 0f) _game = _time.Scale;   // Pick up slow motion set outside the gate.
            _time.Scale = 0f;
        }

        public void Resume()
        {
            if (!Frozen) return;
            Frozen = false;
            _time.Scale = _game;
        }

        /// <summary>Gameplay scale (Q slow motion). While paused, only store the value.</summary>
        public void SetGameScale(float scale)
        {
            if (scale < 0f) scale = 0f;
            _game = scale;
            if (!Frozen) _time.Scale = scale;
        }
    }
}
