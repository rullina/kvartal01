namespace Kvartal.Story
{
    /// <summary>
    /// Порт состояния overlay.gd: субтитр, цель, подсказка и кнопка пропуска.
    /// Рисование остаётся за Unity (uGUI/TMP), раскладку считает OverlayLayout.
    /// </summary>
    public sealed class StoryOverlay
    {
        public readonly SkipHold Skip = new SkipHold();

        public string Objective = "";
        public string Prompt = "";
        public string Speaker { get; private set; } = "";
        public string Text { get; private set; } = "";
        float _left;

        public bool HasSubtitle => Text.Length > 0;
        public float SecondsLeft => _left;

        public void Subtitle(string who, string line, float seconds)
        {
            Speaker = who ?? "";
            Text = line ?? "";
            _left = seconds;
        }

        public void ClearSubtitle() => Subtitle("", "", 0f);

        public void Tick(float dt)
        {
            if (_left <= 0f) return;
            _left -= dt;
            if (_left <= 0f) ClearSubtitle();
        }
    }
}
