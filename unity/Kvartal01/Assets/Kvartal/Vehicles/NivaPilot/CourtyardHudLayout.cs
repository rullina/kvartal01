using System;
using UnityEngine;

namespace Kvartal.Vehicles.Pilot
{
    // IMGUI coordinates. Leave the centre clear for the reticle and incoming hit directions.
    public readonly struct CourtyardHudLayout
    {
        public static float Scale(int width, int height) =>
            Math.Min(3f, Math.Min(Math.Max(1, width) / 960f, Math.Max(1, height) / 720f));

        public static CourtyardHudLayout Current => new CourtyardHudLayout(Screen.width, Screen.height);

        public readonly float Factor, Width, Height;

        public CourtyardHudLayout(int width, int height)
        {
            Factor = Scale(width, height);
            Width = Math.Max(1, width) / Factor;
            Height = Math.Max(1, height) / Factor;
        }

        public Rect HealthOrSpeed => new Rect(20, 20, 224, 30);
        public Rect Treatment => new Rect(20, 54, 224, 34);
        public Rect Objective => Centered(12, 620, 62, 260);
#if KVARTAL_ONE_MAP
        public Rect Companion => new Rect(Width - 244, Height*.70f, 224, 76);
#else
        public Rect Companion => new Rect(Width - 244, 12, 224, 76);
#endif
        public Rect Subtitle => Centered(Height - 166, 820, 74, 20);
        public Rect Note => new Rect(20, Height - 80, Width - 340, 28);
        public Rect Help => new Rect(20, Height - 48, Width - 340, 28);
        public Rect Weapon => new Rect(Width - 304, Height - 80, 284, 60);

        Rect Centered(float y, float maxWidth, float height, float margin)
        {
            float width = Math.Min(maxWidth, Width - 2 * margin);
            return new Rect((Width - width) / 2, y, width, height);
        }
    }

    // Cache one instance per label. Draw only during Repaint, using logical layout bounds.
    public sealed class CourtyardHudLabel
    {
        static readonly Color Backdrop = new Color(.045f, .07f, .09f, .94f);
        static readonly Color Accent = new Color(.41f, .89f, .8f);
        readonly GUIContent content = new GUIContent();
        GUIStyle style;

        public void Draw(Rect bounds, string text, int size = 16,
            TextAnchor anchor = TextAnchor.MiddleCenter, bool accent = false)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label)
                {
                    padding = new RectOffset(10, 10, 2, 2),
                    wordWrap = true, richText = false, clipping = TextClipping.Clip
                };
                var font = Resources.Load<Font>(CourtyardPauseMenu.FontResource);
                if (font) style.font = font;
                style.normal.textColor = Color.white;
            }
            style.alignment = anchor;
            style.fontSize = size;
            content.text = text;
            while (style.fontSize > 13 && style.CalcHeight(content, bounds.width) > bounds.height)
                style.fontSize--;

            // Keep two-line objectives centred without shading the unused width.
            if (accent && anchor == TextAnchor.MiddleLeft)
            {
                float width = Mathf.Min(bounds.width, Mathf.Ceil(style.CalcSize(content).x) + 28f);
                bounds.x += (bounds.width - width) * .5f;
                bounds.width = width;
            }
            var matrix = GUI.matrix;
            var color = GUI.color;
            float scale = CourtyardHudLayout.Scale(Screen.width, Screen.height);
            try
            {
                GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
                GUI.color = Backdrop;
                GUI.DrawTexture(bounds, Texture2D.whiteTexture);
                if (accent)
                {
                    GUI.color = Accent;
                    GUI.DrawTexture(new Rect(bounds.x, bounds.y, 4, bounds.height), Texture2D.whiteTexture);
                }
                GUI.color = Color.white;
                GUI.Label(bounds, content, style);
            }
            finally
            {
                GUI.matrix = matrix;
                GUI.color = color;
            }
        }
    }
}
