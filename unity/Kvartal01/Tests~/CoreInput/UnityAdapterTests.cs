using System.Collections.Generic;
using Kvartal.Core.Controls.UnityAdapters;
using Kvartal.Core.State;
using UnityEngine;
using UnityEngine.InputSystem;
using Xunit;

namespace Kvartal.Core.Controls.Tests
{
    /// <summary>Unity-часть адаптера против заглушек. Заглушки статические, поэтому тесты идут по очереди.</summary>
    [Collection("unity-statics")]
    public class UnityAdapterTests
    {
        sealed class Ui : IMenuUi
        {
            public bool InGame => true; public bool Loading => false; public bool DemoPanelOpen => false; public bool CanRetry => true;
            public void BuildScreen(MenuScreen s) { }
            public void HideObjectives() { }
            public void ShowObjectives() { }
            public void Retry() { }
        }

        readonly Settings _settings = new Settings();
        readonly ActionState _actions;
        readonly MenuFlow _menu;
        readonly InputRouter _router;
        readonly KeyboardPoller _poller;
        readonly Keyboard _kb = new Keyboard();
        readonly Mouse _mouse = new Mouse();

        public UnityAdapterTests()
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
            _actions = new ActionState(_settings);
            var host = new PauseHost(new Ui(), new TimeScaleGate(new UnityTimeScale()), new UnityCursor(), _actions);
            _menu = new MenuFlow(host, _settings);
            _router = new InputRouter(_menu, _actions);
            _poller = new KeyboardPoller(_router);
        }

        KeyControl Key(Key k, bool pressed = false, bool released = false)
        {
            var c = new KeyControl { keyCode = k, wasPressedThisFrame = pressed, wasReleasedThisFrame = released };
            _kb.allKeys.Add(c);
            return c;
        }

        [Fact]
        public void Table_covers_default_actions_and_skips_unknown_keys()
        {
            var t = UnityKeyTable.Build();
            Assert.Equal(K.W, t[UnityEngine.InputSystem.Key.W]);
            Assert.Equal(K.Ctrl, t[UnityEngine.InputSystem.Key.LeftCtrl]);
            Assert.False(t.ContainsKey(UnityEngine.InputSystem.Key.None));
            Assert.False(t.ContainsKey(UnityEngine.InputSystem.Key.OEM1));
        }

        [Fact]
        public void Poll_press_then_release()
        {
            var w = Key(UnityEngine.InputSystem.Key.W, pressed: true);
            _poller.Poll(_kb);
            Assert.True(_actions.IsDown(K.W));
            w.wasPressedThisFrame = false; w.wasReleasedThisFrame = true;
            _router.EndFrame();
            _poller.Poll(_kb);
            Assert.False(_actions.IsDown(K.W));
        }

        [Fact]
        public void Poll_handles_modifier_on_either_side()
        {
            Key(UnityEngine.InputSystem.Key.RightShift, pressed: true);
            _poller.Poll(_kb);
            Assert.True(_actions.IsDown(K.Shift));
        }

        [Fact]
        public void Poll_ignores_unknown_keys_and_missing_devices()
        {
            Key(UnityEngine.InputSystem.Key.OEM1, pressed: true);
            _poller.Poll(_kb);
            Assert.Equal(0, _actions.HeldCount);
            _poller.Poll(null, null);   // клавиатуры нет (например, только геймпад)
        }

        [Fact]
        public void Escape_pauses_through_unity_time_scale_and_cursor()
        {
            Key(UnityEngine.InputSystem.Key.Escape, pressed: true);
            _poller.Poll(_kb);
            Assert.True(_menu.Paused);
            Assert.Equal(0f, Time.timeScale);
            Assert.Equal(CursorLockMode.None, Cursor.lockState);
            Assert.True(Cursor.visible);
            _kb.allKeys.Clear();
            Key(UnityEngine.InputSystem.Key.Escape, pressed: true);
            _router.EndFrame();
            _poller.Poll(_kb);
            Assert.Equal(1f, Time.timeScale);
            Assert.Equal(CursorLockMode.Locked, Cursor.lockState);
            Assert.False(Cursor.visible);
        }

        [Fact]
        public void Release_then_press_in_one_frame_keeps_the_press()
        {
            var w = Key(UnityEngine.InputSystem.Key.W, pressed: true, released: true);
            _poller.Poll(_kb);
            Assert.True(_actions.IsDown(K.W));
        }

        [Fact]
        public void Mouse_click_cancels_key_capture()
        {
            Key(UnityEngine.InputSystem.Key.Escape, pressed: true);
            _poller.Poll(_kb);
            _menu.OpenOptions(); _menu.BeginBind(K.W);
            _mouse.leftButton.wasPressedThisFrame = true;
            _kb.allKeys.Clear();
            _poller.Poll(_kb, _mouse);
            Assert.Equal(0, _menu.Capture);
        }

        [Fact]
        public void Russian_layout_is_irrelevant_physical_key_drives_the_action()
        {
            // Input System отдаёт Key.W для клавиши на месте W независимо от раскладки (на русской это «Ц»)
            Key(UnityEngine.InputSystem.Key.W, pressed: true);
            _poller.Poll(_kb);
            Assert.True(_actions.IsDown(K.W));
        }
    }
}
