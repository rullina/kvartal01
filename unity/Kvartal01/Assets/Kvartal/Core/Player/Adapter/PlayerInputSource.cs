#if UNITY_5_3_OR_NEWER
using UnityEngine;

namespace Kvartal.Core.Player.Adapter
{
    /// <summary>Player input in Godot terms (scripts/player.gd). Input System implementation is separate.</summary>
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
        /// <summary>Mouse movement in pixels per frame using Godot axes (right and down positive).</summary>
        void MouseDelta(out float x, out float y);
    }

    /// <summary>
    /// Godot controls use WASD, Shift, Ctrl or C, Space, Z, arrows and right mouse button.
    /// Legacy Input Manager. Set "Mouse X" and "Mouse Y" sensitivity to 1 to avoid scaling.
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
            y = -Input.GetAxisRaw("Mouse Y");   // Unity uses positive up, Godot positive down.
        }
    }
}
#endif
