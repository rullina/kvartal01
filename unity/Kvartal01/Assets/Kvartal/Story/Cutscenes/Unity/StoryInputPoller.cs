using System;
using UnityEngine.InputSystem;

namespace Kvartal.Story.Cutscenes.UnityAdapters
{
    /// <summary>
    /// Poll physical Input System keys for cutscenes (Space for skip/tap, E for hints)
    /// and the choice panel (Space / Enter / NumpadEnter).
    /// Use a plain class for tests without a scene, like KeyboardPoller in Core/Controls.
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
        /// Return true if the choice panel or active cutscene consumed the key press.
        /// Per-frame polling has no auto-repeat (echo always false).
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
            // Process releases before presses to keep rapid re-presses.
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
