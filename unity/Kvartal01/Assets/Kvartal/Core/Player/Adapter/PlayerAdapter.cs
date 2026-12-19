#if UNITY_5_3_OR_NEWER
using System;
using Kvartal.Contracts;
using UnityEngine;
using CoreVector2 = System.Numerics.Vector2;

namespace Kvartal.Core.Player.Adapter
{
    /// <summary>
    /// Игрок в Unity: движение, стойки, автоподъём, лестница, обзор и камера поверх чистого ядра Kvartal.Core.Player.
    /// Состав на объекте: CharacterController, дочерний head (глаза), в нём Camera.
    /// Замедление времени: Time.timeScale и Time.fixedDeltaTime ставить вместе (SetTimeScale), иначе шаг не равен Godot.
    /// Не проверено в редакторе Unity и на Windows: сверка идёт на заглушках (unity/Stubs~/AdapterCheck).
    /// </summary>
    public sealed class PlayerAdapter : MonoBehaviour
    {
        const float BaseMouseLookMultiplier = 1.5f;

        public CharacterController controller;
        public Transform head;
        public Camera cam;
        [Tooltip("Горизонтальный FOV настройки (Settings.fov), 94° при 16:9 ≈ 62° вертикальных")]
        public float horizontalFov = 94f;
        [Tooltip("Settings.sensitivity")]
        public float sensitivity = 1f;
        public bool invertY;
        [Tooltip("Settings.bob: покачивание камеры при ходьбе")]
        public bool bob = true;
        [Tooltip("Settings.shake: тряска при уроне")]
        public bool shake = true;
        public bool controlsEnabled = true;

        public PlayerLocomotion Locomotion { get; } = new PlayerLocomotion();
        public PlayerView View { get; } = new PlayerView();
        public IPlayerInputSource InputSource { get; set; } = new LegacyPlayerInput();
        public UnityPlayerWorld World { get; private set; }

        /// <summary>Отдача оружия на камеру (view_kick: x — наклон, y — крен, радианы). По умолчанию нет.</summary>
        public Func<CoreVector2> WeaponKick { get; set; }

        /// <summary>Звуковые события такта (шаг, посадка, перекладина): клип выбирает звуковая подсистема.</summary>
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

        /// <summary>Как Engine.time_scale в Godot: игровое время замедляется, физический шаг остаётся 60 Гц по реальному времени.</summary>
        public static void SetTimeScale(float scale)
        {
            Time.timeScale = scale;
            Time.fixedDeltaTime = scale / 60f;
        }

        /// <summary>reset_to: поставить игрока (ноги) и взгляд, сбросить скорость и лестницу.</summary>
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

        /// <summary>block_held_jump: пробел, которым пропустили катсцену, не должен стать прыжком.</summary>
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

        /// <summary>run_cap: 1 — бег как обычно, 0 — бега нет (сцена школы).</summary>
        public float RunCap { get; set; } = 1f;

        private void ApplyCamera(double realDelta, double processDelta)
        {
            Locomotion.Process(processDelta);
            CoreVector2 kick = WeaponKick != null ? WeaponKick() : CoreVector2.Zero;
            System.Numerics.Vector3 rot = View.CameraRotation(realDelta, shake, kick);
            head.localPosition = new Vector3(0f, (float)Locomotion.EyeHeight(bob), 0f);
            // Godot: поворот головы вокруг +Y на yaw, камера — pitch вокруг X и крен вокруг Z. Отражение Z меняет знак yaw и pitch.
            head.localRotation = Quaternion.Euler(0f, (float)(-View.Yaw * Mathf.Rad2Deg), 0f);
            cam.transform.localRotation = Quaternion.Euler(-rot.X * Mathf.Rad2Deg, 0f, rot.Z * Mathf.Rad2Deg);
            cam.fieldOfView = (float)View.VerticalFov(horizontalFov, cam.aspect);
        }
    }
}
#endif
