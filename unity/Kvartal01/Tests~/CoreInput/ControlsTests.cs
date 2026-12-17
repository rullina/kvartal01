using System;
using System.Collections.Generic;
using System.Linq;
using Kvartal.Core.State;
using Xunit;

namespace Kvartal.Core.Controls.Tests
{
    public class PhysicalKeysTests
    {
        [Fact]
        public void Letters_digits_and_space_match_godot_codes()
        {
            Assert.Equal(K.W, PhysicalKeys.FromName("W"));
            Assert.Equal(K.Q, PhysicalKeys.FromName("Q"));
            Assert.Equal(K.N1, PhysicalKeys.FromName("Digit1"));
            Assert.Equal(K.N5, PhysicalKeys.FromName("Digit5"));
            Assert.Equal(K.Space, PhysicalKeys.FromName("Space"));
            Assert.Equal(K.Escape, PhysicalKeys.FromName("Escape"));
            Assert.Equal(K.F1 + 11, PhysicalKeys.FromName("F12"));
        }

        [Fact]
        public void Left_and_right_modifiers_share_one_code()
        {
            Assert.Equal(K.Shift, PhysicalKeys.FromName("LeftShift"));
            Assert.Equal(K.Shift, PhysicalKeys.FromName("RightShift"));
            Assert.Equal(K.Ctrl, PhysicalKeys.FromName("LeftCtrl"));
            Assert.Equal(K.Alt, PhysicalKeys.FromName("AltGr"));
            Assert.Equal(K.Meta, PhysicalKeys.FromName("LeftWindows"));
        }

        [Fact]
        public void Unsupported_keys_give_zero()
        {
            Assert.Equal(0, PhysicalKeys.FromName("None"));
            Assert.Equal(0, PhysicalKeys.FromName("OEM1"));
            Assert.Equal(0, PhysicalKeys.FromName("IMESelected"));
            Assert.Equal(0, PhysicalKeys.FromName("ContextMenu"));
            Assert.Equal(0, PhysicalKeys.FromName(null));
            Assert.Equal(0, PhysicalKeys.FromName("w"));   // регистр важен: имена элементов Key
        }

        [Fact]
        public void Every_default_action_key_is_reachable_from_some_key()
        {
            var reachable = new HashSet<int>(PhysicalKeys.Names.Select(PhysicalKeys.FromName));
            foreach (var action in Settings.Actions)
                Assert.True(reachable.Contains(action.Key), "нет клавиши для действия «" + action.Value + "»");
        }

        [Fact]
        public void Distinct_keys_do_not_collide_except_deliberate_aliases()
        {
            var aliases = new[] { "Shift", "Ctrl", "Alt", "Meta" };
            var groups = PhysicalKeys.Names.GroupBy(PhysicalKeys.FromName).Where(g => g.Count() > 1).ToList();
            foreach (var g in groups)
            {
                string joined = string.Join(",", g);
                Assert.True(aliases.Any(a => g.All(n => n.Contains(a) || n == "AltGr" || n.Contains("Windows") ||
                    n.Contains("Apple") || n.Contains("Command"))), "коллизия: " + joined);
            }
        }

        [Fact]
        public void Every_mapped_code_is_known_to_the_rest_of_core_or_is_a_plain_key()
        {
            // Привязываемыми остаются только клавиши с именем в K.Name: цифровая клавиатура не привязывается
            Assert.Equal("", K.Name(PhysicalKeys.FromName("Numpad1")));
            Assert.Equal("W", K.Name(PhysicalKeys.FromName("W")));
        }
    }

    public class ActionStateTests
    {
        readonly Settings _s = new Settings();

        [Fact]
        public void Hold_and_release_by_default_binding()
        {
            var a = new ActionState(_s);
            a.OnKey(K.W, true);
            Assert.True(a.IsDown(K.W)); Assert.True(a.JustPressed(K.W));
            a.EndFrame();
            Assert.True(a.IsDown(K.W)); Assert.False(a.JustPressed(K.W));
            a.OnKey(K.W, false);
            Assert.False(a.IsDown(K.W)); Assert.True(a.JustReleased(K.W));
            a.EndFrame();
            Assert.False(a.JustReleased(K.W));
        }

        [Fact]
        public void Repeated_press_without_release_is_not_a_new_press()
        {
            var a = new ActionState(_s);
            a.OnKey(K.E, true); a.EndFrame();
            a.OnKey(K.E, true);
            Assert.False(a.JustPressed(K.E));
        }

        [Fact]
        public void Rebinding_takes_effect_at_once_even_while_held()
        {
            var a = new ActionState(_s);
            a.OnKey(K.X, true);
            Assert.False(a.IsDown(K.W));
            Assert.True(_s.BindKey(K.W, K.X));
            Assert.True(a.IsDown(K.W));        // X теперь «Вперёд»
            a.OnKey(K.W, true);          // физическая W больше не «Вперёд»
            Assert.True(a.IsDown(K.W));  // X всё ещё зажата
            a.OnKey(K.X, false);
            Assert.False(a.IsDown(K.W));
        }

        [Fact]
        public void Swapped_keys_follow_the_swap()
        {
            var a = new ActionState(_s);
            Assert.True(_s.BindKey(K.W, K.S));   // W и S меняются местами
            a.OnKey(K.S, true);
            Assert.True(a.IsDown(K.W)); Assert.False(a.IsDown(K.S));
            Assert.Equal(1, a.Axis(K.S, K.W));
        }

        [Fact]
        public void Axis_cancels_when_both_are_down()
        {
            var a = new ActionState(_s);
            a.OnKey(K.A, true);
            Assert.Equal(-1, a.Axis(K.A, K.D));
            a.OnKey(K.D, true);
            Assert.Equal(0, a.Axis(K.A, K.D));
        }

        [Fact]
        public void Release_all_clears_held_and_reports_release()
        {
            var a = new ActionState(_s);
            a.OnKey(K.W, true); a.OnKey(K.Shift, true);
            a.ReleaseAll();
            Assert.Equal(0, a.HeldCount);
            Assert.False(a.IsDown(K.W));
            Assert.True(a.JustReleased(K.W));
            Assert.False(a.JustPressed(K.W));
        }

        [Fact]
        public void Zero_key_is_ignored()
        {
            var a = new ActionState(_s);
            a.OnKey(0, true);
            Assert.Equal(0, a.HeldCount);
        }
    }

    public class TimeScaleGateTests
    {
        sealed class FakeTime : ITimeScale { public float Scale { get; set; } = 1f; }

        [Fact]
        public void Freeze_sets_zero_and_resume_restores()
        {
            var t = new FakeTime(); var g = new TimeScaleGate(t);
            g.Freeze();
            Assert.Equal(0f, t.Scale); Assert.True(g.Frozen);
            g.Resume();
            Assert.Equal(1f, t.Scale); Assert.False(g.Frozen);
        }

        [Fact]
        public void Slow_motion_survives_pause()
        {
            var t = new FakeTime(); var g = new TimeScaleGate(t);
            g.SetGameScale(0.3f);
            Assert.Equal(0.3f, t.Scale);
            g.Freeze(); Assert.Equal(0f, t.Scale);
            g.Resume(); Assert.Equal(0.3f, t.Scale);
        }

        [Fact]
        public void Slow_motion_requested_during_pause_does_not_unpause()
        {
            var t = new FakeTime(); var g = new TimeScaleGate(t);
            g.Freeze();
            g.SetGameScale(0.5f);
            Assert.Equal(0f, t.Scale);
            g.Resume();
            Assert.Equal(0.5f, t.Scale);
        }

        [Fact]
        public void Scale_set_outside_the_gate_is_adopted_on_freeze()
        {
            var t = new FakeTime(); var g = new TimeScaleGate(t);
            t.Scale = 0.25f;
            g.Freeze(); g.Resume();
            Assert.Equal(0.25f, t.Scale);
        }

        [Fact]
        public void Double_freeze_and_stray_resume_are_harmless()
        {
            var t = new FakeTime(); var g = new TimeScaleGate(t);
            g.Resume(); Assert.Equal(1f, t.Scale);
            g.Freeze(); g.Freeze();
            Assert.Equal(0f, t.Scale);
            g.Resume();
            Assert.Equal(1f, t.Scale);   // не 0: второй Freeze не затирает сохранённый масштаб
        }

        [Fact]
        public void Existing_zero_scale_does_not_become_game_scale()
        {
            var t = new FakeTime { Scale = 0f }; var g = new TimeScaleGate(t);
            Assert.Equal(1f, g.GameScale);
            g.Freeze(); g.Resume();
            Assert.Equal(1f, t.Scale);
        }

        [Fact]
        public void Negative_scale_is_clamped()
        {
            var t = new FakeTime(); var g = new TimeScaleGate(t);
            g.SetGameScale(-2f);
            Assert.Equal(0f, t.Scale);
        }
    }

    /// <summary>Клавиша → меню → пауза и действия, как это собирает Bootstrap.</summary>
    public class RouterPauseTests
    {
        sealed class FakeTime : ITimeScale { public float Scale { get; set; } = 1f; }
        sealed class FakeCursor : ICursor { public bool Captured { get; set; } = true; }
        sealed class FakeUi : IMenuUi
        {
            public bool InGame { get; set; } = true;
            public bool Loading { get; set; }
            public bool DemoPanelOpen { get; set; }
            public bool CanRetry { get; set; } = true;
            public readonly List<string> Log = new List<string>();
            public void BuildScreen(MenuScreen s) => Log.Add("screen:" + s);
            public void HideObjectives() => Log.Add("hide");
            public void ShowObjectives() => Log.Add("show");
            public void Retry() => Log.Add("retry");
        }

        readonly FakeTime _time = new FakeTime();
        readonly FakeCursor _cursor = new FakeCursor();
        readonly FakeUi _ui = new FakeUi();
        readonly Settings _settings = new Settings();
        readonly ActionState _actions;
        readonly TimeScaleGate _gate;
        readonly MenuFlow _menu;
        readonly InputRouter _router;

        public RouterPauseTests()
        {
            _actions = new ActionState(_settings);
            _gate = new TimeScaleGate(_time);
            _menu = new MenuFlow(new PauseHost(_ui, _gate, _cursor, _actions), _settings);
            _router = new InputRouter(_menu, _actions);
        }

        [Fact]
        public void Game_keys_reach_actions_while_playing()
        {
            _router.Feed(K.W, true);
            Assert.True(_actions.IsDown(K.W));
            _router.Feed(K.W, false);
            Assert.False(_actions.IsDown(K.W));
        }

        [Fact]
        public void Escape_pauses_by_time_scale_and_frees_the_cursor()
        {
            _router.Feed(K.Escape, true);
            Assert.True(_menu.Paused);
            Assert.Equal(0f, _time.Scale);
            Assert.False(_cursor.Captured);
            Assert.Equal(new[] { "hide", "screen:Pause" }, _ui.Log);
            Assert.False(_actions.IsDown(K.Escape));   // Esc не попадает в игру
        }

        [Fact]
        public void Second_escape_resumes_and_restores_slow_motion()
        {
            _gate.SetGameScale(0.3f);
            _router.Feed(K.Escape, true); _router.Feed(K.Escape, false);
            _router.Feed(K.Escape, true);
            Assert.False(_menu.Paused);
            Assert.Equal(0.3f, _time.Scale);
            Assert.True(_cursor.Captured);
            Assert.Contains("show", _ui.Log);
        }

        [Fact]
        public void Held_keys_are_released_by_pause_and_not_resurrected()
        {
            _router.Feed(K.W, true); _router.Feed(K.Shift, true);
            _router.Feed(K.Escape, true);
            Assert.False(_actions.IsDown(K.W)); Assert.False(_actions.IsDown(K.Shift));
            _router.Feed(K.W, false);                   // отпустили во время паузы
            _router.Feed(K.Escape, false); _router.Feed(K.Escape, true);
            Assert.False(_actions.IsDown(K.W));
        }

        [Fact]
        public void Presses_during_pause_do_not_reach_the_game()
        {
            _router.Feed(K.Escape, true);
            _router.Feed(K.E, true);
            Assert.False(_actions.IsDown(K.E));
            _router.Feed(K.Escape, true);
            Assert.False(_actions.IsDown(K.E));
        }

        [Fact]
        public void Escape_is_ignored_while_loading_or_with_demo_panel()
        {
            _ui.Loading = true;
            _router.Feed(K.Escape, true);
            Assert.False(_menu.Paused); Assert.Equal(1f, _time.Scale);
            _ui.Loading = false; _ui.DemoPanelOpen = true;
            _router.Feed(K.Escape, false); _router.Feed(K.Escape, true);
            Assert.False(_menu.Paused);
        }

        [Fact]
        public void Echo_events_are_not_actions_and_do_not_toggle_pause()
        {
            _router.Feed(K.Escape, true, echo: true);
            Assert.False(_menu.Paused);
            _router.Feed(K.W, true, echo: true);
            Assert.False(_actions.IsDown(K.W));
        }

        [Fact]
        public void B_retries_from_checkpoint()
        {
            _router.Feed(K.B, true);
            Assert.Contains("retry", _ui.Log);
            Assert.False(_actions.IsDown(K.B));
        }

        [Fact]
        public void Death_screen_freezes_the_world_too()
        {
            _menu.ShowResult(finished: false);
            Assert.Equal(0f, _time.Scale);
            Assert.False(_cursor.Captured);
            _menu.Resume();
            Assert.Equal(1f, _time.Scale);
        }

        [Fact]
        public void Key_capture_in_options_rebinds_a_russian_layout_friendly_physical_key()
        {
            _router.Feed(K.Escape, true);        // пауза
            _menu.OpenOptions();
            _menu.BeginBind(K.W);
            _router.Feed(K.X, true);             // физическая X, на русской раскладке это «Ч»
            Assert.Equal(K.X, _settings.Keys[K.W]);
            Assert.Equal(0, _menu.Capture);
            Assert.False(_actions.IsDown(K.X));  // захват поглотил нажатие
        }

        [Fact]
        public void Reserved_key_is_refused_in_capture()
        {
            _router.Feed(K.Escape, true);
            _menu.OpenOptions();
            _menu.BeginBind(K.W);
            _router.Feed(K.Tab, true);
            Assert.Equal(K.W, _settings.Keys[K.W]);
            Assert.Equal(K.W, _menu.Capture);
        }

        [Fact]
        public void Mouse_click_cancels_capture()
        {
            _router.Feed(K.Escape, true);
            _menu.OpenOptions(); _menu.BeginBind(K.W);
            _router.MouseClick();
            Assert.Equal(0, _menu.Capture);
        }

        [Fact]
        public void Focus_loss_releases_everything()
        {
            _router.Feed(K.W, true);
            _router.FocusLost();
            Assert.False(_actions.IsDown(K.W));
        }

        [Fact]
        public void Title_menu_does_not_start_in_game_mode()
        {
            var ui = new FakeUi { InGame = false };
            var m = new MenuFlow(new PauseHost(ui, new TimeScaleGate(new FakeTime()), new FakeCursor(), _actions), _settings);
            Assert.Equal(MenuScreen.Title, m.Screen);
            Assert.Contains("screen:Title", ui.Log);
        }
    }
}
