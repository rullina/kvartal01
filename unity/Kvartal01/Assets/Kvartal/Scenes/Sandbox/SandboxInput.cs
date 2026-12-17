#if ENABLE_INPUT_SYSTEM
using Kvartal.Core.Player.Adapter;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Kvartal.Sandbox
{
    // Адаптер опрашивает движение в FixedUpdate, а обзор в Update.
    sealed class SandboxInput : IPlayerInputSource
    {
        readonly InputActionMap map;
        readonly InputAction move, look, sprint, jump, crouch, crouchAlt, prone, aim;
        public InputAction Checkpoint { get; }
        public InputAction Pause { get; }

        public SandboxInput(InputActionMap map)
        {
            this.map = map;
            move = map["Move"];
            look = map["Look"];
            sprint = map["Sprint"];
            jump = map["Jump"];
            crouch = map["Crouch"];
            crouchAlt = map["CrouchAlt"];
            prone = map["Prone"];
            aim = map["Aim"];
            Checkpoint = map["Checkpoint"];
            Pause = map["Pause"];
            map.Enable();
        }

        public bool Forward => move.ReadValue<Vector2>().y > 0;
        public bool Back => move.ReadValue<Vector2>().y < 0;
        public bool Left => move.ReadValue<Vector2>().x < 0;
        public bool Right => move.ReadValue<Vector2>().x > 0;
        public bool Run => sprint.IsPressed();
        public bool Jump => jump.IsPressed();
        public bool Crouch => crouch.IsPressed() || crouchAlt.IsPressed();
        public bool ToggleProneDown => prone.WasPressedThisFrame();
        public bool Aim => aim.IsPressed();
        public bool LookLeft => Keyboard.current?.leftArrowKey.isPressed == true;
        public bool LookRight => Keyboard.current?.rightArrowKey.isPressed == true;
        public bool LookUp => Keyboard.current?.upArrowKey.isPressed == true;
        public bool LookDown => Keyboard.current?.downArrowKey.isPressed == true;

        public void MouseDelta(out float x, out float y)
        {
            Vector2 delta = look.ReadValue<Vector2>();
            x = delta.x;
            y = -delta.y;
        }

        public void Disable() => map.Disable();
    }
}
#endif
