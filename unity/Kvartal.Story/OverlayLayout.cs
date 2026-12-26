using System;

namespace Kvartal.Story
{
    public readonly struct Rect
    {
        public readonly float X, Y, W, H;
        public Rect(float x, float y, float w, float h) { X = x; Y = y; W = w; H = h; }
        public override string ToString() => "[" + X + "," + Y + " " + W + "x" + H + "]";
    }

    /// <summary>
    /// Layout from overlay.gd._draw covers UI scale, black bars, subtitles and prompts.
    /// Unity supplies text width and height from TMP because the engine font is unknown here.
    /// </summary>
    public static class OverlayLayout
    {
        /// <summary>UI scale from 0.72 to 3 based on window size, relative to 1280x900.</summary>
        public static float Unit(float width, float height) =>
            Math.Max(0.72f, Math.Min(3f, Math.Min(height / 900f, width / 1280f)));

        public static int SmallFont(float unit) => Mathx.RoundI(unit * 19f);
        public static int NormalFont(float unit) => Mathx.RoundI(26f * unit);

        /// <summary>Maximum subtitle line width.</summary>
        public static float SubtitleWrapWidth(float width, float unit) => Math.Min(width * 0.86f, unit * 1030f);

        /// <summary>Height of each black bar at the top and bottom of cinematic shots.</summary>
        public static float LetterboxHeight(float height) => height * 0.043f;

        /// <summary>Subtitle panel. textWidth and textHeight measure wrapped text. speakerWidth measures the speaker's name.</summary>
        public static Rect SubtitleBox(float width, float height, float unit, float textWidth, float textHeight,
            float speakerWidth, bool skipVisible)
        {
            float h = textHeight + 48f * unit;
            float margin = Math.Max(68f * unit, skipVisible ? 0f : 66f);
            float y = height - h - margin;
            float w = Math.Max(textWidth, speakerWidth) + 50f * unit;
            return new Rect((width - w) * 0.5f, y, w, h);
        }

        /// <summary>Center the prompt panel (for example, “E — Open”) at 65% of the screen height.</summary>
        public static Rect PromptBox(float width, float height, float unit, float textWidth, float textHeight)
        {
            float w = textWidth + 28f * unit;
            float h = textHeight + 10f * unit;
            return new Rect(width * 0.5f - w * 0.5f, height * 0.65f - 7f * unit - h * 0.5f, w, h);
        }

        /// <summary>Show the objective panel at the top left.</summary>
        public static Rect ObjectiveBox(float unit, float blockWidth, float blockHeight) =>
            new Rect(16f, Math.Max(60f, 58f * unit), blockWidth + 24f * unit, blockHeight + 12f * unit);
    }
}
