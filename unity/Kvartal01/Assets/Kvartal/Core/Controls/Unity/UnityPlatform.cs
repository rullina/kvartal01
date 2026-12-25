using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Kvartal.Core.Controls.UnityAdapters
{
    /// <summary>Time.timeScale as <see cref="ITimeScale"/>. At zero, Update, uGUI and input run while FixedUpdate and physics stop.</summary>
    public sealed class UnityTimeScale : ITimeScale
    {
        public float Scale
        {
            get => Time.timeScale;
            set => Time.timeScale = value;
        }
    }

    /// <summary>Lock and hide the cursor during play. Free it in menus.</summary>
    public sealed class UnityCursor : ICursor
    {
        public bool Captured
        {
            get => Cursor.lockState == CursorLockMode.Locked;
            set
            {
                Cursor.lockState = value ? CursorLockMode.Locked : CursorLockMode.None;
                Cursor.visible = !value;
            }
        }
    }

    /// <summary>Build the Input System Key → Godot code table once from Key names to avoid per-frame allocations.</summary>
    public static class UnityKeyTable
    {
        public static Dictionary<Key, int> Build()
        {
            var table = new Dictionary<Key, int>();
            foreach (string name in Enum.GetNames(typeof(Key)))
            {
                int code = PhysicalKeys.FromName(name);
                if (code == 0) continue;
                table[(Key)Enum.Parse(typeof(Key), name)] = code;
            }
            return table;
        }
    }

    /// <summary>
    /// Poll the keyboard and send this frame's presses and releases to <see cref="InputRouter"/>.
    /// Frame polling has no auto-repeat, so echo is always false. The menu ignores it anyway.
    /// A plain class allows testing without a scene.
    /// </summary>
    public sealed class KeyboardPoller
    {
        readonly InputRouter _router;
        readonly Dictionary<Key, int> _table;

        public KeyboardPoller(InputRouter router, Dictionary<Key, int> table = null)
        {
            _router = router ?? throw new ArgumentNullException(nameof(router));
            _table = table ?? UnityKeyTable.Build();
        }

        public void Poll(Keyboard keyboard, Mouse mouse = null)
        {
            if (keyboard != null)
            {
                // Process releases before presses to keep rapid re-presses.
                foreach (var key in keyboard.allKeys)
                    if (key.wasReleasedThisFrame && _table.TryGetValue(key.keyCode, out int up)) _router.Feed(up, false);
                foreach (var key in keyboard.allKeys)
                    if (key.wasPressedThisFrame && _table.TryGetValue(key.keyCode, out int down)) _router.Feed(down, true);
            }
            if (mouse != null && mouse.leftButton.wasPressedThisFrame) _router.MouseClick();
        }
    }

    /// <summary>
    /// Update polls the keyboard, LateUpdate ends the frame and focus loss releases all keys.
    /// Bootstrap creates it with <c>gameObject.AddComponent&lt;ControlsBehaviour&gt;().Bind(router)</c>.
    /// </summary>
    public sealed class ControlsBehaviour : MonoBehaviour
    {
        InputRouter _router;
        KeyboardPoller _poller;

        public void Bind(InputRouter router)
        {
            _router = router;
            _poller = new KeyboardPoller(router);
        }

        void Update()
        {
            if (_poller != null) _poller.Poll(Keyboard.current, Mouse.current);
        }

        void LateUpdate()
        {
            if (_router != null) _router.EndFrame();
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused && _router != null) _router.FocusLost();
        }
    }
}
