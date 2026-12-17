using Kvartal.Core.Player.Adapter;
using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Kvartal.Sandbox
{
    [DefaultExecutionOrder(-100)]
    public sealed class SandboxSession : MonoBehaviour
    {
        [SerializeField] PlayerAdapter player;
        [SerializeField] UnityEngine.InputSystem.InputActionAsset actions;

        bool paused;
        bool restarting;
        float previousStep;
#if ENABLE_INPUT_SYSTEM
        SandboxInput input;
#endif

        void Awake()
        {
            previousStep = Time.fixedDeltaTime;
            PlayerAdapter.SetTimeScale(1f);
#if ENABLE_INPUT_SYSTEM
            input = new SandboxInput(actions.FindActionMap("Player", true));
            player.InputSource = input;
#endif
            SetPaused(false);
        }

        void Update()
        {
#if ENABLE_INPUT_SYSTEM
            bool restart = input.Checkpoint.WasPressedThisFrame();
            bool pause = input.Pause.WasPressedThisFrame();
#else
            bool restart = Input.GetKeyDown(KeyCode.B);
            bool pause = Input.GetKeyDown(KeyCode.Escape);
#endif
            if (restarting) return;
            if (restart || player.transform.position.y < -3f)
            {
                restarting = true;
                SceneManager.LoadScene(gameObject.scene.buildIndex);
            }
            else if (pause) SetPaused(!paused);
        }

        void SetPaused(bool value)
        {
            paused = value;
            player.controlsEnabled = !value;
            Time.timeScale = value ? 0f : 1f;
            Cursor.lockState = value ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = value;
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused) SetPaused(true);
        }

        void OnGUI()
        {
            if (paused)
            {
                GUI.Box(new Rect((Screen.width - 320) / 2f, (Screen.height - 68) / 2f, 320, 68),
                    "Пауза\nEsc — продолжить     B — начать заново");
                return;
            }

            GUI.Box(new Rect(12, Screen.height - 42, 470, 30),
                "WASD — движение    Shift — бег    Пробел — прыжок    Esc / B");
        }

        void OnDestroy()
        {
#if ENABLE_INPUT_SYSTEM
            input?.Disable();
#endif
            Time.timeScale = 1f;
            Time.fixedDeltaTime = previousStep;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }
}
