#if UNITY_5_3_OR_NEWER
using System;
using Kvartal.Contracts;
using UnityEngine;
using CoreVector2 = System.Numerics.Vector2;

namespace Kvartal.Core.Player.Adapter
{
    /// <summary>
    /// Unity player movement, stances, stepping, climbing, look and camera over Kvartal.Core.Player logic.
    /// Requires a CharacterController and a child head (eyes) containing a Camera.
    /// For slow motion, set Time.timeScale and Time.fixedDeltaTime together (SetTimeScale) to match Godot physics steps.
    /// Checked against stubs (unity/Stubs~/AdapterCheck). Unverified in Unity Editor and on Windows.
    /// </summary>
    public sealed class PlayerAdapter : MonoBehaviour
    {
        const float BaseMouseLookMultiplier = 1.5f;

        public CharacterController controller;
        public Transform head;
        public Camera cam;
        [Tooltip("Horizontal field of view (Settings.fov). At 16:9, 94° horizontal is about 62° vertical.")]
        public float horizontalFov = 94f;
        [Tooltip("Settings.sensitivity")]
        public float sensitivity = 1f;
        public bool invertY;
        [Tooltip("Settings.bob controls camera bob while walking.")]
        public bool bob = true;
        [Tooltip("Settings.shake controls camera shake when taking damage.")]
        public bool shake = true;
        public bool controlsEnabled = true;

        public PlayerLocomotion Locomotion { get; } = new PlayerLocomotion();
        public PlayerView View { get; } = new PlayerView();
        public IPlayerInputSource InputSource { get; set; } = new LegacyPlayerInput();
        public UnityPlayerWorld World { get; private set; }

        /// <summary>Weapon camera recoil (view_kick in radians, x pitch, y roll). Defaults to none.</summary>
        public Func<CoreVector2> WeaponKick { get; set; }

        /// <summary>Sound events for this tick (step, landing, rung). The audio system chooses clips.</summary>
        public event Action<bool> Footstep;
        public event Action Landed;
        public event Action Rung;

        private void Awake()
        {
            if (controller == null) controller = GetComponent<CharacterController>();
            World = new UnityPlayerWorld(controller, CollisionLayers.ToUnityMask(LayerMasks.PlayerMove));
            Locomotion.StepProbe = World;
            Locomotion.Ladders = World;
        }

        /// <summary>Like Godot Engine.time_scale, slow game time while physics stays at 60 Hz in real time.</summary>
        public static void SetTimeScale(float scale)
        {
            Time.timeScale = scale;
            Time.fixedDeltaTime = scale / 60f;
        }

        /// <summary>reset_to sets feet and view, clears velocity and leaves the ladder.</summary>
        public void ResetTo(Vector3 feetUnity, double yaw, double pitch)
        {
            controller.enabled = false;
            transform.position = feetUnity;
            controller.enabled = true;
            Physics.SyncTransforms();
            View.ResetLook(yaw, pitch);
            Locomotion.ResetMotion();
            World.SetGrounded(false);
        }

        /// <summary>block_held_jump prevents a Space press that skipped a cutscene from triggering a jump.</summary>
        public void BlockHeldJump() => Locomotion.BlockHeldJump(InputSource.Jump);

        private void Update()
        {
            if (controlsEnabled)
            {
                InputSource.MouseDelta(out float mx, out float my);
                if (mx != 0f || my != 0f)
                {
                    float scale = BaseMouseLookMultiplier * sensitivity;
                    View.MouseLook(new CoreVector2(mx, my), new CoreVector2(scale, invertY ? -scale : scale));
                }
            }
            ApplyCamera(Time.unscaledDeltaTime, Time.deltaTime);
        }

        private void FixedUpdate()
        {
            double game = Time.fixedDeltaTime;
            double real = game / Math.Max(Time.timeScale, 0.001f);
            View.Tick(real, controlsEnabled, InputSource.Aim, InputSource.LookLeft, InputSource.LookRight, InputSource.LookUp, InputSource.LookDown);
            var move = new CoreVector2((InputSource.Right ? 1f : 0f) - (InputSource.Left ? 1f : 0f), (InputSource.Back ? 1f : 0f) - (InputSource.Forward ? 1f : 0f));
            var input = new PlayerInput(move, View.Yaw, controlsEnabled, InputSource.Crouch, InputSource.Run, InputSource.Aim, runCap: RunCap,
                jumpHeld: InputSource.Jump, toggleProne: InputSource.ToggleProneDown, forwardHeld: InputSource.Forward, backHeld: InputSource.Back);
            Locomotion.Tick(input, game, real, World);
            if (Locomotion.FootstepDue) Footstep?.Invoke(Locomotion.FootstepRunning);
            if (Locomotion.LandedHard) Landed?.Invoke();
            if (Locomotion.RungDue) Rung?.Invoke();
        }

        /// <summary>run_cap allows normal running at 1 and disables it at 0 (school scene).</summary>
        public float RunCap { get; set; } = 1f;

        private void ApplyCamera(double realDelta, double processDelta)
        {
            Locomotion.Process(processDelta);
            CoreVector2 kick = WeaponKick != null ? WeaponKick() : CoreVector2.Zero;
            System.Numerics.Vector3 rot = View.CameraRotation(realDelta, shake, kick);
            head.localPosition = new Vector3(0f, (float)Locomotion.EyeHeight(bob), 0f);
            // Godot rotates the head about +Y (yaw) and camera about X (pitch) and Z (roll). Reflecting Z reverses yaw and pitch.
            head.localRotation = Quaternion.Euler(0f, (float)(-View.Yaw * Mathf.Rad2Deg), 0f);
            cam.transform.localRotation = Quaternion.Euler(-rot.X * Mathf.Rad2Deg, 0f, rot.Z * Mathf.Rad2Deg);
            cam.fieldOfView = (float)View.VerticalFov(horizontalFov, cam.aspect);
        }
    }
}
#endif
