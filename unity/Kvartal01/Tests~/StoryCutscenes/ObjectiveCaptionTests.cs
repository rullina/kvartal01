using System;
using System.Linq;
using Kvartal.Story.Cutscenes.UnityAdapters;
using UnityEngine;
using Xunit;

namespace Kvartal.Story.Cutscenes.Tests
{
    [Collection("story-unity-statics")]
    public sealed class ObjectiveCaptionTests : IDisposable
    {
        readonly int _width = Screen.width, _height = Screen.height;
        readonly Color _color = GUI.color, _content = GUI.contentColor;
        readonly ObjectiveCaption _caption = new ObjectiveCaption();

        public void Dispose()
        {
            Screen.width = _width;
            Screen.height = _height;
            GUI.FailLabel = false;
            GUI.color = _color;
            GUI.contentColor = _content;
            GUI.Fills.Clear();
            GUI.Labels.Clear();
        }

        [Theory]
        [InlineData(800, 600, 0.5f)]
        [InlineData(1920, 1080, 1f)]
        [InlineData(3840, 2160, 2f)]
        public void Caption_preserves_literal_text_and_shows_bounded_progress(int w, int h, float hold)
        {
            Screen.width = w;
            Screen.height = h;
            const string text = "  <b>A</b>\nB  ";
            _caption.Draw(text, hold, 0f, default);

            var label = GUI.Labels[0];
            var hint = GUI.Labels[1];
            Assert.Equal(text, label.Text);
            Assert.False(label.Style.richText);
            Assert.True(label.Style.wordWrap);
            Assert.Equal("Hold Space to skip", hint.Text);
            Assert.InRange(label.Bounds.y, h / 2f, hint.Bounds.y - label.Bounds.height);
            Assert.InRange(hint.Bounds.y + hint.Bounds.height, hint.Bounds.y, h);
            Assert.Equal(w / 2f, label.Bounds.x + label.Bounds.width / 2f, 2);
            var track = GUI.Fills[^2].Bounds;
            var fill = GUI.Fills[^1].Bounds;
            Assert.Equal(track.x, fill.x);
            Assert.Equal(track.width * Math.Min(hold, 1f), fill.width);
        }

        [Theory]
        [InlineData(200, 500, 1, 0)]
        [InlineData(200, 500, -1, 1)]
        [InlineData(-10, 500, 1, 1)]
        [InlineData(200, 10, 1, 1)]
        public void Invalid_or_hidden_target_does_not_draw_brackets(float x, float y, float z, float visibility)
        {
            _caption.Draw("A", 0f, visibility, new Vector3(x, y, z));
            Assert.Equal(2, GUI.Fills.Count); // Caption background and empty track.
        }

        [Fact]
        public void Brackets_contract_around_projected_focus_with_inverted_screen_y()
        {
            Screen.height = 900;
            float Radius(float alpha)
            {
                GUI.Fills.Clear();
                _caption.Draw("A", 0f, alpha, new Vector3(320f, 600f, 1f));
                var marker = GUI.Fills.Where(f => f.Tint.a == alpha).Select(f => f.Bounds).ToArray();
                float minX = marker.Min(r => r.x), maxX = marker.Max(r => r.x + r.width);
                float minY = marker.Min(r => r.y), maxY = marker.Max(r => r.y + r.height);
                Assert.Equal(320f, (minX + maxX) / 2f, 2);
                Assert.Equal(300f, (minY + maxY) / 2f, 2);
                return (maxX - minX) / 2f;
            }
            Assert.True(Radius(0.25f) > Radius(0.75f));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Draw_restores_gui_colors_even_on_failure(bool fail)
        {
            GUI.FailLabel = fail;
            var color = GUI.color = new Color(0.4f, 0.2f, 0.4f);
            var content = GUI.contentColor = Color.black;
            void Draw() => _caption.Draw("A", 0f, 0f, default);
            if (fail) Assert.Throws<InvalidOperationException>(Draw);
            else Draw();
            Assert.Equal(color, GUI.color);
            Assert.Equal(content, GUI.contentColor);
        }
    }
}
