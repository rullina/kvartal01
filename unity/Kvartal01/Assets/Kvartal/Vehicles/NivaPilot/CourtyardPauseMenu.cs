using System;
using System.IO;
using Kvartal.Core.Controls;
using Kvartal.Core.Controls.UnityAdapters;
using Kvartal.Core.State;
using Kvartal.Core.State.UnityAdapters;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace Kvartal.Vehicles.Pilot
{
    internal sealed class CourtyardPauseMenu
    {
        internal const string ProfileVariable = "KVARTAL_SETTINGS_DIR";
        internal const string FontResource = "KvartalPauseFont";
        const string Master = "Master";
        static readonly Color Ink = new Color(.93f, .95f, .96f);
        static readonly Color PanelColor = new Color(.075f, .1f, .115f);

        readonly Settings settings = new Settings(new UnityAudioMixerAdapter());
        readonly MenuFlow menu;
        readonly Text status;
        readonly TimeScaleGate clock = new TimeScaleGate(new UnityTimeScale());
        bool restarting;
        float cachedAspect, verticalFov;
        int horizontalFov;
        bool dirty, saveFailed, audioWasPaused;
        int resumedFrame = -1;

        readonly bool tavda;

        internal CourtyardPauseMenu(Scene scene, string profileDir, bool inTavda = false)
        {
            tavda = inTavda;
            UnityCorePaths.LoadSettings(settings, profileDir);
            var ui = CreateUi(scene, out status);
            Root = ui.gameObject;
            ui.InGame = true;
            var cursor = new UnityCursor { Captured = true };
            menu = new MenuFlow(new PauseHost(ui, clock, cursor, new ActionState(settings)), settings);
            ui.Bind(null, null, menu);
        }

        internal GameObject Root { get; }
        internal bool Paused => menu.Paused;
        internal bool BlocksInput(int frame) => Paused || frame == resumedFrame;
        internal (double X, double Y) MouseFactor => settings.MouseFactor();

        // The profile stores horizontal degrees (94° is about 62° vertical at 16:9).
        internal float VerticalFov(float aspect)
        {
            if (aspect <= 0f) aspect = 16f / 9f;
            if (cachedAspect != aspect || horizontalFov != settings.Fov)
            {
                cachedAspect = aspect;
                horizontalFov = settings.Fov;
                verticalFov = (float)settings.VerticalFov(aspect);
            }
            return verticalFov;
        }

        internal void Escape()
        {
            if (restarting) return;
            if (Paused)
            {
                Resume();
                return;
            }

            if (!menu.HandleKey(K.Escape, true, false)) return;
            audioWasPaused = AudioListener.pause;
            AudioListener.pause = true;
            saveFailed = false;
            status.text = "";
        }

        void Resume()
        {
            if (restarting || !Paused) return;
            if (!SaveSettings() && !saveFailed)
            {
                saveFailed = true;
                status.text = "Save failed. Press again to continue.";
                return;
            }
            Unpause();
        }

        internal void Restart()
        {
            if (restarting || !Paused) return;
            if (!SaveSettings())
            {
                status.text = "Save failed. Retry or resume without saving.";
                return;
            }

            // Freeze the old player and block duplicate clicks until OnDisable releases the gate.
            var scene = Root.scene;
            restarting = true;
            if (tavda)
            {
                if (TavdaWorld.Restart(scene)) return;
                restarting = false;
                status.text = "Cannot reload Tavda. Resume to continue.";
                return;
            }
            try
            {
                if (!string.IsNullOrEmpty(scene.path))
                {
#if UNITY_EDITOR
                    if (UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                        scene.path, new LoadSceneParameters(LoadSceneMode.Single)) != null) return;
#else
                    if (scene.buildIndex >= 0 &&
                        SceneManager.LoadSceneAsync(scene.buildIndex, LoadSceneMode.Single) != null) return;
#endif
                }
            }
            catch (Exception error)
            {
                Debug.LogWarning("KV-RESTART: " + error.Message);
            }
            restarting = false;
            status.text = "Cannot reload this scene. Resume to continue.";
        }

        internal void Close()
        {
            SaveSettings();
            if (restarting && Paused) clock.SetGameScale(1f);
            if (Paused) Unpause();
        }

        internal void DestroyUi()
        {
            if (Root) UnityEngine.Object.Destroy(Root);
        }

        void Unpause()
        {
            resumedFrame = Time.frameCount;
            menu.Resume();
            AudioListener.pause = audioWasPaused;
        }

        bool SaveSettings()
        {
            if (!dirty) return true;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(settings.ConfigPath));
                if (settings.Save())
                {
                    dirty = false;
                    return true;
                }
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning(error.Message);
            }
            Debug.LogWarning("KV-SETTINGS: failed to write " + settings.ConfigPath);
            return false;
        }

        UnityMenuUiBehaviour CreateUi(Scene scene, out Text feedback)
        {
            var root = new GameObject("Courtyard pause", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(Image), typeof(UnityMenuUiBehaviour));
            root.SetActive(false);
            // Keep the Screen Space Overlay at the gameplay scene root.
            if (root.scene != scene) SceneManager.MoveGameObjectToScene(root, scene);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(960f, 540f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            root.GetComponent<Image>().color = new Color(0f, 0f, 0f, .66f);
            if (EventSystem.current == null)
            {
                var events = new GameObject("Menu input");
                events.transform.SetParent(root.transform, false);
                events.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
                events.AddComponent<InputSystemUIInputModule>();
#else
                events.AddComponent<StandaloneInputModule>();
#endif
            }

            var panel = new GameObject("Panel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(root.transform, false);
            var panelRect = panel.GetComponent<RectTransform>();
            panelRect.anchorMin = panelRect.anchorMax = new Vector2(.5f, .5f);
            panelRect.anchoredPosition = Vector2.zero;
            panelRect.sizeDelta = new Vector2(460f, 390f);
            panel.GetComponent<Image>().color = PanelColor;
            var font = Resources.Load<Font>(FontResource) ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Label(panel.transform, font, "Paused", 32f, 26, TextAnchor.MiddleCenter);

            AddSlider(panel.transform, font, "Mouse sensitivity", 78f, .1f, 4f, settings.Sensitivity,
                "0.00", "×", value => settings.Sensitivity = Math.Round(value, 2));
            AddSlider(panel.transform, font, "Master volume", 142f, 0f, 100f, settings.Volume(Master),
                "0.#", "%", value => settings.SetVolume(Master, Math.Round(value, 1)));

            AddSlider(panel.transform, font, "Field of view", 206f, 70f, 110f, settings.Fov,
                "0", "°", value => settings.Fov = (int)value, true);

            AddButton("Resume", 280f, Resume);
            AddButton(tavda ? "Restart Tavda" : "Restart courtyard", 328f, Restart);
            feedback = Label(panel.transform, font, "", 366f, 14, TextAnchor.MiddleCenter);
            feedback.color = new Color(1f, .74f, .49f);

            var ui = root.GetComponent<UnityMenuUiBehaviour>();
            ui.pauseRoot = root;
            return ui;

            void AddButton(string title, float y, UnityEngine.Events.UnityAction action)
            {
                var button = DefaultControls.CreateButton(new DefaultControls.Resources());
                button.name = title;
                button.transform.SetParent(panel.transform, false);
                Place((RectTransform)button.transform, y, 396f, 40f);
                var caption = button.GetComponentInChildren<Text>();
                caption.font = font;
                caption.fontSize = 18;
                caption.text = title;
                button.GetComponent<Button>().onClick.AddListener(action);
            }
        }

        void AddSlider(Transform panel, Font font, string title, float y, float min, float max,
            double initial, string format, string unit, Action<float> apply, bool wholeNumbers = false)
        {
            var caption = Label(panel, font, title, y, 18, TextAnchor.MiddleLeft);
            var control = DefaultControls.CreateSlider(new DefaultControls.Resources());
            control.name = title;
            control.transform.SetParent(panel, false);
            Place((RectTransform)control.transform, y + 26f, 396f, 24f);
            // The whole rectangle accepts clicks, including margins above and below the track.
            control.AddComponent<Image>().color = PanelColor;
            var slider = control.GetComponent<Slider>();
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = wholeNumbers;
            slider.SetValueWithoutNotify((float)initial);
            LabelValue((float)initial);
            slider.fillRect.GetComponent<Image>().color = new Color(.40f, .75f, .71f);
            slider.onValueChanged.AddListener(value =>
            {
                if (restarting) return;
                apply(value);
                LabelValue(value);
                dirty = true;
            });

            void LabelValue(float value) => caption.text = title + "   " + value.ToString(format) + unit;
        }

        static Text Label(Transform parent, Font font, string title, float y, int size, TextAnchor alignment)
        {
            var go = new GameObject(title, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            Place((RectTransform)go.transform, y, 396f, 32f);
            var text = go.GetComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.alignment = alignment;
            text.color = Ink;
            text.text = title;
            text.raycastTarget = false;
            return text;
        }

        static void Place(RectTransform rect, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -y);
            rect.sizeDelta = new Vector2(width, height);
        }
    }
}
