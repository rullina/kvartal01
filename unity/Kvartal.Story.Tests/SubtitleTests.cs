using Kvartal.Story;
using Xunit;

namespace Kvartal.Story.Tests
{
    /// <summary>The owner requires subtitles and records the voice. Never substitute synthesized speech.</summary>
    public class SubtitleTests
    {
        [Fact]
        public void Without_recording_text_is_shown_and_no_voice_played()
        {
            var v = new FakeVoice();
            var s = new SpeechService(v);
            string who = null, text = null; float secs = 0;
            s.Spoken += (a, b, c) => { who = a; text = b; secs = c; };
            float len = s.Say("roll_1", "Двигаемся.", 2.5f);
            Assert.Equal(2.5f, len);
            Assert.Equal("Ярик", who); Assert.Equal("Двигаемся.", text); Assert.Equal(2.5f, secs);
            Assert.Empty(v.Played);                       // no recording, so nothing plays
            Assert.Equal(2.5f, s.Talking);
        }

        [Fact]
        public void With_recording_plays_it_by_yarik_prefix_and_takes_longer_length()
        {
            var v = new FakeVoice();
            v.Recordings["yarik_roll_1"] = 4f;
            var s = new SpeechService(v);
            float secs = 0;
            s.Spoken += (a, b, c) => secs = c;
            float len = s.Say("roll_1", "Текст", 2f);
            Assert.Equal(4f, len); Assert.Equal(4f, secs);
            Assert.Equal(new[] { "yarik_roll_1" }, v.Played);

            float shortRec = s.Say("roll_1", "Текст", 9f);
            Assert.Equal(9f, shortRec);                   // requested duration exceeds recording length
        }

        [Fact]
        public void Default_length_is_one_second_plus_per_character()
        {
            var s = new SpeechService(new FakeVoice());
            float len = s.Say("", "1234567890", 0f);
            Assert.Equal(1.6f, len, 3);
        }

        [Fact]
        public void Empty_subtitle_shows_nothing_and_say_stops_previous()
        {
            var v = new FakeVoice();
            var s = new SpeechService(v);
            int shown = 0;
            s.Spoken += (a, b, c) => shown++;
            s.Say("x", "", 1f);
            Assert.Equal(0, shown);
            Assert.True(v.Stops >= 1);
        }

        [Fact]
        public void Fallback_hud_used_when_nobody_listens()
        {
            var s = new SpeechService(new FakeVoice());
            string got = null; float secs = 0;
            s.Fallback = (t, d) => { got = t; secs = d; };
            s.Say("", "Привет", 3f);
            Assert.Equal("Ярик: Привет", got); Assert.Equal(3f, secs);
        }

        [Fact]
        public void Overlay_subtitle_expires_and_zero_seconds_stays()
        {
            var o = new StoryOverlay();
            o.Subtitle("Ярик", "Привет", 1f);
            o.Tick(0.5f);
            Assert.True(o.HasSubtitle);
            o.Tick(0.5f);
            Assert.False(o.HasSubtitle); Assert.Equal("", o.Speaker);

            o.Subtitle("Ярик", "Постоянно", 0f);          // as in Godot, zero seconds starts no timer
            o.Tick(10f);
            Assert.True(o.HasSubtitle);
        }

        [Fact]
        public void Subtitle_stays_visible_when_hud_is_hidden_in_cut()
        {
            var r = new Rig();
            r.Film.Line(0f, "no_rec", "Слушай сюда.", 2f);
            r.Film.Play("sub", 3f, null);
            Assert.False(r.Host.HudVisible);
            Assert.Equal("Слушай сюда.", r.Film.Overlay.Text);
        }
    }

    public class SkipHoldTests
    {
        [Fact]
        public void Press_before_shown_does_not_start_count()
        {
            var h = new SkipHold();
            Assert.False(h.HandleSpace(true, false));     // hidden, so the event passes through
            h.Show();
            h.Tick(1f);
            Assert.Equal(0f, h.Held);
            bool tapped = false; h.Tapped += () => tapped = true;
            h.HandleSpace(false, false);                  // release without a press during the frame
            Assert.False(tapped);
        }

        [Fact]
        public void Echo_is_swallowed_but_does_not_count()
        {
            var h = new SkipHold(); h.Show();
            Assert.True(h.HandleSpace(true, true));
            h.Tick(1f);
            Assert.Equal(0f, h.Held);
        }

        [Fact]
        public void Hold_fires_once_and_resets()
        {
            var h = new SkipHold(); h.Show();
            int n = 0; h.Skipped += () => n++;
            h.HandleSpace(true, false);
            h.Tick(0.5f); Assert.Equal(0, n); Assert.Equal(0.5f / 0.85f, h.Progress, 3);
            h.Tick(0.4f); Assert.Equal(1, n); Assert.Equal(0f, h.Held);
            h.Tick(1f); Assert.Equal(1, n);
        }

        [Fact]
        public void Short_press_gives_tap_and_focus_loss_resets()
        {
            var h = new SkipHold(); h.Show();
            int taps = 0; h.Tapped += () => taps++;
            h.HandleSpace(true, false); h.Tick(0.2f); h.HandleSpace(false, false);
            Assert.Equal(1, taps); Assert.Equal(0f, h.Held);
            h.HandleSpace(true, false); h.Tick(0.3f); h.FocusLost();
            Assert.Equal(0f, h.Held); Assert.False(h.Counting);
        }

        [Fact]
        public void Hiding_resets_progress()
        {
            var h = new SkipHold(); h.Show();
            h.HandleSpace(true, false); h.Tick(0.4f);
            h.Hide();
            Assert.Equal(0f, h.Held); Assert.False(h.Counting);
        }
    }

    public class LayoutTests
    {
        [Fact]
        public void Unit_is_clamped_and_fonts_round_like_godot()
        {
            Assert.Equal(1f, OverlayLayout.Unit(1280, 900), 3);
            Assert.Equal(0.72f, OverlayLayout.Unit(320, 200), 3);
            Assert.Equal(3f, OverlayLayout.Unit(9999, 9999), 3);
            Assert.Equal(19, OverlayLayout.SmallFont(1f));
            Assert.Equal(26, OverlayLayout.NormalFont(1f));
            Assert.Equal(3, Mathx.RoundI(2.5f));
        }

        [Fact]
        public void Subtitle_box_sits_above_letterbox_margin_and_changes_when_skip_hidden()
        {
            float unit = 1f;
            Rect withSkip = OverlayLayout.SubtitleBox(1280, 900, unit, 600, 60, 40, true);
            Rect noSkip = OverlayLayout.SubtitleBox(1280, 900, unit, 600, 60, 40, false);
            Assert.Equal(900 - 108 - 68, withSkip.Y, 3);   // max(68, 0)
            Assert.Equal(900 - 108 - 68, noSkip.Y, 3);     // max(68, 66)
            Assert.Equal(650f, withSkip.W, 3);
            Assert.Equal((1280 - 650) * 0.5f, withSkip.X, 3);
            Rect small = OverlayLayout.SubtitleBox(640, 450, 0.72f, 300, 60, 40, false);
            Assert.True(small.Y + small.H < 450);
        }

        [Fact]
        public void Letterbox_and_wrap_width()
        {
            Assert.Equal(900 * 0.043f, OverlayLayout.LetterboxHeight(900), 3);
            Assert.Equal(1030f, OverlayLayout.SubtitleWrapWidth(2000, 1f), 3);
            Assert.Equal(860f, OverlayLayout.SubtitleWrapWidth(1000, 1f), 3);
        }

        [Fact]
        public void Prompt_and_objective_boxes()
        {
            Rect p = OverlayLayout.PromptBox(1280, 900, 1f, 200, 20);
            Assert.Equal(1280 * 0.5f - 114f, p.X, 3);
            Assert.Equal(900 * 0.65f - 7f - 15f, p.Y, 3);
            Rect o = OverlayLayout.ObjectiveBox(1f, 300, 25);
            Assert.Equal(60f, o.Y, 3); Assert.Equal(324f, o.W, 3); Assert.Equal(37f, o.H, 3);
        }
    }
}
