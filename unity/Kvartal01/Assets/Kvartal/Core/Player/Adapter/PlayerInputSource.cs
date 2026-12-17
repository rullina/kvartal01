#if UNITY_5_3_OR_NEWER
using UnityEngine;

namespace Kvartal.Core.Player.Adapter
{
    /// <summary>Ввод игрока в терминах Godot (scripts/player.gd). Реализация для Input System пишется отдельно.</summary>
    public interface IPlayerInputSource
    {
        bool Forward { get; }
        bool Back { get; }
        bool Left { get; }
        bool Right { get; }
        bool Run { get; }
        bool Crouch { get; }
        bool Jump { get; }
        bool Aim { get; }
        bool ToggleProneDown { get; }
        bool LookLeft { get; }
        bool LookRight { get; }
        bool LookUp { get; }
        bool LookDown { get; }
        /// <summary>Смещение мыши в пикселях за кадр, оси Godot: вправо +, вниз +.</summary>
        void MouseDelta(out float x, out float y);
    }

    /// <summary>
    /// Клавиши как в Godot: WASD, Shift, Ctrl или C, Пробел, Z, стрелки, правая кнопка мыши.
    /// Старый Input Manager. Оси "Mouse X" и "Mouse Y" должны иметь чувствительность 1 (иначе значения масштабируются).
    /// </summary>
    public sealed class LegacyPlayerInput : IPlayerInputSource
    {
        public bool Forward => Input.GetKey(KeyCode.W);
        public bool Back => Input.GetKey(KeyCode.S);
        public bool Left => Input.GetKey(KeyCode.A);
        public bool Right => Input.GetKey(KeyCode.D);
        public bool Run => Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        public bool Crouch => Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) || Input.GetKey(KeyCode.C);
        public bool Jump => Input.GetKey(KeyCode.Space);
        public bool Aim => Input.GetMouseButton(1);
        public bool ToggleProneDown => Input.GetKeyDown(KeyCode.Z);
        public bool LookLeft => Input.GetKey(KeyCode.LeftArrow);
        public bool LookRight => Input.GetKey(KeyCode.RightArrow);
        public bool LookUp => Input.GetKey(KeyCode.UpArrow);
        public bool LookDown => Input.GetKey(KeyCode.DownArrow);

        public void MouseDelta(out float x, out float y)
        {
            x = Input.GetAxisRaw("Mouse X");
            y = -Input.GetAxisRaw("Mouse Y");   // в Unity вверх положительно, в Godot вниз
        }
    }
}
#endif
