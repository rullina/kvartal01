namespace Kvartal.Story
{
    /// <summary>
    /// State from overlay.gd covers the subtitle, objective, prompt and skip button.
    /// Unity draws via uGUI/TMP. OverlayLayout computes the layout.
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
