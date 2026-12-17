using System;

namespace Kvartal.Story.Cutscenes
{
    public readonly struct TextSize
    {
        public readonly float Width;
        public readonly float Height;

        public TextSize(float width, float height)
        {
            Width = width;
            Height = height;
        }
    }

    /// <summary>Измерение текста шрифтом движка (uGUI / TMP) для точного расчёта плашек OverlayLayout.</summary>
    public interface ITextMeasurer
    {
        TextSize MeasureLine(string text, int fontSize);
        TextSize MeasureWrapped(string text, int fontSize, float maxWidth);
    }

    /// <summary>Приближённый измеритель без шрифта (для тестов и фолбэка при отсутствии UI-текста).</summary>
    public sealed class FallbackTextMeasurer : ITextMeasurer
    {
        public static readonly FallbackTextMeasurer Instance = new FallbackTextMeasurer();

        public TextSize MeasureLine(string text, int fontSize)
        {
            if (string.IsNullOrEmpty(text)) return new TextSize(0f, fontSize);
            return new TextSize(text.Length * fontSize * 0.55f, fontSize * 1.2f);
        }

        public TextSize MeasureWrapped(string text, int fontSize, float maxWidth)
        {
            if (string.IsNullOrEmpty(text)) return new TextSize(0f, 0f);
            float lineWidth = text.Length * fontSize * 0.55f;
            float clamped = maxWidth > 0f ? Math.Min(lineWidth, maxWidth) : lineWidth;
            int lines = maxWidth > 0f ? Math.Max(1, (int)Math.Ceiling(lineWidth / maxWidth)) : 1;
            return new TextSize(clamped, lines * fontSize * 1.25f);
        }
    }

    /// <summary>Готовый кадр раскладки оверлея (субтитры, цель, подсказка, полосы, пропуск) для uGUI/TMP.</summary>
    public readonly struct OverlayRenderState
    {
        public readonly float ScreenWidth;
        public readonly float ScreenHeight;
        public readonly float Unit;
        public readonly int SmallFont;
        public readonly int NormalFont;
        public readonly int SkipFont;

        public readonly bool ShowLetterbox;
        public readonly float LetterboxHeight;

        public readonly bool ShowSkip;
        public readonly string SkipLabel;
        public readonly float SkipProgress;
        public readonly Rect SkipRect;

        public readonly bool ShowObjective;
        public readonly string ObjectiveText;
        public readonly Rect ObjectiveRect;

        public readonly bool ShowPrompt;
        public readonly string PromptText;
        public readonly Rect PromptRect;

        public readonly bool ShowSubtitle;
        public readonly string SpeakerUpper;
        public readonly string SubtitleText;
        public readonly float SubtitleWrapWidth;
        public readonly Rect SubtitleRect;

        public OverlayRenderState(
            float screenWidth, float screenHeight, float unit, int smallFont, int normalFont, int skipFont,
            bool showLetterbox, float letterboxHeight,
            bool showSkip, string skipLabel, float skipProgress, Rect skipRect,
            bool showObjective, string objectiveText, Rect objectiveRect,
            bool showPrompt, string promptText, Rect promptRect,
            bool showSubtitle, string speakerUpper, string subtitleText, float subtitleWrapWidth, Rect subtitleRect)
        {
            ScreenWidth = screenWidth;
            ScreenHeight = screenHeight;
            Unit = unit;
            SmallFont = smallFont;
            NormalFont = normalFont;
            SkipFont = skipFont;
            ShowLetterbox = showLetterbox;
            LetterboxHeight = letterboxHeight;
            ShowSkip = showSkip;
            SkipLabel = skipLabel;
            SkipProgress = skipProgress;
            SkipRect = skipRect;
            ShowObjective = showObjective;
            ObjectiveText = objectiveText;
            ObjectiveRect = objectiveRect;
            ShowPrompt = showPrompt;
            PromptText = promptText;
            PromptRect = promptRect;
            ShowSubtitle = showSubtitle;
            SpeakerUpper = speakerUpper;
            SubtitleText = subtitleText;
            SubtitleWrapWidth = subtitleWrapWidth;
            SubtitleRect = subtitleRect;
        }
    }

    /// <summary>
    /// Переводит состояние <see cref="StoryOverlay"/> в прямоугольники и шрифты по правилам overlay.gd и skip_hold.gd.
    /// Субтитры вычисляются всегда, независимо от скрытия основного HUD.
    /// </summary>
    public static class StoryOverlayPresenter
    {
        public const string SkipPromptText = "ПРОБЕЛ   Удерживать для пропуска";
        public const string ObjectivePrefix = "ЦЕЛЬ   /   ";

        public static OverlayRenderState Build(StoryOverlay overlay, float width, float height, ITextMeasurer measurer = null)
        {
            if (overlay == null) throw new ArgumentNullException(nameof(overlay));
            measurer ??= FallbackTextMeasurer.Instance;

            float w = Math.Max(1f, width);
            float h = Math.Max(1f, height);
            float unit = OverlayLayout.Unit(w, h);
            int small = OverlayLayout.SmallFont(unit);
            int normal = OverlayLayout.NormalFont(unit);
            int skipFont = Mathx.RoundI(18f * unit);

            bool showSkip = overlay.Skip.Visible;
            bool showLetterbox = showSkip;
            float letterboxH = showLetterbox ? OverlayLayout.LetterboxHeight(h) : 0f;

            Rect skipRect = default;
            if (showSkip)
            {
                float promptW = measurer.MeasureLine(SkipPromptText, skipFont).Width;
                skipRect = new Rect(w - promptW - 48f * unit, 18f * unit, promptW + 24f * unit, 37f * unit);
            }

            // В overlay.gd цель показывается только когда пропуск скрыт (вне постановочного кадра).
            bool showObjective = !showSkip && !string.IsNullOrEmpty(overlay.Objective);
            string objectiveLabel = showObjective ? ObjectivePrefix + overlay.Objective : "";
            Rect objectiveRect = default;
            if (showObjective)
            {
                float maxObjW = Math.Max(1f, w - 56f);
                float lineW = measurer.MeasureLine(objectiveLabel, small).Width;
                float wrapW = Math.Min(maxObjW, lineW);
                TextSize block = measurer.MeasureWrapped(objectiveLabel, small, wrapW);
                objectiveRect = OverlayLayout.ObjectiveBox(unit, block.Width, block.Height);
            }

            bool showPrompt = !string.IsNullOrEmpty(overlay.Prompt);
            Rect promptRect = default;
            if (showPrompt)
            {
                TextSize size = measurer.MeasureLine(overlay.Prompt, small);
                promptRect = OverlayLayout.PromptBox(w, h, unit, size.Width, size.Height);
            }

            bool showSubtitle = overlay.HasSubtitle;
            string speakerUpper = showSubtitle ? (overlay.Speaker ?? "").ToUpperInvariant() : "";
            float subWrap = OverlayLayout.SubtitleWrapWidth(w, unit);
            Rect subRect = default;
            if (showSubtitle)
            {
                TextSize lines = measurer.MeasureWrapped(overlay.Text, normal, subWrap);
                float speakerW = measurer.MeasureLine(speakerUpper, small).Width;
                subRect = OverlayLayout.SubtitleBox(w, h, unit, lines.Width, lines.Height, speakerW, showSkip);
            }

            return new OverlayRenderState(
                w, h, unit, small, normal, skipFont,
                showLetterbox, letterboxH,
                showSkip, SkipPromptText, overlay.Skip.Progress, skipRect,
                showObjective, objectiveLabel, objectiveRect,
                showPrompt, overlay.Prompt ?? "", promptRect,
                showSubtitle, speakerUpper, overlay.Text ?? "", subWrap, subRect);
        }
    }
}
