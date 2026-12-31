using ReplayWindow = Kvartal.Contracts.ReplayWindow;
using System;
using Kvartal.Game.Injuries;
using Kvartal.Vehicles.Pilot;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Kvartal.Game.FirstAid
{
    // Resolve after normal gameplay, including weapon input, damage and the scaled wound tick.
    [DefaultExecutionOrder(1000), DisallowMultipleComponent]
    public sealed class PlayerFirstAid : MonoBehaviour
    {
        public const string Controls = "Hold J for 2 s on foot to stop bleeding";
        readonly TreatmentHold hold = new TreatmentHold();
        readonly CourtyardHudLabel label = new CourtyardHudLabel();
        WoundSystem wounds;
        NivaPilot pilot;
        Func<bool> canPlay, weaponBusy;
        Func<float> stainIntensity;
        int blockedFrame = -1;
        bool suspended;
        float confirmation;
        string message;

        public void Install(WoundSystem source, NivaPilot driver, Func<bool> gameplayActive,
            Func<bool> usingWeapon, Func<float> intensity)
        {
            if (wounds != null) throw new InvalidOperationException("First aid already installed.");
            if (!driver) throw new ArgumentNullException(nameof(driver));
            pilot = driver;
            canPlay = gameplayActive ?? throw new ArgumentNullException(nameof(gameplayActive));
            weaponBusy = usingWeapon ?? throw new ArgumentNullException(nameof(usingWeapon));
            stainIntensity = intensity ?? throw new ArgumentNullException(nameof(intensity));
            wounds = source ?? throw new ArgumentNullException(nameof(source));
            useGUILayout = false;
            if (isActiveAndEnabled) wounds.Changed += Changed;
        }

        void OnEnable()
        {
            if (wounds != null) wounds.Changed += Changed;
        }

        void OnDisable()
        {
            if (wounds != null) wounds.Changed -= Changed;
            Interrupt();
        }

        void OnApplicationFocus(bool focused)
        {
            if (!ReplayWindow.Virtual) Interrupt();
        }

        void OnApplicationPause(bool paused)
        {
            suspended = paused;
            Interrupt();
        }

        void Changed(WoundTarget target, WoundChange change)
        {
            if (target == wounds.Player && change != WoundChange.Bleed) Interrupt();
        }

        void Interrupt()
        {
            blockedFrame = Time.frameCount;
            hold.Cancel();
            message = null;
            confirmation = 0;
        }

        bool Playing => wounds != null && pilot && !suspended && ReplayWindow.Focused &&
            Time.timeScale > 0f && canPlay() && wounds.Player.IsAlive;

        void LateUpdate()
        {
            if (!Playing)
            {
                Interrupt();
                return;
            }
            if (!wounds.Player.IsBleeding)
            {
                hold.Cancel();
                confirmation -= Time.deltaTime;
                message = confirmation > 0 ? "Bleeding stopped" : null;
                return;
            }
            if (!pilot.CanUseWeapon)
            {
                hold.Cancel();
                message = pilot.IsDriving ? "Bleeding  /  Exit to treat" : null;
                return;
            }

            ReadInput(out bool pressed, out bool held, out bool attack);
            bool busy = attack || weaponBusy();
            if (hold.Step(Time.deltaTime, pressed, held, busy || blockedFrame == Time.frameCount))
            {
                // Successful treatment raises Clot synchronously. Never write health or inventory.
                if (wounds.TreatPlayer())
                {
                    confirmation = 1.2f;
                    message = "Bleeding stopped";
                }
                return;
            }
            message = hold.Active ? "Stopping bleed  /  Hold J" :
                busy ? "Bleeding  /  Weapon busy" :
                held ? "Bleeding  /  Release J" : "Bleeding  /  Hold J for 2 s";
        }

        static void ReadInput(out bool pressed, out bool held, out bool attack)
        {
#if ENABLE_INPUT_SYSTEM
            var key = Keyboard.current?.jKey;
            pressed = key?.wasPressedThisFrame == true;
            held = key?.isPressed == true;
            var mouse = Mouse.current;
            attack = mouse != null && (mouse.leftButton.isPressed || mouse.leftButton.wasPressedThisFrame ||
                mouse.rightButton.isPressed || mouse.rightButton.wasPressedThisFrame);
#else
            pressed = Input.GetKeyDown(KeyCode.J);
            held = Input.GetKey(KeyCode.J);
            attack = false;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER || !ENABLE_INPUT_SYSTEM
            attack |= Input.GetMouseButton(0) || Input.GetMouseButtonDown(0) ||
                      Input.GetMouseButton(1) || Input.GetMouseButtonDown(1);
#endif
        }

        void OnGUI()
        {
            if (message == null || Event.current.type != EventType.Repaint || !Playing) return;
            var layout = CourtyardHudLayout.Current;
            var row = layout.Treatment;
            label.Draw(row, OneMapText.Ui(message), 14);
            float intensity = Mathf.Clamp01(stainIntensity());
            var previous = GUI.color;
            try
            {
                if (intensity > 0 && wounds.Player.IsBleeding)
                {
                    GUI.color = Color.Lerp(new Color(1f, .73f, .32f, intensity),
                        new Color(1f, .32f, .24f, intensity), wounds.Player.Severity01);
                    Draw(row.x, row.y, 4, row.height, layout.Factor);
                }
                if (hold.Active)
                {
                    GUI.color = new Color(.41f, .89f, .8f);
                    Draw(row.x, row.yMax - 3, row.width * hold.Progress, 3, layout.Factor);
                }
            }
            finally { GUI.color = previous; }
        }

        static void Draw(float x, float y, float w, float h, float scale) =>
            GUI.DrawTexture(new Rect(x * scale, y * scale, w * scale, h * scale), Texture2D.whiteTexture);
    }
}
