using Kvartal.Core.Player.Adapter;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Kvartal.School.FirePreview
{
    public sealed class FireRoomPreview : MonoBehaviour
    {
        public const float WindowBreakTime = 6f;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        public ParticleSystem floor;
        public ParticleSystem wall;
        public ParticleSystem ceiling;
        public ParticleSystem window;
        public ParticleSystem smoke;
        public ParticleSystem fragments;
        public Renderer[] scorchSurfaces;
        public GameObject pane;
        public Light fireLight;
        public PlayerAdapter player;
        public string buildRevision = "local";

        MaterialPropertyBlock scorch;
        Vector3 spawn;
        float elapsed;

        void Start()
        {
            spawn = player.transform.position;
#if ENABLE_INPUT_SYSTEM
            player.InputSource = new PreviewInput();
#endif
            Restart();
            SetCursor(true);
            FireRoomPlayerCheck.TryStart(this, spawn);
        }

        void Update()
        {
#if ENABLE_INPUT_SYSTEM
            var keyboard = Keyboard.current;
            bool restart = keyboard?.rKey.wasPressedThisFrame == true;
            bool release = keyboard?.escapeKey.wasPressedThisFrame == true;
            bool capture = Mouse.current?.leftButton.wasPressedThisFrame == true;
#else
            bool restart = Input.GetKeyDown(KeyCode.R);
            bool release = Input.GetKeyDown(KeyCode.Escape);
            bool capture = Input.GetMouseButtonDown(0);
#endif
            if (restart) Restart();
            if (release) SetCursor(false);
            if (capture) SetCursor(true);

            SetElapsed(elapsed + Time.deltaTime);
        }

        void OnDisable()
        {
            if (Application.isPlaying) SetCursor(false);
        }

        void SetCursor(bool locked)
        {
            player.controlsEnabled = locked;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        public void Restart()
        {
            foreach (var particles in GetComponentsInChildren<ParticleSystem>())
                particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);

            SetElapsed(0f);
            if (!Application.isPlaying) return;

            player.ResetTo(spawn, 0, 0);
            floor.Play(false);
            wall.Play(false);
            ceiling.Play(false);
            window.Play(false);
            smoke.Play(false);
        }

        // These are authored visual beats, evaluated the same way when restarting or scrubbing the preview.
        public void SetElapsed(float seconds)
        {
            elapsed = Mathf.Max(0f, seconds);
            float floorStrength = Fade(0f, 2f) * (1f - .65f * Fade(4f, 10f));
            float wallStrength = Fade(1.4f, 5.8f);
            float ceilingStrength = Fade(2.7f, 6.2f);
            float windowStrength = Fade(WindowBreakTime, 9.5f);

            SetRate(floor, floorStrength * 13f);
            SetRate(wall, wallStrength * 30f);
            SetRate(ceiling, ceilingStrength * 63f);
            SetRate(window, windowStrength * 30f);
            SetRate(smoke, Fade(1f, 7.4f) * 20f);
            float flicker = 1f + .14f * Mathf.Sin(elapsed * 13f) + .08f * Mathf.Sin(elapsed * 23f);
            fireLight.intensity = (floorStrength * 1.1f + wallStrength * 1.4f + ceilingStrength * 2.6f) * flicker;

            bool paneIntact = elapsed < WindowBreakTime;
            if (!paneIntact && pane.activeSelf && Application.isPlaying)
            {
                fragments.Play(false);
                fragments.Emit(18);
            }
            pane.SetActive(paneIntact);

            scorch ??= new MaterialPropertyBlock();
            float soot = Fade(3.5f, 11f);
            var dark = new Color(.090f, .066f, .054f);
            foreach (Renderer surface in scorchSurfaces)
            {
                Color clean = surface.sharedMaterial.GetColor(BaseColor);
                scorch.SetColor(BaseColor, Color.Lerp(clean, dark, soot));
                surface.SetPropertyBlock(scorch);
            }
        }

        float Fade(float from, float to) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, elapsed));

        static void SetRate(ParticleSystem system, float rate)
        {
            var emission = system.emission;
            emission.rateOverTime = rate;
        }

#if ENABLE_INPUT_SYSTEM
        sealed class PreviewInput : IPlayerInputSource
        {
            public bool Forward => Keyboard.current?.wKey.isPressed == true;
            public bool Back => Keyboard.current?.sKey.isPressed == true;
            public bool Left => Keyboard.current?.aKey.isPressed == true;
            public bool Right => Keyboard.current?.dKey.isPressed == true;
            public bool Run => Keyboard.current?.leftShiftKey.isPressed == true;
            public bool Crouch => Keyboard.current?.cKey.isPressed == true;
            public bool Jump => Keyboard.current?.spaceKey.isPressed == true;
            public bool Aim => false;
            public bool ToggleProneDown => false;
            public bool LookLeft => Keyboard.current?.leftArrowKey.isPressed == true;
            public bool LookRight => Keyboard.current?.rightArrowKey.isPressed == true;
            public bool LookUp => Keyboard.current?.upArrowKey.isPressed == true;
            public bool LookDown => Keyboard.current?.downArrowKey.isPressed == true;

            public void MouseDelta(out float x, out float y)
            {
                Vector2 delta = Mouse.current?.delta.ReadValue() ?? Vector2.zero;
                x = delta.x;
                y = -delta.y;
            }
        }
#endif
    }
}
