#if UNITY_5_3_OR_NEWER
using System;
using System.Collections.Generic;
using Kvartal.Core.Player.Adapter;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Kvartal.Sound.FootstepPreview
{
    // Deliberately scene-local. No global service, default scene, mixer or build settings changed.
    [DisallowMultipleComponent]
    public sealed class FootstepPreviewPlayer : MonoBehaviour, IPlayerInputSource
    {
        [SerializeField] PlayerAdapter player;
        [SerializeField] PlayerFootsteps steps;
        [SerializeField] AudioSource source;
        [SerializeField] AudioClip[] clips;

        readonly Dictionary<string, AudioClip> byName = new Dictionary<string, AudioClip>(StringComparer.Ordinal);
        IPlayerInputSource previousInput;
        string last = "Пока шагов нет";

        public void Configure(PlayerAdapter adapter, PlayerFootsteps footsteps, AudioSource audio, AudioClip[] bank)
        {
            player = adapter;
            steps = footsteps;
            source = audio;
            clips = bank;
        }

        void OnEnable()
        {
            if (player == null || steps == null || source == null || clips == null) return;
            byName.Clear();
            foreach (var clip in clips)
                if (clip != null) byName[clip.name] = clip;
            previousInput = player.InputSource;
            player.InputSource = this;
            steps.LocalFootstepOutput = Play;
        }

        void OnDisable()
        {
            if (steps != null && steps.LocalFootstepOutput == Play) steps.LocalFootstepOutput = null;
            if (player != null && ReferenceEquals(player.InputSource, this)) player.InputSource = previousInput;
            if (source != null) source.Stop();
        }

        void Play(string key, float db)
        {
            if (!byName.TryGetValue(key, out var clip))
            {
                last = "Нет записи: " + key;
                return;
            }
            // Local first-person sound. Leave space for the short overlap of running steps.
            source.PlayOneShot(clip, FootstepPreviewSamples.Gain(db));
            last = $"{clip.name} ({db:F1} дБ)";
        }

        void OnGUI()
        {
            var width = Mathf.Min(Screen.width - 20f, 480f);
            if (width <= 0f) return;
            GUI.Box(new Rect(10f, 10f, width, 76f),
                "Проверка шагов: трава → металл → гравий\nW/S или ↑/↓: пройти  ·  Shift: бег  ·  Ctrl/C: присед\nПоследний клип: " + last);
        }

        private static bool KeyHeld(KeyCode legacy
#if ENABLE_INPUT_SYSTEM
            , Key modern
#endif
            )
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null) return Keyboard.current[modern].isPressed;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER || !ENABLE_INPUT_SYSTEM
            return Input.GetKey(legacy);
#else
            return false;
#endif
        }

#if ENABLE_INPUT_SYSTEM
        public bool Forward => KeyHeld(KeyCode.W, Key.W) || KeyHeld(KeyCode.UpArrow, Key.UpArrow);
        public bool Back => KeyHeld(KeyCode.S, Key.S) || KeyHeld(KeyCode.DownArrow, Key.DownArrow);
        public bool Run => KeyHeld(KeyCode.LeftShift, Key.LeftShift) || KeyHeld(KeyCode.RightShift, Key.RightShift);
        public bool Crouch => KeyHeld(KeyCode.LeftControl, Key.LeftCtrl) || KeyHeld(KeyCode.C, Key.C);
#else
        public bool Forward => KeyHeld(KeyCode.W) || KeyHeld(KeyCode.UpArrow);
        public bool Back => KeyHeld(KeyCode.S) || KeyHeld(KeyCode.DownArrow);
        public bool Run => KeyHeld(KeyCode.LeftShift) || KeyHeld(KeyCode.RightShift);
        public bool Crouch => KeyHeld(KeyCode.LeftControl) || KeyHeld(KeyCode.C);
#endif
        public bool Left => false;
        public bool Right => false;
        public bool Jump => false;
        public bool Aim => false;
        public bool ToggleProneDown => false;
        public bool LookLeft => false;
        public bool LookRight => false;
        public bool LookUp => false;
        public bool LookDown => false;
        public void MouseDelta(out float x, out float y) => x = y = 0;
    }
}
#endif
