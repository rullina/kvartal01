using Kvartal.Core.Player.Adapter;
using Kvartal.SandboxPhysics;
using Kvartal.Weapons.Sandbox;
using UnityEngine;

namespace Kvartal.Sandbox
{
    [DefaultExecutionOrder(-100)]
    public sealed class SandboxSession : MonoBehaviour
    {
        [SerializeField] PlayerAdapter player;
        [SerializeField] UnityEngine.InputSystem.InputActionAsset actions;
        [SerializeField] Transform courtyard;
        [SerializeField] SandboxInertTarget target;

        SandboxShooting pistol;
        SandboxInput input;
        Vector3 spawn;
        bool paused;
        bool checking;
        SandboxStanceProbe stanceProbe;
        float previousStep;
        float hintUntil;

        void Awake()
        {
            previousStep = Time.fixedDeltaTime;
            PlayerAdapter.SetTimeScale(1f);
            spawn = player.transform.position;
            input = new SandboxInput(actions);
            player.InputSource = input;
            pistol = player.cam.GetComponentInChildren<SandboxShooting>();
            SetPaused(false);
            hintUntil = Time.time + 8;
        }

        void Start()
        {
            checking = !Application.isEditor &&
                System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-kvSandboxCheck") >= 0;
            if (!Application.isEditor && !checking &&
                System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-kvStanceTrace") >= 0)
                stanceProbe = new SandboxStanceProbe();
            if (checking)
                StartCoroutine(SandboxCheck.Run(this, player, input, pistol, target,
                    courtyard.GetComponentInChildren<SandboxWindow>()));
        }

        void Update()
        {
            if (checking) return;
            if (input.Restart || player.transform.position.y < -3f)
                Restart();
            else if (input.Pause)
                SetPaused(!paused);
            else if (!paused)
                input.Sample();
        }

        // LateUpdate samples the rendered camera after PlayerAdapter.Update applies eye height.
        void LateUpdate()
        {
            if (stanceProbe == null || paused) return;
            float feet = player.transform.position.y;
            float eye = player.cam.transform.position.y - feet;
            float capsule = player.controller.height;
            var marker = stanceProbe.Observe(input.Crouch, player.World.IsGrounded, feet, eye, capsule);
            if (marker != null)
                Debug.Log(System.FormattableString.Invariant(
                    $"KV-STANCE {marker} feet={feet:F3} eye={eye:F3} capsule={capsule:F3}"));
        }

        void FixedUpdate() => input.Tick(player.World.IsGrounded);

        internal void Restart()
        {
            SetPaused(false);
            player.Locomotion.ProneWanted = false;
            player.ResetTo(spawn, 0, 0);
            SandboxPhysicsReset.ResetUnder(courtyard);
            target.ResetHits();
            // The prefab clears flying bullets and unbinds recoil on disable.
            // Re-enabling creates a fresh magazine and exactly one simulator.
            pistol.enabled = false;
            pistol.enabled = true;
        }

        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            var body = hit.rigidbody;
            if (!body || body.isKinematic || hit.normal.y > 0.5f ||
                !body.TryGetComponent<SandboxPhysicsProp>(out _)) return;
            Vector3 direction = Vector3.ProjectOnPlane(hit.moveDirection, Vector3.up);
            body.AddForceAtPosition(direction * 35f, hit.point, ForceMode.Force);
        }

        internal void SetPaused(bool value)
        {
            input.Clear();
            paused = value;
            player.controlsEnabled = !value;
            Time.timeScale = value ? 0f : 1f;
            Cursor.lockState = value ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = value;
            pistol.showHud = !value;
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused && !checking && input != null) SetPaused(true);
        }

        void OnGUI()
        {
            const string movement = "WASD — движение    Shift — бег    Пробел — прыжок";
            const string stance = "Левый Ctrl или C — удерживать для приседа";
            const string shooting = "ЛКМ — выстрел    R — перезарядка    B — сброс";
            float width = Mathf.Min(420, Screen.width - 24);
            float x = (Screen.width - width) / 2f;
            if (paused)
                GUI.Box(new Rect(x, (Screen.height - 140) / 2f, width, 140),
                    "Пауза\n\n" + movement + "\n" + stance + "\n" + shooting + "\n\nEsc — продолжить");
            else if (Time.time < hintUntil)
                GUI.Box(new Rect(x, 54, width, 80), movement + "\n" + stance + "\n" + shooting + "\nEsc — пауза");
        }

        void OnDestroy()
        {
            input?.Disable();
            Time.timeScale = 1f;
            Time.fixedDeltaTime = previousStep;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }
}
