using System;
using System.Collections.Generic;

namespace UnityEngine
{
    public struct Rect
    {
        public float x, y, width, height;
        public Rect(float x, float y, float width, float height) =>
            (this.x, this.y, this.width, this.height) = (x, y, width, height);
    }

    public class Font : Object { }
    public static class Resources
    {
        public static T Load<T>(string path) where T : Object => null;
    }

    public class Texture2D : Object
    {
        public static readonly Texture2D whiteTexture = new Texture2D();
    }

    public enum TextAnchor { MiddleCenter }
    public class GUIContent
    {
        public string text;
        public GUIContent(string text = "") => this.text = text;
    }

    public class GUIStyleState { public Color textColor; }
    public class GUIStyle
    {
        public TextAnchor alignment;
        public bool richText = true, wordWrap;
        public int fontSize;
        public Font font;
        public GUIStyleState normal = new GUIStyleState();
        public GUIStyle() { }
        public GUIStyle(GUIStyle source)
        {
            alignment = source.alignment;
            richText = source.richText;
            wordWrap = source.wordWrap;
            font = source.font;
            normal.textColor = source.normal.textColor;
        }

        // Approximate only. Native clipping and glyph coverage need a player check.
        public Vector2 CalcSize(GUIContent content) => new Vector2(content.text.Length * fontSize / 2f, fontSize);
        public float CalcHeight(GUIContent content, float width)
        {
            float rows = 0f;
            foreach (string line in content.text.Split('\n'))
                rows += wordWrap ? Math.Max(1, MathF.Ceiling(line.Length * fontSize / (2f * width))) : 1;
            return rows * fontSize * 1.25f;
        }
    }

    public class GUISkin { public GUIStyle label = new GUIStyle(); }
    public static class GUI
    {
        public static GUISkin skin = new GUISkin();
        public static Color color = Color.white, contentColor = Color.white;
        public static readonly List<(Rect Bounds, Color Tint)> Fills = new();
        public static readonly List<(Rect Bounds, string Text, GUIStyle Style)> Labels = new();
        public static bool FailLabel;
        public static void DrawTexture(Rect bounds, Texture2D texture) => Fills.Add((bounds, color));
        public static void Label(Rect bounds, GUIContent content, GUIStyle style)
        {
            if (FailLabel) throw new InvalidOperationException();
            Labels.Add((bounds, content.text, style));
        }
    }
}
