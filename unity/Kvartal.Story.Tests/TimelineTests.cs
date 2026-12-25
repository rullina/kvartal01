using Kvartal.Contracts;
using System;
using System.Collections.Generic;
using Kvartal.Story;
using Xunit;

namespace Kvartal.Story.Tests
{
    /// <summary>Equivalent to tests/timeline.gd. Test the shared clock, input and exit independently of any specific sequence.</summary>
    public class TimelineTests
    {
        static readonly Vec3 Cam = new Vec3(1, 2, 3);

        [Fact]
        public void Godot_scenario_port()
        {
            var r = new Rig();
            var film = r.Film;
            var calls = new List<string>();
            Action finish = () => calls.Add("exit");

            film.At(2.0f, () => calls.Add("late"));
            film.At(0.0f, () => calls.Add("first"));
            film.At(0.0f, () => calls.Add("second"));
            film.Line(0.0f, "test_no_voice", "Проверка субтитров", 3.0f);
            film.Sound(0.0f, "metal", -14.0f);
            film.Shot(0.0f, 3.0f, Cam, Cam + new Vec3(1, 0, 0), Cam + new Vec3(0, 0, -1), Cam + new Vec3(0, 0, -1), 55f);
            film.Play("test", 3.0f, finish);

            Assert.Equal(new[] { "first", "second" }, calls);                       // event order at t=0
            Assert.Equal("Проверка субтитров", film.Overlay.Text);                  // subtitle without a voice recording
            Assert.Equal("Ярик", film.Overlay.Speaker);
            Assert.True(film.Overlay.Skip.Visible);                                  // skip button
            Assert.False(r.Host.HudVisible);                                         // HUD and controls locked
            Assert.False(r.Host.ControlsEnabled);
            Assert.True(r.Host.Invulnerable);
            Assert.False(r.Host.OnPlayerCamera);                                     // scene camera active

            r.Key(StoryKey.Space);
            r.Frames(28);
            Assert.True(film.Overlay.Skip.Held > 0.3f && film.Active);               // progress below the threshold
            r.Key(StoryKey.Space, pressed: false);
            r.Frames(3);
            Assert.True(film.Active && film.Overlay.Skip.Held == 0f);                // release resets progress
            Assert.True(r.Host.CameraEye.X > Cam.X);                                 // camera moving

            r.Key(StoryKey.Space);
            r.Frames(36);
            Assert.True(film.Active);                                                // separate presses do not accumulate
            r.Frames(26);
            Assert.False(film.Active);                                               // holding triggered a skip
            Assert.Equal(new[] { "first", "second", "exit" }, calls);                // discarded "late"
            Assert.False(film.Overlay.Skip.Visible);
            Assert.Equal("", film.Overlay.Text);
            Assert.True(r.Host.OnPlayerCamera && r.Host.HudVisible && r.Host.ControlsEnabled);
            Assert.False(r.Host.Invulnerable);
            Assert.True(r.Host.PlayerVisible && r.Host.PlayerPhysics);
            Assert.All(r.Sfx.Played, s => Assert.True(s.Stopped));                   // skipping silences sounds

            // natural completion respects the pre-scene state
            r.Key(StoryKey.Space, pressed: false);
            r.Host.Invulnerable = true;
            r.Host.ControlsEnabled = false;
            r.Host.HudVisible = false;
            film.At(0.12f, () => calls.Add("natural"));
            film.During(0.0f, 0.13f, u => { if (u == 1.0f) calls.Add("last sample"); });
            film.Play("natural", 0.16f, finish);
            r.Frames(30);
            Assert.Equal(new[] { "first", "second", "exit", "natural", "last sample", "exit" }, calls);
            Assert.True(r.Host.Invulnerable && !r.Host.ControlsEnabled && !r.Host.HudVisible);

            // cancellation leaves the story in place
            film.Play("cancel", 0.2f, finish);
            film.Cancel();
            r.Frames(20);
            Assert.False(film.Active);
            Assert.Equal(6, calls.Count);
        }

        [Fact]
        public void Cues_run_in_authoring_order_at_equal_time()
        {
            var r = new Rig();
            var order = new List<int>();
            r.Film.At(1f, () => order.Add(3));
            r.Film.At(0.5f, () => order.Add(1));
            r.Film.At(0.5f, () => order.Add(2));
            r.Film.Play("o", 2f, null);
            r.Frames(90);
            Assert.Equal(new[] { 1, 2, 3 }, order);
        }

        [Fact]
        public void Short_track_gets_final_sample_in_one_tick()
        {
            var r = new Rig();
            var samples = new List<float>();
            r.Film.During(0.01f, 0.02f, u => samples.Add(u));
            r.Film.Play("t", 1f, null);
            r.Film.Tick(0.5f);                       // one large tick spanned the whole interval
            Assert.Equal(1f, samples[samples.Count - 1]);
            int n = samples.Count;
            r.Film.Tick(0.1f);
            Assert.Equal(n, samples.Count);          // interval finished and removed
        }

        [Fact]
        public void Duration_clamps_and_finish_fires_once()
        {
            var r = new Rig();
            int ends = 0, finished = 0; bool wasSkipped = true; string id = null;
            r.Film.Finished += (s, skipped) => { finished++; id = s; wasSkipped = skipped; };
            r.Film.Play("fin", 0.1f, () => ends++);
            r.Film.Tick(5f);
            r.Film.Tick(5f);
            Assert.Equal(1, ends); Assert.Equal(1, finished);
            Assert.Equal("fin", id); Assert.False(wasSkipped);
            Assert.Equal(1, r.Host.Ends);
        }

        [Fact]
        public void Skip_reports_skipped_and_discards_later_cues()
        {
            var r = new Rig();
            bool late = false, skipped = false;
            r.Film.Finished += (id, s) => skipped = s;
            r.Film.At(1f, () => late = true);
            r.Film.Play("s", 2f, null);
            r.Film.Skip();
            r.Frames(120);
            Assert.False(late); Assert.True(skipped); Assert.False(r.Film.Active);
        }

        [Fact]
        public void Natural_end_does_not_stop_sounds_but_cancel_does()
        {
            var r = new Rig();
            r.Film.Sound(0f, "a", 0f);
            r.Film.Play("n", 0.05f, null);
            r.Frames(10);
            Assert.False(r.Sfx.Played[0].Stopped);

            r.Film.Sound(0f, "b", 0f, new Vec3(1, 1, 1));
            r.Film.Play("c", 5f, null);
            r.Film.Cancel();
            Assert.True(r.Sfx.Played[1].Stopped);
        }

        [Fact]
        public void Cancel_runs_abort_not_exit_and_no_finished_event()
        {
            var r = new Rig();
            string log = "";
            bool finished = false;
            r.Film.Finished += (a, b) => finished = true;
            r.Film.Play("x", 3f, () => log += "exit", () => log += "abort");
            r.Film.Cancel();
            Assert.Equal("abort", log);
            Assert.False(finished);
            Assert.Equal(1, r.Host.Ends);
        }

        [Fact]
        public void Cancel_without_scene_clears_objective_and_subtitle()
        {
            var r = new Rig();
            r.Film.Overlay.Objective = "Дойти до 203";
            r.Film.Overlay.Subtitle("Ярик", "x", 3f);
            r.Film.Cancel();
            Assert.Equal("", r.Film.Overlay.Objective);
            Assert.False(r.Film.Overlay.HasSubtitle);
            Assert.Equal(0, r.Host.Ends);
        }

        [Fact]
        public void Play_while_active_and_zero_length_are_rejected()
        {
            var r = new Rig();
            Assert.Throws<ArgumentOutOfRangeException>(() => r.Film.Play("z", 0f, null));
            r.Film.Play("a", 1f, null);
            Assert.Throws<InvalidOperationException>(() => r.Film.Play("b", 1f, null));
            Assert.Throws<ArgumentException>(() => r.Film.During(1f, 1f, _ => { }));
        }

        [Fact]
        public void AdvanceTo_drops_waiting_cues_but_keeps_later_staging()
        {
            var r = new Rig();
            var hit = new List<string>();
            r.Film.At(1f, () => hit.Add("wait"));
            r.Film.At(3f, () => hit.Add("jump"));
            r.Film.Play("a", 5f, null);
            r.Film.AdvanceTo(3f);
            Assert.Equal(new[] { "jump" }, hit);
            Assert.Equal(3f, r.Film.Elapsed);
            r.Film.AdvanceTo(2f);                    // cannot go backward
            Assert.Equal(3f, r.Film.Elapsed);
            r.Film.AdvanceTo(99f);                   // cannot exceed the duration
            Assert.Equal(5f, r.Film.Elapsed);
        }

        [Fact]
        public void Action_may_end_scene_midway()
        {
            var r = new Rig();
            bool after = false;
            r.Film.At(0.5f, () => r.Film.Skip());
            r.Film.At(0.6f, () => after = true);
            r.Film.During(0f, 2f, _ => { });
            r.Film.Play("m", 2f, null);
            r.Film.Tick(1f);
            Assert.False(r.Film.Active); Assert.False(after);
        }

        [Fact]
        public void Interact_prompt_uses_E_and_tap_and_is_cleared_at_end()
        {
            var r = new Rig();
            int used = 0;
            r.Film.Play("p", 3f, null);
            r.Film.Prompt("E — открыть", () => used++);
            Assert.Equal("E — открыть", r.Film.Overlay.Prompt);
            Assert.True(r.Film.HandleKey(StoryKey.Interact, true, false));
            r.Film.HandleKey(StoryKey.Interact, true, true);      // ignore auto-repeat
            r.Film.HandleKey(StoryKey.Interact, false, false);
            Assert.Equal(1, used);
            r.Key(StoryKey.Space); r.Key(StoryKey.Space, false);  // a short Space tap also triggers use
            Assert.Equal(2, used);
            r.Film.Skip();
            Assert.Equal("", r.Film.Overlay.Prompt);
            r.Film.HandleKey(StoryKey.Interact, true, false);
            Assert.Equal(2, used);
        }

        [Fact]
        public void Keys_are_ignored_when_inactive()
        {
            var r = new Rig();
            Assert.False(r.Film.HandleKey(StoryKey.Space, true, false));
            Assert.False(r.Film.HandleKey(StoryKey.Interact, true, false));
        }

        [Fact]
        public void Shot_interpolates_with_smoothstep_and_keeps_fov()
        {
            var r = new Rig();
            r.Film.Shot(0f, 2f, Vec3.Zero, new Vec3(10, 0, 0), Vec3.Zero, new Vec3(0, 0, 10), 42f);
            r.Film.Play("sh", 4f, null);
            r.Film.Tick(1f);                          // midpoint where smoothstep(0.5) = 0.5
            Assert.Equal(5f, r.Host.CameraEye.X, 3);
            Assert.Equal(5f, r.Host.CameraFocus.Z, 3);
            Assert.Equal(42f, r.Host.CameraFov);
            r.Film.Tick(1f);
            Assert.Equal(10f, r.Host.CameraEye.X, 3);
        }

        [Fact]
        public void Line_via_timeline_stops_previous_speech_and_shows_text()
        {
            var r = new Rig();
            r.Film.Line(0f, "", "Первая", 2f);
            r.Film.Line(1f, "", "Вторая", 2f);
            r.Film.Play("l", 5f, null);
            Assert.Equal("Первая", r.Film.Overlay.Text);
            r.Frames(61);
            Assert.Equal("Вторая", r.Film.Overlay.Text);
        }

        [Fact]
        public void Skip_hold_uses_unscaled_time_when_game_is_slowed()
        {
            var r = new Rig();
            r.Film.Play("ts", 10f, null);
            r.Key(StoryKey.Space);
            // half-speed game time halves dt, but the hold uses real time
            for (int i = 0; i < 40; i++) r.Film.Tick(Rig.Dt * 0.5f, 0.5f);
            Assert.True(r.Film.Overlay.Skip.Held > 0.6f);
        }
    }
}
