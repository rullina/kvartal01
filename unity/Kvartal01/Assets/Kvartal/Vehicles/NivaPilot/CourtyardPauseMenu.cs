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
        const string Master = "Master";
        static readonly Color Ink = new Color(.93f, .95f, .96f);
        static readonly Color PanelColor = new Color(.075f, .1f, .115f);

        readonly Settings settings = new Settings(new UnityAudioMixerAdapter());
        readonly MenuFlow menu;
        readonly Text status;
        readonly Font systemFont;
        bool dirty, saveFailed, audioWasPaused;
        int resumedFrame = -1;

        internal CourtyardPauseMenu(Scene scene, string profileDir)
        {
            UnityCorePaths.LoadSettings(settings, profileDir);
            systemFont = CreateSystemFont();
            var ui = CreateUi(scene, out status);
            Root = ui.gameObject;
            ui.InGame = true;
            menu = new MenuFlow(new PauseHost(ui, new TimeScaleGate(new UnityTimeScale()),
                new UnityCursor(), new ActionState(settings)), settings);
            ui.Bind(null, null, menu);
        }

        internal GameObject Root { get; }
        internal bool Paused => menu.Paused;
        internal bool BlocksInput(int frame) => Paused || frame == resumedFrame;
        internal (double X, double Y) MouseFactor => settings.MouseFactor();

        internal void Escape()
        {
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
            if (!SaveSettings() && !saveFailed)
            {
                saveFailed = true;
                status.text = "Ошибка записи. Повторите нажатие, чтобы продолжить.";
                return;
            }
            Unpause();
        }

        internal void Close()
        {
            SaveSettings();
            if (Paused) Unpause();
        }

        internal void DestroyUi()
        {
            if (Root) UnityEngine.Object.Destroy(Root);
            if (systemFont) UnityEngine.Object.Destroy(systemFont);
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
            Debug.LogWarning("KV-SETTINGS: не удалось записать " + settings.ConfigPath);
            return false;
        }

        UnityMenuUiBehaviour CreateUi(Scene scene, out Text feedback)
        {
            var root = new GameObject("Пауза двора", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(Image), typeof(UnityMenuUiBehaviour));
            root.SetActive(false);
            // Screen Space Overlay живёт в корне игровой сцены.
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
                var events = new GameObject("Ввод меню");
                events.transform.SetParent(root.transform, false);
                events.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
                events.AddComponent<InputSystemUIInputModule>();
#else
                events.AddComponent<StandaloneInputModule>();
#endif
            }

            var panel = new GameObject("Панель", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(root.transform, false);
            var panelRect = panel.GetComponent<RectTransform>();
            panelRect.anchorMin = panelRect.anchorMax = new Vector2(.5f, .5f);
            panelRect.anchoredPosition = Vector2.zero;
            panelRect.sizeDelta = new Vector2(460f, 278f);
            panel.GetComponent<Image>().color = PanelColor;
            var font = systemFont ? systemFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Label(panel.transform, font, "Пауза", 32f, 26, TextAnchor.MiddleCenter);

            AddSlider(panel.transform, font, "Чувствительность мыши", 78f, .1f, 4f, settings.Sensitivity,
                "0.00", "×", value => settings.Sensitivity = Math.Round(value, 2));
            AddSlider(panel.transform, font, "Общая громкость", 142f, 0f, 100f, settings.Volume(Master),
                "0.#", "%", value => settings.SetVolume(Master, Math.Round(value, 1)));

            var button = DefaultControls.CreateButton(new DefaultControls.Resources());
            button.name = "Продолжить";
            button.transform.SetParent(panel.transform, false);
            Place((RectTransform)button.transform, 216f, 396f, 40f);
            var caption = button.GetComponentInChildren<Text>();
            caption.font = font;
            caption.fontSize = 18;
            caption.text = "Продолжить";
            button.GetComponent<Button>().onClick.AddListener(Resume);
            feedback = Label(panel.transform, font, "", 254f, 14, TextAnchor.MiddleCenter);
            feedback.color = new Color(1f, .74f, .49f);

            var ui = root.GetComponent<UnityMenuUiBehaviour>();
            ui.pauseRoot = root;
            return ui;
        }

        void AddSlider(Transform panel, Font font, string title, float y, float min, float max,
            double initial, string format, string unit, Action<float> apply)
        {
            var caption = Label(panel, font, title, y, 18, TextAnchor.MiddleLeft);
            var control = DefaultControls.CreateSlider(new DefaultControls.Resources());
            control.name = title;
            control.transform.SetParent(panel, false);
            Place((RectTransform)control.transform, y + 26f, 396f, 24f);
            // Весь прямоугольник принимает клик, включая поля над дорожкой и под ней.
            control.AddComponent<Image>().color = PanelColor;
            var slider = control.GetComponent<Slider>();
            slider.minValue = min;
            slider.maxValue = max;
            slider.SetValueWithoutNotify((float)initial);
            LabelValue((float)initial);
            slider.fillRect.GetComponent<Image>().color = new Color(.40f, .75f, .71f);
            slider.onValueChanged.AddListener(value =>
            {
                apply(value);
                LabelValue(value);
                dirty = true;
            });

            void LabelValue(float value) => caption.text = title + "   " + value.ToString(format) + unit;
        }

        static Font CreateSystemFont()
        {
            string[] installed = Font.GetOSInstalledFontNames();
            foreach (string family in new[] { "Segoe UI", "Arial", "Liberation Sans", "DejaVu Sans" })
            {
                if (Array.Exists(installed, name => string.Equals(name, family, StringComparison.OrdinalIgnoreCase)))
                    return Font.CreateDynamicFontFromOSFont(family, 18);
            }
            return null;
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
