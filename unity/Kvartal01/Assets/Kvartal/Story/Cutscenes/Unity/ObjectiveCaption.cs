using System;
using UnityEngine;
using GuiRect = UnityEngine.Rect;

namespace Kvartal.Story.Cutscenes.UnityAdapters
{
    /// <summary>Draw on Repaint. The sequence supplies all animation and skip timing.</summary>
    public sealed class ObjectiveCaption
    {
        readonly GUIContent _text = new GUIContent();
        readonly GUIContent _hint = new GUIContent("Hold Space to skip");
        GUIStyle _caption, _prompt;

        public void Draw(string subtitle, float skipProgress, float markerVisibility, Vector3 screenPoint)
        {
            float w = Screen.width, h = Screen.height;
            if (w <= 0 || h <= 0) return;
            float unit = Math.Max(0.8f, Math.Min(w / 1920f, h / 1080f));
            if (_caption == null)
            {
                var font = Resources.Load<Font>("KvartalPauseFont");
                _caption = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter, richText = false, wordWrap = true
                };
                if (font != null) _caption.font = font;
                _caption.normal.textColor = Color.white;
                _prompt = new GUIStyle(_caption);
                _prompt.normal.textColor = StoryOverlayBehaviour.SkipLabelColor;
            }

            _caption.fontSize = (int)Math.Round(28f * unit);
            _prompt.fontSize = (int)Math.Round(18f * unit);
            _text.text = subtitle ?? "";
            float pad = 16f * unit;
            float width = Math.Min(w * 0.88f, Math.Min(960f * unit,
                Math.Max(320f * unit, _caption.CalcSize(_text).x + 2 * pad)));
            float lines = _caption.CalcHeight(_text, width);
            float hintHeight = _prompt.CalcHeight(_hint, width);
            float height = lines + hintHeight + 3 * pad;
            float top = Math.Max(0, h * 0.92f - height);
            float left = (w - width) / 2;
            Color color = GUI.color, content = GUI.contentColor;
            try
            {
                DrawMarker(screenPoint, Mathf.Clamp01(markerVisibility), unit, top);
                Fill(new GuiRect(left - pad, top, width + 2 * pad, height), StoryOverlayBehaviour.Ink);
                GUI.color = GUI.contentColor = Color.white;
                GUI.Label(new GuiRect(left, top + pad, width, lines), _text, _caption);
                GUI.Label(new GuiRect(left, top + lines + 1.5f * pad, width, hintHeight), _hint, _prompt);

                float track = Math.Min(width, 200f * unit);
                var bar = new GuiRect((w - track) / 2, top + height - pad, track, 4f * unit);
                Fill(bar, new Color(0.42f, 0.46f, 0.48f));
                if (skipProgress > 0)
                {
                    bar.width *= Mathf.Clamp01(skipProgress);
                    Fill(bar, StoryOverlayBehaviour.SkipBarFillColor);
                }
            }
            finally
            {
                GUI.color = color;
                GUI.contentColor = content;
            }
        }

        static void DrawMarker(Vector3 point, float visibility, float unit, float captionTop)
        {
            if (!(visibility > 0 && point.z > 0)) return;
            float x = point.x, y = Screen.height - point.y;
            float radius = (36f - 14f * visibility) * unit;
            float margin = radius + 2f * unit;
            if (!(x >= margin && x <= Screen.width - margin && y >= margin && y <= captionTop - margin))
                return;

            Color amber = StoryOverlayBehaviour.Amber;
            amber.a = visibility;
            Color outline = new Color(0, 0, 0, 0.9f * visibility);
            float arm = 12f * unit, stroke = 3f * unit;
            for (int i = 0; i < 4; i++)
            {
                bool right = (i & 1) != 0, bottom = (i & 2) != 0;
                float edgeX = right ? x + radius : x - radius;
                float edgeY = bottom ? y + radius : y - radius;
                var horizontal = new GuiRect(right ? edgeX - arm : edgeX,
                    bottom ? edgeY - stroke : edgeY, arm, stroke);
                var vertical = new GuiRect(right ? edgeX - stroke : edgeX,
                    bottom ? edgeY - arm : edgeY, stroke, arm);
                Outline(horizontal, unit, outline);
                Outline(vertical, unit, outline);
                Fill(horizontal, amber);
                Fill(vertical, amber);
            }
        }

        static void Outline(GuiRect r, float pad, Color color) =>
            Fill(new GuiRect(r.x - pad, r.y - pad, r.width + 2 * pad, r.height + 2 * pad), color);

        static void Fill(GuiRect bounds, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(bounds, Texture2D.whiteTexture);
        }
    }
}
