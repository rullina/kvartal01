using System;
using UnityEngine.InputSystem;

namespace Kvartal.Story.Cutscenes.UnityAdapters
{
    /// <summary>
    /// Опрос физических клавиш Input System для катсцены (Пробел — пропуск/tap, E — подсказка)
    /// и карточки выбора (Пробел / Enter / NumpadEnter).
    /// Класс не MonoBehaviour, чтобы проверяться в тестах без сцены (как KeyboardPoller в Core/Controls).
    /// </summary>
    public sealed class StoryInputPoller
    {
        readonly Timeline _timeline;
        readonly ChoicePanelState _choice;
        readonly Key _interactKey;

        public StoryInputPoller(Timeline timeline, ChoicePanelState choice = null, Key interactKey = Key.E)
        {
            _timeline = timeline ?? throw new ArgumentNullException(nameof(timeline));
            _choice = choice;
            _interactKey = interactKey;
        }

        /// <summary>
        /// Возвращает true, если нажатие было поглощено карточкой выбора или активной катсценой.
        /// Опрос по кадрам не даёт автоповтора (echo всегда false).
        /// </summary>
        public bool Poll(Keyboard keyboard)
        {
            if (keyboard == null) return false;

            if (_choice != null && _choice.Visible)
            {
                bool confirmed = false;
                foreach (var key in keyboard.allKeys)
                {
                    if (!key.wasPressedThisFrame) continue;
                    if (key.keyCode == Key.Space || key.keyCode == Key.Enter || key.keyCode == Key.NumpadEnter)
                    {
                        confirmed |= _choice.HandleConfirmKey(true, false);
                    }
                }
                return confirmed;
            }

            if (!_timeline.Active) return false;

            bool consumed = false;
            // Отпускания раньше нажатий: быстрый «отпустил и нажал заново» не потеряет нажатие.
            foreach (var key in keyboard.allKeys)
            {
                if (!key.wasReleasedThisFrame) continue;
                if (key.keyCode == Key.Space)
                    consumed |= _timeline.HandleKey(StoryKey.Space, false, false);
                else if (key.keyCode == _interactKey)
                    consumed |= _timeline.HandleKey(StoryKey.Interact, false, false);
            }

            foreach (var key in keyboard.allKeys)
            {
                if (!key.wasPressedThisFrame) continue;
                if (key.keyCode == Key.Space)
                    consumed |= _timeline.HandleKey(StoryKey.Space, true, false);
                else if (key.keyCode == _interactKey)
                    consumed |= _timeline.HandleKey(StoryKey.Interact, true, false);
            }

            return consumed;
        }
    }
}
