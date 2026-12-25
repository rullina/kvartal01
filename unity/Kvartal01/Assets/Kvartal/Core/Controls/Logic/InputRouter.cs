using System;
using Kvartal.Core.State;

namespace Kvartal.Core.Controls
{
    /// <summary>
    /// Godot key handling runs the menu first (<see cref="MenuFlow.HandleKey"/> for Esc, B and settings key capture).
    /// Only unconsumed events reach game actions. Block new presses while menus or settings are open.
    /// Always pass releases through to prevent stuck actions.
    /// </summary>
    public sealed class InputRouter
    {
        readonly MenuFlow _menu;
        readonly ActionState _actions;

        public InputRouter(MenuFlow menu, ActionState actions)
        {
            _menu = menu ?? throw new ArgumentNullException(nameof(menu));
            _actions = actions ?? throw new ArgumentNullException(nameof(actions));
        }

        /// <summary>Single keyboard event. physicalKey uses <see cref="PhysicalKeys"/> codes. Ignore 0.</summary>
        public void Feed(int physicalKey, bool pressed, bool echo = false)
        {
            if (physicalKey == 0) return;
            if (_menu.HandleKey(physicalKey, pressed, echo)) return;
            if (pressed && (_menu.Visible || _menu.OptionsOpen)) return;
            if (echo) return;
            _actions.OnKey(physicalKey, pressed);
        }

        /// <summary>Left click cancels key capture in settings as in the Godot panel.</summary>
        public void MouseClick() => _menu.MouseClick();

        /// <summary>Release all keys on focus loss to prevent stuck input until focus returns.</summary>
        public void FocusLost() => _actions.ReleaseAll();

        public void EndFrame() => _actions.EndFrame();
    }
}
