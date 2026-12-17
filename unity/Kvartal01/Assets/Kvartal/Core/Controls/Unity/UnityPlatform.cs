using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Kvartal.Core.Controls.UnityAdapters
{
    /// <summary>Time.timeScale как <see cref="ITimeScale"/>. Update, uGUI и ввод при нуле работают, FixedUpdate и физика стоят.</summary>
    public sealed class UnityTimeScale : ITimeScale
    {
        public float Scale
        {
            get => Time.timeScale;
            set => Time.timeScale = value;
        }
    }

    /// <summary>Курсор: в игре заперт и спрятан, в меню свободен.</summary>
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

    /// <summary>Таблица Key Input System → код Godot. Строится один раз по именам элементов Key (без выделений в кадре).</summary>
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
    /// Опрос клавиатуры: события нажатия и отпускания этого кадра уходят в <see cref="InputRouter"/>.
    /// Опрос по кадрам не даёт автоповтора, поэтому echo всегда false (меню его и так игнорирует).
    /// Класс не MonoBehaviour, чтобы проверяться без сцены.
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
                // Отпускания раньше нажатий: быстрый «отпустил и нажал заново» не потеряет нажатие
                foreach (var key in keyboard.allKeys)
                    if (key.wasReleasedThisFrame && _table.TryGetValue(key.keyCode, out int up)) _router.Feed(up, false);
                foreach (var key in keyboard.allKeys)
                    if (key.wasPressedThisFrame && _table.TryGetValue(key.keyCode, out int down)) _router.Feed(down, true);
            }
            if (mouse != null && mouse.leftButton.wasPressedThisFrame) _router.MouseClick();
        }
    }

    /// <summary>
    /// Тонкая обвязка: Update опрашивает клавиатуру, LateUpdate закрывает кадр, потеря фокуса отпускает всё.
    /// Создаёт Bootstrap: <c>gameObject.AddComponent&lt;ControlsBehaviour&gt;().Bind(router)</c>.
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
