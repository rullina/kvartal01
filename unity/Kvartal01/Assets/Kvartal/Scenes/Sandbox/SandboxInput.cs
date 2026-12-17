using Kvartal.Core.Player.Adapter;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Kvartal.Sandbox
{
    // Read devices in Update, then deliver a stable snapshot to PlayerAdapter.FixedUpdate.
    sealed class SandboxInput : IPlayerInputSource
    {
        SandboxButtons buttons;
        bool jumpHeld;
        Vector2 movement, delta;
        public bool Forward => movement.y > 0;
        public bool Back => movement.y < 0;
        public bool Left => movement.x < 0;
        public bool Right => movement.x > 0;
        public bool Run { get; private set; }
        public bool Jump { get; private set; }
        public bool Crouch { get; private set; }
        public bool ToggleProneDown { get; private set; }
        public bool Aim { get; private set; }
        public bool LookLeft { get; private set; }
        public bool LookRight { get; private set; }
        public bool LookUp { get; private set; }
        public bool LookDown { get; private set; }

#if ENABLE_INPUT_SYSTEM
        readonly InputActionMap map;
        readonly InputAction move, look, sprint, jump, crouch, crouchAlt, prone, aim, checkpoint, pause;

        public SandboxInput(InputActionAsset actions)
        {
            map = actions.FindActionMap("Player", true);
            move = map["Move"];
            look = map["Look"];
            sprint = map["Sprint"];
            jump = map["Jump"];
            crouch = map["Crouch"];
            crouchAlt = map["CrouchAlt"];
            prone = map["Prone"];
            aim = map["Aim"];
            checkpoint = map["Checkpoint"];
            pause = map["Pause"];
            map.Enable();
        }

        public bool Restart => checkpoint.WasPressedThisFrame();
        public bool Pause => pause.WasPressedThisFrame();
        public void Disable() => map.Disable();

        public void Sample()
        {
            movement = move.ReadValue<Vector2>();
            delta = look.ReadValue<Vector2>();
            delta.y = -delta.y;
            Run = sprint.IsPressed();
            jumpHeld = jump.IsPressed();
            buttons.Sample(jump.WasPressedThisFrame(), prone.WasPressedThisFrame());
            Crouch = crouch.IsPressed() || crouchAlt.IsPressed();
            Aim = aim.IsPressed();
            var keys = Keyboard.current;
            LookLeft = keys?.leftArrowKey.isPressed == true;
            LookRight = keys?.rightArrowKey.isPressed == true;
            LookUp = keys?.upArrowKey.isPressed == true;
            LookDown = keys?.downArrowKey.isPressed == true;
        }
#else
        readonly LegacyPlayerInput keys = new LegacyPlayerInput();
        public SandboxInput(UnityEngine.InputSystem.InputActionAsset actions) { }
        public bool Restart => Input.GetKeyDown(KeyCode.B);
        public bool Pause => Input.GetKeyDown(KeyCode.Escape);
        public void Disable() { }

        public void Sample()
        {
            movement = new Vector2((keys.Right ? 1 : 0) - (keys.Left ? 1 : 0),
                                   (keys.Forward ? 1 : 0) - (keys.Back ? 1 : 0));
            keys.MouseDelta(out delta.x, out delta.y);
            Run = keys.Run;
            jumpHeld = keys.Jump;
            buttons.Sample(Input.GetKeyDown(KeyCode.Space), keys.ToggleProneDown);
            Crouch = keys.Crouch;
            Aim = keys.Aim;
            LookLeft = keys.LookLeft;
            LookRight = keys.LookRight;
            LookUp = keys.LookUp;
            LookDown = keys.LookDown;
        }
#endif
        public void Tick(bool grounded)
        {
            buttons.Tick(grounded, out bool buffered, out bool proneDown);
            Jump = jumpHeld || buffered;
            ToggleProneDown = proneDown;
        }

        internal void WalkForCheck(bool sprintAndJump)
        {
            movement = Vector2.up;
            Run = sprintAndJump;
            buttons.Sample(sprintAndJump, false);
        }

        public void Clear()
        {
            buttons = default;
            movement = delta = Vector2.zero;
            Run = jumpHeld = Jump = ToggleProneDown = Aim = Crouch = false;
            LookLeft = LookRight = LookUp = LookDown = false;
        }

        public void MouseDelta(out float x, out float y) { x = delta.x; y = delta.y; }
    }
}
