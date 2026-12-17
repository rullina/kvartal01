using UnityEngine;
using UnityEngine.UI;

namespace Kvartal.Story.Cutscenes.UnityAdapters
{
    /// <summary>
    /// Отображение <see cref="StoryOverlay"/> в uGUI: чёрные полосы, полоска удержания Пробела,
    /// плашка цели, подсказка взаимодействия и субтитры (живут отдельно от основного HUD).
    /// При наличии <see cref="RectTransform"/> плашек выставляет их размеры и позиции из <see cref="OverlayRenderState"/>
    /// (в системе координат верхнего левого угла Canvas, аналогично Godot).
    /// </summary>
    public sealed class StoryOverlayBehaviour : MonoBehaviour
    {
        public static readonly Color Amber = new Color(1f, 0.8117647f, 0.5294118f, 1f);        // #ffcf87
        public static readonly Color Ink = new Color(0.018f, 0.029f, 0.04f, 0.89f);
        public static readonly Color SkipBackground = new Color(0.03f, 0.045f, 0.06f, 0.84f);
        public static readonly Color SkipLabelColor = new Color(0.9137255f, 0.9254902f, 0.9254902f, 1f); // #e9ecec
        public static readonly Color SkipBarFillColor = new Color(1f, 0.80784315f, 0.50980395f, 1f);     // #ffce82

        [Header("Полосы катсцены (letterbox)")]
        public RectTransform topLetterbox;
        public RectTransform bottomLetterbox;

        [Header("Пропуск (удержание Пробела)")]
        public GameObject skipRoot;
        public RectTransform skipPanelRect;
        public Text skipLabel;
        public Image skipFillBar;

        [Header("Цель (скрыта во время катсцены)")]
        public GameObject objectiveRoot;
        public RectTransform objectivePanelRect;
        public Text objectiveText;

        [Header("Подсказка сцены (E)")]
        public GameObject promptRoot;
        public RectTransform promptPanelRect;
        public Text promptText;

        [Header("Субтитры (обязательны всегда)")]
        public GameObject subtitleRoot;
        public RectTransform subtitlePanelRect;
        public Text speakerText;
        public Text subtitleText;

        public OverlayRenderState LastState { get; private set; }

        public OverlayRenderState Refresh(StoryOverlay overlay, float screenWidth, float screenHeight, ITextMeasurer measurer = null)
        {
            OverlayRenderState state = StoryOverlayPresenter.Build(overlay, screenWidth, screenHeight, measurer);
            Apply(state);
            return state;
        }

        public void Apply(OverlayRenderState state)
        {
            LastState = state;

            if (topLetterbox != null)
            {
                topLetterbox.gameObject.SetActive(state.ShowLetterbox);
                topLetterbox.sizeDelta = new Vector2(state.ScreenWidth, state.LetterboxHeight);
            }
            if (bottomLetterbox != null)
            {
                bottomLetterbox.gameObject.SetActive(state.ShowLetterbox);
                bottomLetterbox.sizeDelta = new Vector2(state.ScreenWidth, state.LetterboxHeight);
            }

            if (skipRoot != null) skipRoot.SetActive(state.ShowSkip);
            ApplyTopLeftRect(skipPanelRect, state.SkipRect);
            if (skipLabel != null)
            {
                skipLabel.text = state.SkipLabel;
                skipLabel.fontSize = state.SkipFont;
                skipLabel.color = SkipLabelColor;
            }
            if (skipFillBar != null)
            {
                skipFillBar.fillAmount = state.SkipProgress;
                skipFillBar.color = SkipBarFillColor;
            }

            if (objectiveRoot != null) objectiveRoot.SetActive(state.ShowObjective);
            ApplyTopLeftRect(objectivePanelRect, state.ObjectiveRect);
            if (objectiveText != null)
            {
                objectiveText.text = state.ObjectiveText;
                objectiveText.fontSize = state.SmallFont;
            }

            if (promptRoot != null) promptRoot.SetActive(state.ShowPrompt);
            ApplyTopLeftRect(promptPanelRect, state.PromptRect);
            if (promptText != null)
            {
                promptText.text = state.PromptText;
                promptText.fontSize = state.SmallFont;
                promptText.color = Amber;
            }

            if (subtitleRoot != null) subtitleRoot.SetActive(state.ShowSubtitle);
            ApplyTopLeftRect(subtitlePanelRect, state.SubtitleRect);
            if (speakerText != null)
            {
                speakerText.text = state.SpeakerUpper;
                speakerText.fontSize = state.SmallFont;
                speakerText.color = Amber;
            }
            if (subtitleText != null)
            {
                subtitleText.text = state.SubtitleText;
                subtitleText.fontSize = state.NormalFont;
                subtitleText.color = Color.white;
            }
        }

        /// <summary>Применяет прямоугольник из координат верхнего левого угла Godot (Y вниз) к RectTransform с якорем Top-Left.</summary>
        static void ApplyTopLeftRect(RectTransform rt, Rect r)
        {
            if (rt == null) return;
            rt.anchoredPosition = new Vector2(r.X, -r.Y);
            rt.sizeDelta = new Vector2(r.W, r.H);
        }
    }
}
