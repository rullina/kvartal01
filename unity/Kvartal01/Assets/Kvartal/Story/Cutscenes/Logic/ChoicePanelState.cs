using System;

namespace Kvartal.Story.Cutscenes
{
    /// <summary>
    /// Engine-independent choice panel logic from scripts/story/choice_panel.gd (U-13).
    /// Default mode shows DefaultTitle and the DefaultOption checkbox.
    /// Roll call mode (rollcall) shows RollcallTitle and the RollcallOption checkbox.
    /// Check the box or press Space, Enter or NumpadEnter. Wait 0.28 s excluding pauses, raise Confirmed and close.
    /// Keep both English choices faithful to choice_panel.gd without softening or embellishment.
    /// </summary>
    public sealed class ChoicePanelState
    {
        public const float ConfirmDelaySeconds = 0.28f;
        public const string DefaultTitle = "YARIK";
        public const string DefaultOption = "KILL THEM ALL";
        public const string RollcallTitle = "STADIUM   /   INCOMING";
        public const string RollcallOption = "TAKE THE CALL";

        public event Action Confirmed;

        public bool Visible { get; private set; }
        public bool Rollcall { get; private set; }
        public string Title => Rollcall ? RollcallTitle : DefaultTitle;
        public string OptionText => Rollcall ? RollcallOption : DefaultOption;
        public bool Checked { get; private set; }
        public bool PendingConfirm { get; private set; }
        public float ConfirmTimer { get; private set; }
        public bool Closed { get; private set; }

        public void Show(bool rollcall = false)
        {
            Rollcall = rollcall;
            Visible = true;
            Checked = false;
            PendingConfirm = false;
            ConfirmTimer = 0f;
            Closed = false;
        }

        public void Hide()
        {
            Visible = false;
            Checked = false;
            PendingConfirm = false;
            ConfirmTimer = 0f;
        }

        /// <summary>Toggle the checkbox via UI Toggle or keyboard. Ignore repeated checks.</summary>
        public void SetChecked(bool on)
        {
            if (!Visible || Closed) return;
            Checked = on;
            if (on && !PendingConfirm)
            {
                PendingConfirm = true;
                ConfirmTimer = 0f;
            }
        }

        /// <summary>
        /// Handle a confirmation key (Space, Enter, NumpadEnter).
        /// Return true if the visible panel consumed the event.
        /// </summary>
        public bool HandleConfirmKey(bool pressed, bool echo)
        {
            if (!Visible || Closed) return false;
            if (!pressed || echo) return false;
            SetChecked(true);
            return true;
        }

        /// <summary>
        /// Advance the confirmation timer with Unity Time.deltaTime to match Godot create_timer(0.28, false),
        /// which pauses with the scene tree.
        /// </summary>
        public void Tick(float dt)
        {
            if (!Visible || !PendingConfirm || Closed) return;
            if (dt <= 0f) return;
            ConfirmTimer += dt;
            if (ConfirmTimer >= ConfirmDelaySeconds)
            {
                PendingConfirm = false;
                Visible = false;
                Closed = true;
                Confirmed?.Invoke();
            }
        }
    }
}
