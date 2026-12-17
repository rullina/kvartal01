using System;
using Kvartal.Core.State;

namespace Kvartal.Core.Controls
{
    /// <summary>
    /// Порядок обработки клавиши как в Godot: сначала меню (<see cref="MenuFlow.HandleKey"/>: Esc, B, захват клавиши
    /// в настройках), и только непоглощённое попадает в игровые действия. Пока меню или настройки открыты,
    /// новые нажатия в игру не идут; отпускание проходит всегда, чтобы действие не «залипло».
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

        /// <summary>Одно событие клавиатуры. physicalKey — код из <see cref="PhysicalKeys"/>; 0 игнорируется.</summary>
        public void Feed(int physicalKey, bool pressed, bool echo = false)
        {
            if (physicalKey == 0) return;
            if (_menu.HandleKey(physicalKey, pressed, echo)) return;
            if (pressed && (_menu.Visible || _menu.OptionsOpen)) return;
            if (echo) return;
            _actions.OnKey(physicalKey, pressed);
        }

        /// <summary>Левая кнопка мыши (отменяет захват клавиши в настройках, как в панели Godot).</summary>
        public void MouseClick() => _menu.MouseClick();

        /// <summary>Окно потеряло фокус: отпустить всё, иначе клавиша «залипнет», пока окно не вернётся.</summary>
        public void FocusLost() => _actions.ReleaseAll();

        public void EndFrame() => _actions.EndFrame();
    }
}
