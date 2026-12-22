using System;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Kvartal.I13
{
    [DefaultExecutionOrder(100)]
    public sealed partial class DuoPanel : MonoBehaviour
    {
        const int SlidersPerEngine = 3;
        const float MinSpeed = .25f;
        const float MaxSpeed = 1f;

        sealed class Setting
        {
            public string Id;
            public string Label;
            public float Min;
            public float Max;
            public float Value;
        }

        readonly List<Setting> arsa = new List<Setting>(SlidersPerEngine);
        readonly List<Setting> open = new List<Setting>(SlidersPerEngine);
        Camera view;
        Transform arsaHead, openHead;
        Action<string, float> send;
        float speed = MaxSpeed;
        bool bound, paused, panelOpen;

        // The input owner can query a disabled panel before OnDisable runs
        // (and in EditMode the callback need not run at all).
        bool Available => bound && !paused && enabled && gameObject.activeInHierarchy;
        public bool IsOpen => panelOpen && Available;

        public void Bind(Camera view, Transform arsaHead, Transform openHead, Action<string, float> send)
        {
            this.view = view;
            this.arsaHead = arsaHead;
            this.openHead = openHead;
            this.send = send;
            bound = true;
        }

        public void SetSlider(string id, string label, float min, float max, float value)
        {
            var settings = SettingsFor(id);
            if (settings == null) return;

            var existing = FindSetting(settings, id);
            if (string.IsNullOrWhiteSpace(label) || !IsFinite(min) || !IsFinite(max)
                || !IsFinite(value) || min >= max)
            {
                if (existing != null) settings.Remove(existing);
                return;
            }

            if (existing == null)
            {
                if (settings.Count == SlidersPerEngine) return;
                existing = new Setting { Id = id };
                settings.Add(existing);
            }
            existing.Label = label;
            existing.Min = min;
            existing.Max = max;
            existing.Value = Mathf.Clamp(value, min, max);
        }

        public void SetPaused(bool paused)
        {
            this.paused = paused;
            if (paused) panelOpen = false;
        }

        void Awake() => useGUILayout = false;

        void OnDisable() => panelOpen = false;

        void Update()
        {
            bool escape = false, f2 = false;
#if ENABLE_LEGACY_INPUT_MANAGER
            escape = Input.GetKeyDown(KeyCode.Escape);
            f2 = Input.GetKeyDown(KeyCode.F2);
#endif
#if ENABLE_INPUT_SYSTEM
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                escape |= keyboard.escapeKey.wasPressedThisFrame;
                f2 |= keyboard.f2Key.wasPressedThisFrame;
            }
#endif
            HandleKeys(escape, f2);
        }

        void HandleKeys(bool escape, bool f2)
        {
            if (!Available) return;
            if (escape) panelOpen = false;
            else if (f2) panelOpen = !panelOpen;
        }

        void ApplySliderInput(string id, float value)
        {
            if (!IsOpen || !IsFinite(value)) return;
            if (id == "speed")
            {
                value = Mathf.Clamp(value, MinSpeed, MaxSpeed);
                if (speed == value) return;
                speed = value;
            }
            else
            {
                var setting = FindSetting(SettingsFor(id), id);
                if (setting == null) return;
                value = Mathf.Clamp(value, setting.Min, setting.Max);
                if (setting.Value == value) return;
                setting.Value = value;
            }
            send?.Invoke(id, value);
        }

        List<Setting> SettingsFor(string id)
        {
            if (id == null || id.Length <= 5) return null;
            if (id.StartsWith("arsa.", StringComparison.Ordinal)) return arsa;
            if (id.StartsWith("open.", StringComparison.Ordinal)) return open;
            return null;
        }

        static Setting FindSetting(List<Setting> settings, string id)
        {
            if (settings == null) return null;
            foreach (var setting in settings)
                if (setting.Id == id) return setting;
            return null;
        }

        static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
