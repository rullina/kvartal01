using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Kvartal.I13
{
    public sealed partial class DuoPanel
    {
        const float PanelWidth = 344f;
        const float Margin = 16f;
        const float TagHeight = 24f;
        const float SettingHeight = 42f;
        const string ArsaName = "ARSA";
        const string OpenName = "Open Delirium++";
        const string FontResource = "KvartalPauseFont";

        static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");
        static readonly Color Backdrop = new Color(.055f, .078f, .097f, .96f);
        static readonly Color Ink = new Color(.93f, .95f, .96f);
        static readonly Color Muted = new Color(.70f, .76f, .80f);
        static readonly Color ArsaColor = new Color(1f, .74f, .42f);
        static readonly Color OpenColor = new Color(.48f, .85f, 1f);
        static readonly (string id, string label)[] Buttons =
        {
            ("shot", "Выстрел по обоим"), ("punch", "Удар по обоим"),
            ("drive", "Повтор проезда"), ("swap", "Сменить стороны"),
            ("reset", "Сброс"), ("defaults", "Авторские значения")
        };

        GUIStyle title, label, valueLabel, button, arsaLabel, openLabel;
        float arsaTagWidth, openTagWidth;
        int panelHotControl;

        void OnGUI()
        {
            if (!IsOpen && panelHotControl != 0)
            {
                if (GUIUtility.hotControl == panelHotControl) GUIUtility.hotControl = 0;
                panelHotControl = 0;
            }
            if (!bound || paused || (!IsOpen && !view)) return;

            float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
            if (scale <= 0f) return;
            float width = Screen.width / scale, height = Screen.height / scale;
            Rect panel = IsOpen ? PanelBounds(width) : default;
            InitStyles();

            var oldMatrix = GUI.matrix;
            var oldColor = GUI.color;
            var oldContentColor = GUI.contentColor;
            (string id, float value, bool slider) command = default;
            try
            {
                GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
                GUI.color = GUI.contentColor = Color.white;
                if (Event.current.type == EventType.Repaint)
                    DrawTags(width, height, panel);
                if (IsOpen)
                {
                    int previousHotControl = GUIUtility.hotControl;
                    command = DrawPanel(panel);
                    if (GUIUtility.hotControl != previousHotControl)
                        panelHotControl = GUIUtility.hotControl;
                }
            }
            finally
            {
                GUI.matrix = oldMatrix;
                GUI.color = oldColor;
                GUI.contentColor = oldContentColor;
            }

            if (command.id == null) return;
            if (command.slider) ApplySliderInput(command.id, command.value);
            else send?.Invoke(command.id, command.value);
        }

        Rect PanelBounds(float width) => new Rect(width - PanelWidth - Margin, Margin,
            PanelWidth, 204f + GroupHeight(arsa.Count) + GroupHeight(open.Count));

        static float GroupHeight(int count) => count == 0 ? 0f : 28f + count * SettingHeight;

        (string id, float value, bool slider) DrawPanel(Rect panel)
        {
            Fill(panel, Backdrop);
            float x = panel.x + 14f, y = panel.y + 10f, width = panel.width - 28f;
            GUI.Label(new Rect(x, y, width, 24f), "Сравнение", title);
            GUI.Label(new Rect(x, y, width, 24f), "F2 / Esc", valueLabel);

            (string id, float value, bool slider) command = default;
            float buttonWidth = (width - 8f) / 2f;
            bool hasSettings = arsa.Count + open.Count > 0;
            for (int i = 0; i < Buttons.Length; i++)
            {
                var (id, caption) = Buttons[i];
                if (id == "defaults" && !hasSettings) continue;
                float leftWidth = i < 4 ? buttonWidth : 130f;
                bool left = i % 2 == 0;
                float cellWidth = left ? leftWidth : width - leftWidth - 8f;
                var rect = new Rect(left ? x : x + leftWidth + 8f, y + 32f + (i / 2) * 32f,
                    id == "reset" && !hasSettings ? width : cellWidth, 28f);
                if (GUI.Button(rect, caption, button)) command = (id, 1f, false);
            }

            float nextSpeed = DrawSlider(x, y + 132f, width, "Общая скорость",
                MinSpeed, MaxSpeed, speed, speed.ToString("0.00", Russian) + "×");
            if (nextSpeed != speed) command = ("speed", nextSpeed, true);
            y += 182f;
            DrawGroup(x, y, width, arsa, ArsaName, arsaLabel, ref command);
            DrawGroup(x, y + GroupHeight(arsa.Count), width, open, OpenName, openLabel, ref command);
            return command;
        }

        void DrawGroup(float x, float y, float width, List<Setting> settings, string name,
            GUIStyle engineLabel, ref (string id, float value, bool slider) command)
        {
            if (settings.Count == 0) return;
            GUI.Label(new Rect(x, y, width, 22f), name, engineLabel);
            y += 24f;
            foreach (var setting in settings)
            {
                float next = DrawSlider(x, y, width, setting.Label, setting.Min, setting.Max,
                    setting.Value, setting.Value.ToString("G6", Russian));
                if (next != setting.Value) command = (setting.Id, next, true);
                y += SettingHeight;
            }
        }

        float DrawSlider(float x, float y, float width, string caption, float min, float max,
            float value, string formatted)
        {
            const float valueWidth = 106f;
            GUI.Label(new Rect(x, y, width - valueWidth - 6f, 20f), caption, label);
            GUI.Label(new Rect(x + width - valueWidth, y, valueWidth, 20f), formatted, valueLabel);

            double range = (double)max - min;
            float fraction = (float)(((double)value - min) / range);
            float next = GUI.HorizontalSlider(new Rect(x, y + 21f, width, 18f), fraction, 0f, 1f);
            return next == fraction ? value : (float)(min + next * range);
        }

        bool TryHeadPoint(Transform head, float width, float height, out Vector2 point)
        {
            point = default;
            if (!head || !head.gameObject.activeInHierarchy) return false;
            var position = view.WorldToViewportPoint(head.position);
            if (position.z < view.nearClipPlane || position.z > view.farClipPlane
                || position.x < 0f || position.x > 1f || position.y < 0f || position.y > 1f) return false;

            var viewport = view.rect;
            point = new Vector2((viewport.x + position.x * viewport.width) * width,
                (1f - viewport.y - position.y * viewport.height) * height);
            return point.x >= 0f && point.x <= width && point.y >= 0f && point.y <= height;
        }

        void DrawTags(float width, float height, Rect panel)
        {
            if (!view || !view.isActiveAndEnabled) return;
            var reticle = new Rect(width * .5f - 56f, height * .5f - 42f, 112f, 84f);
            Rect first = default;
            if (TryHeadPoint(arsaHead, width, height, out var arsaPoint)
                && TryPlaceTag(arsaPoint, arsaTagWidth, width, panel, reticle, default, out first))
                DrawTag(first, ArsaName, arsaLabel, ArsaColor);
            if (TryHeadPoint(openHead, width, height, out var openPoint)
                && TryPlaceTag(openPoint, openTagWidth, width, panel, reticle, first, out var second))
                DrawTag(second, OpenName, openLabel, OpenColor);
        }

        static bool TryPlaceTag(Vector2 head, float tagWidth, float screenWidth, Rect panel, Rect reticle,
            Rect other, out Rect bounds)
        {
            const float edge = 6f, gap = 5f;
            float x = Mathf.Clamp(head.x - tagWidth * .5f, edge, screenWidth - tagWidth - edge);
            bounds = new Rect(x, head.y - TagHeight - 9f, tagWidth, TagHeight);
            MoveAbove(ref bounds, reticle, gap);
            MoveAbove(ref bounds, other, gap);
            MoveAbove(ref bounds, reticle, gap);
            if (panel.width > 0f && bounds.Overlaps(panel))
            {
                bounds.x = panel.xMin - tagWidth - gap;
                MoveAbove(ref bounds, other, gap);
                MoveAbove(ref bounds, reticle, gap);
            }
            if (bounds.yMin >= edge) return true;
            bounds = default;
            return false;
        }

        static void MoveAbove(ref Rect tag, Rect obstacle, float gap)
        {
            if (obstacle.width > 0f && tag.Overlaps(obstacle))
                tag.y = obstacle.yMin - tag.height - gap;
        }

        static void DrawTag(Rect rect, string caption, GUIStyle style, Color accent)
        {
            Fill(rect, Backdrop);
            Fill(new Rect(rect.x, rect.y, 3f, rect.height), accent);
            rect.xMin += 8f;
            GUI.Label(rect, caption, style);
        }

        void InitStyles()
        {
            if (title != null) return;
            var font = Resources.Load<Font>(FontResource) ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            title = TextStyle(font, 18, Ink, TextAnchor.MiddleLeft);
            label = TextStyle(font, 15, Ink, TextAnchor.MiddleLeft);
            valueLabel = TextStyle(font, 14, Muted, TextAnchor.MiddleRight);
            arsaLabel = TextStyle(font, 15, ArsaColor, TextAnchor.MiddleLeft);
            openLabel = TextStyle(font, 15, OpenColor, TextAnchor.MiddleLeft);
            button = new GUIStyle(GUI.skin.button) { font = font, fontSize = 14 };
            arsaTagWidth = Mathf.Ceil(arsaLabel.CalcSize(new GUIContent(ArsaName)).x) + 17f;
            openTagWidth = Mathf.Ceil(openLabel.CalcSize(new GUIContent(OpenName)).x) + 17f;
        }

        static GUIStyle TextStyle(Font font, int size, Color color, TextAnchor alignment)
        {
            var style = new GUIStyle
            {
                font = font,
                fontSize = size,
                alignment = alignment,
                clipping = TextClipping.Clip
            };
            style.normal.textColor = color;
            return style;
        }

        static void Fill(Rect rect, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }
    }
}
