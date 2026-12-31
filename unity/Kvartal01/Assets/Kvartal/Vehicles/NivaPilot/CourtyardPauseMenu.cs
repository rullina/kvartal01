using ReplayWindow = Kvartal.Contracts.ReplayWindow;
using System;
using System.Collections.Generic;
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
        GameObject mainPanel, restartPanel;
        Text question, restartStatus;
        Button cancelRestart;
        Text Feedback => restartPanel.activeSelf ? restartStatus : status;
        readonly TimeScaleGate clock = new TimeScaleGate(new UnityTimeScale());
        CourtyardMenuActions actions = new CourtyardMenuActions();
        readonly List<Selectable> controls = new List<Selectable>();
        Button resume, restart, save, load, evening, cutscenes, stains, quit;
        Text shortcuts, combat;
        bool restarting, confirmingQuit, confirmingSaveQuit;
        Button slot, latest, saveQuit;

        internal void Bind(CourtyardMenuActions value)
        {
            actions = value ?? new CourtyardMenuActions();
            if (Paused && Root && !restartPanel.activeSelf) Refresh();
        }
        float cachedAspect, verticalFov;
        int horizontalFov;
        bool dirty, saveFailed, audioWasPaused;
        int resumedFrame = -1;

        sealed class ReplayCursor : ICursor
        {
            public bool Captured { get; set; } = true;
        }

        readonly bool tavda;

        internal CourtyardPauseMenu(Scene scene, string profileDir, bool inTavda = false)
        {
            tavda = inTavda;
            UnityCorePaths.LoadSettings(settings, profileDir);
            var ui = CreateUi(scene, out status);
            Root = ui.gameObject;
            ui.InGame = true;
            ICursor cursor = ReplayWindow.Virtual ? new ReplayCursor() : new UnityCursor { Captured = true };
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

            Open(false);
        }

        internal bool RequestRestart(int frame)
        {
            if (restarting || BlocksInput(frame) || !actions.CanPromptRestart) return false;
            return Open(true);
        }

        bool Open(bool prompt)
        {
            mainPanel.SetActive(!prompt);
            restartPanel.SetActive(prompt);
            if (!menu.HandleKey(K.Escape, true, false)) return false;
            audioWasPaused = AudioListener.pause;
            AudioListener.pause = true;
            saveFailed = false;
            confirmingQuit = confirmingSaveQuit = false;
            Feedback.text = OneMapText.Ui("");
            if (prompt)
                question.text = OneMapText.Ui(actions.ReplayFromStart?.Invoke() == true
                    ? "Replay the completed mission from the start?"
                    : "Restart from the current checkpoint?");
            else
            {
#if KVARTAL_ONE_MAP
                actions.ConfigurePhysics?.Invoke((RectTransform)mainPanel.transform);
#endif
                Refresh();
            }
            if (EventSystem.current)
                EventSystem.current.SetSelectedGameObject((prompt ? cancelRestart : resume).gameObject);
            return true;
        }

        // The input module can clear selection on activation or a click outside the panel.
        // Restore a safe keyboard target without displacing a deliberate Confirm selection.
        internal void KeepRestartSelection()
        {
            if (!Paused || restarting || !restartPanel.activeInHierarchy || !EventSystem.current) return;
            var selected = EventSystem.current.currentSelectedGameObject;
            if (!selected || !selected.activeInHierarchy || !selected.transform.IsChildOf(restartPanel.transform))
                FocusCancel();
        }

        internal void FocusCancel()
        {
            if (Paused && !restarting && restartPanel.activeInHierarchy && EventSystem.current)
                EventSystem.current.SetSelectedGameObject(cancelRestart.gameObject);
        }

        void ConfirmRestart()
        {
            // Never fall back to a fresh scene if the checkpoint or its owner has gone away.
            Restore(actions.TryConfirmedRestart, "Restart unavailable. Retry or cancel.");
        }

        void Resume()
        {
            if (restarting || !Paused) return;
#if KVARTAL_ONE_MAP
            if (!restartPanel.activeSelf && actions.SavePhysics?.Invoke()==false) return;
#endif
            // A B prompt edits no settings. Cancel must work even if an earlier profile write failed.
            if (!restartPanel.activeSelf && !SaveSettings() && !saveFailed)
            {
                saveFailed = true;
                Feedback.text = OneMapText.Ui("Save failed. Press again to continue.");
                return;
            }
            Unpause();
        }

        internal void Restart()
        {
            if (restarting || !Paused) return;
            if (!SaveSettings())
            {
                Feedback.text = OneMapText.Ui("Save failed. Retry or resume without saving.");
                return;
            }

            if (actions.Restart != null)
            {
                Restore(actions.Restart, "Restart failed. Try again or resume.");
                return;
            }

            // Freeze the old player and block duplicate clicks until OnDisable releases the gate.
            var scene = Root.scene;
            restarting = true;
            if (tavda)
            {
                if (TavdaWorld.Restart(scene)) return;
                restarting = false;
                Feedback.text = OneMapText.Ui("Cannot reload Tavda. Resume to continue.");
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
            Feedback.text = OneMapText.Ui("Cannot reload this scene. Resume to continue.");
        }

        void Restore(Func<bool> restore, string failure)
        {
            if (!SaveSettings())
            {
                Feedback.text = OneMapText.Ui("Settings could not be saved. Retry or resume.");
                return;
            }
            bool accepted = CourtyardMenuActions.BeginReload(ref restarting, restore);
            if (Root && Paused) Feedback.text = OneMapText.Ui(accepted ? "Loading..." : failure);
        }

        void SaveAndQuit()
        {
            if (!confirmingSaveQuit)
            {
                confirmingSaveQuit = true;
                Feedback.text = OneMapText.Ui($"Select again to save in slot {actions.SelectedSlot} and exit.");
                return;
            }
            confirmingSaveQuit = false;
            if (!SaveSettings() || !actions.SaveManual(actions.SelectedSlot))
            {
                Feedback.text = OneMapText.Ui("Save failed. Still paused. Retry or resume.");
                return;
            }
            Application.Quit();
        }

        void Quit()
        {
            if (!confirmingQuit)
            {
                confirmingQuit = true;
                Feedback.text = OneMapText.Ui("Select Quit again to exit. Unsaved progress will be lost.");
                return;
            }
            if (!SaveSettings())
            {
                Feedback.text = OneMapText.Ui("Settings could not be saved. Retry or resume.");
                return;
            }
            Application.Quit();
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
            mainPanel = panel;
            var parent = (RectTransform)panel.transform;
            parent.SetParent(root.transform, false);
#if KVARTAL_ONE_MAP
            parent.sizeDelta=new Vector2(718,504);
            parent.anchoredPosition=new Vector2(-108,0);
#else
            parent.sizeDelta=new Vector2(912,504);
#endif
            panel.GetComponent<Image>().color = PanelColor;
            var font = Resources.Load<Font>(FontResource) ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

#if KVARTAL_ONE_MAP
            const float session=-229, options=session;
            Label("Игра",session,30,216,34,23).color=Accent;
            resume=AddButton("Resume",session,70,Resume);
            restart=AddButton("Restart Tavda",session,111,Restart);
            quit=AddButton("Quit",session,152,Quit);
            latest=AddButton("Continue latest",session,111,()=>{});
            slot=AddButton("Change slot",session,111,()=>{});
            save=AddButton("Save game",session,111,()=>{});
            load=AddButton("Load game",session,111,()=>{});
            saveQuit=AddButton("Save and quit",session,111,()=>{});
            foreach(var unused in new[]{latest,slot,save,load,saveQuit}) unused.gameObject.SetActive(false);
            AddSlider("Mouse sensitivity",198,.1f,4f,settings.Sensitivity,"0.00","×",value=>settings.Sensitivity=Math.Round(value,2));
            AddSlider("Master volume",251,0,100,settings.Volume(Master),"0.#","%",value=>settings.SetVolume(Master,Math.Round(value,1)));
            AddSlider("Field of view",304,70,110,settings.Fov,"0"," deg",value=>settings.Fov=(int)value,true);
            evening=AddButton("Lighting",session,373,()=>Changed(CourtyardMenuActions.Toggle(actions.IsEvening,actions.SetEvening)));
            stains=AddButton("Blood stains",session,414,()=>Changed(actions.CycleStains()));
            cutscenes=AddButton("Cutscenes",session,414,()=>{});
            cutscenes.gameObject.SetActive(false);
            feedback=Label("",session,465,236,58,13,TextAnchor.MiddleCenter);
            feedback.color=new Color(1,.82f,.55f);
#else
            Label("Paused", -308, 34, 236, 44, 27);
            Label("Up / Down   Navigate      Left / Right   Adjust      Enter   Select      Esc   Resume",
                103, 35, 646, 32, 15, TextAnchor.MiddleRight);
            Divider(66);
            const float session = -308, options = -42, guide = 244;
            Heading("SESSION", session, 93);
            Heading("SETTINGS", options, 93);
            Heading("CONTROLS", guide, 93);

            resume = AddButton("Resume", session, 130, Resume);
            restart = AddButton(tavda ? "Restart Tavda" : "Restart courtyard", session, 171, Restart);
            latest = AddButton("Continue latest", session, 212, () =>
                Restore(actions.ContinueLatest, "Cannot continue. Select another slot."));
            slot = AddButton("Change slot", session, 253, () =>
            {
                actions.SelectedSlot = (actions.SelectedSlot + 1) % 4;
                Feedback.text = OneMapText.Ui("Select again to cycle through the three manual slots and autosave.");
            });
            save = AddButton("Save game", session, 294, () =>
                Feedback.text = OneMapText.Ui((actions.HasSlots ? actions.SaveManual(actions.SelectedSlot) : actions.TrySave())
                    ? "Checkpoint saved." : "Save failed. Retry or resume."));
            load = AddButton("Load game", session, 335, () =>
                Restore(() => actions.HasSlots ? actions.LoadSelected(actions.SelectedSlot) : actions.TryLoad(),
                    "Cannot load this save. Your game is still paused."));
            saveQuit = AddButton("Save and quit", session, 376, SaveAndQuit);
#if KVARTAL_ONE_MAP
            save.gameObject.SetActive(false);
            load.gameObject.SetActive(false);
            quit = AddButton("Quit", session, 212, Quit);
            Label("M   Карта Тавды\nF2   Школьный полигон\nF11   К воротам школы", session, 296, 221, 102, 15, TextAnchor.MiddleLeft);
#else
            quit = AddButton("Quit", session, 417, Quit);
#endif

            AddSlider("Mouse sensitivity", 125, .1f, 4f, settings.Sensitivity,
                "0.00", "×", value => settings.Sensitivity = Math.Round(value, 2));
            AddSlider("Master volume", 177, 0f, 100f, settings.Volume(Master),
                "0.#", "%", value => settings.SetVolume(Master, Math.Round(value, 1)));
            AddSlider("Field of view", 229, 70f, 110f, settings.Fov,
                "0", " deg", value => settings.Fov = (int)value, true);

            evening = AddButton("Lighting", options, 296, () =>
                Changed(CourtyardMenuActions.Toggle(actions.IsEvening, actions.SetEvening)));
            cutscenes = AddButton("Cutscenes", options, 341, () =>
                Changed(CourtyardMenuActions.Toggle(actions.CutscenesEnabled, actions.SetCutscenesEnabled)));
#if KVARTAL_ONE_MAP
            cutscenes.gameObject.SetActive(false);
            stains = AddButton("Blood stains", options, 341, () => Changed(actions.CycleStains()));
#else
            stains = AddButton("Blood stains", options, 386, () => Changed(actions.CycleStains()));
#endif

            Label("WASD   Move      Mouse   Look\nShift   Run      Space   Jump\nCtrl / C   Crouch      Z   Prone",
                guide + 34, 143, 304, 70, 16);
            Label("E   Enter / exit      C   Camera\nWASD   Drive      Space   Brake\nR   Right and repair car",
                guide + 34, 215, 304, 70, 16);
            combat = Label("", guide + 34, 297, 304, 92, 16);
            shortcuts = Label("", guide + 34, 386, 304, 82, 15);
            Divider(431);
            feedback = Label("", 0, 466, 850, 48, 16, TextAnchor.MiddleCenter);
            feedback.color = new Color(1f, .82f, .55f);

#endif
            restartPanel = new GameObject("Restart prompt", typeof(RectTransform), typeof(Image));
            parent = (RectTransform)restartPanel.transform;
            parent.SetParent(root.transform, false);
            parent.sizeDelta = new Vector2(600, 268);
            restartPanel.GetComponent<Image>().color = PanelColor;
            question = Label("", 0, 43, 560, 54, 23, TextAnchor.MiddleCenter);
            Label("Unsaved actions will be lost. Your save file will stay intact.",
                0, 88, 560, 38, 16, TextAnchor.MiddleCenter);
            cancelRestart = AddButton("Cancel", -128, 139, Resume, true);
            var confirm = AddButton("Confirm restart", 128, 139, ConfirmRestart, true);
            Pair(cancelRestart, confirm);
            Pair(confirm, cancelRestart);
            Label("Arrow keys   Choose      Enter   Select      Esc   Cancel",
                0, 190, 560, 32, 16, TextAnchor.MiddleCenter);
            restartStatus = Label("", 0, 230, 560, 44, 16, TextAnchor.MiddleCenter);
            restartStatus.color = feedback.color;
            restartPanel.SetActive(false);

            // A background click can clear uGUI selection. Buttons handle their own pointer events.
            var background = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            background.callback.AddListener(_ => FocusCancel());
            root.AddComponent<EventTrigger>().triggers.Add(background);

            var ui = root.GetComponent<UnityMenuUiBehaviour>();
            ui.pauseRoot = root;
            return ui;

#if !KVARTAL_ONE_MAP
            void Heading(string title, float x, float y) =>
                Label(title, x, y, 236, 24, 15).color = Accent;

            void Divider(float y)
            {
                var line = new GameObject("Rule", typeof(RectTransform), typeof(Image));
                line.transform.SetParent(parent, false);
                Place((RectTransform)line.transform, 0, y, 852, 1);
                line.GetComponent<Image>().color = new Color(.24f, .34f, .38f);
            }

#endif
            Text Label(string title, float x, float y, float width, float height, int size,
                TextAnchor alignment = TextAnchor.MiddleLeft)
            {
                var go = new GameObject(title, typeof(RectTransform), typeof(Text));
                go.transform.SetParent(parent, false);
                Place((RectTransform)go.transform, x, y, width, height);
                var label = go.GetComponent<Text>();
                label.font = font;
                label.fontSize = size;
                label.alignment = alignment;
                label.color = Ink;
                label.text = OneMapText.Ui(title);
                label.supportRichText = false;
                label.raycastTarget = false;
                return label;
            }

            Button AddButton(string title, float x, float y, Action action, bool prompt = false)
            {
                var go = DefaultControls.CreateButton(new DefaultControls.Resources());
                go.name = title;
                go.transform.SetParent(parent, false);
                Place((RectTransform)go.transform, x, y, 236, x == session ? 36 : 38);
                var button = go.GetComponent<Button>();
                button.image.color = Color.white;
                var caption = go.GetComponentInChildren<Text>();
                caption.font = font;
                caption.fontSize = title == "Change slot" ? 14 : 17;
                caption.text = OneMapText.Ui(title);
                caption.color = Ink;
                caption.raycastTarget = false;
                var colors = button.colors;
                colors.normalColor = title == "Resume" ? new Color(.04f, .36f, .34f) : new Color(.14f, .21f, .26f);
                colors.highlightedColor = new Color(.18f, .36f, .43f);
                colors.selectedColor = new Color(.1f, .37f, .57f);
                colors.pressedColor = new Color(.05f, .23f, .31f);
                colors.disabledColor = new Color(.1f, .14f, .16f);
                button.colors = colors;
                if (!prompt) controls.Add(button);
                button.onClick.AddListener(() =>
                {
                    if (!Paused || restarting || !button.interactable || !go.activeInHierarchy) return;
                    if (prompt && !Application.isFocused) return;
                    if (button != quit) confirmingQuit = false;
                    if (button != saveQuit) confirmingSaveQuit = false;
                    Feedback.text = OneMapText.Ui("");
                    try { action(); }
                    catch (Exception error)
                    {
                        Debug.LogWarning("KV-MENU: " + error.Message);
                        Feedback.text = OneMapText.Ui(prompt ? "Restart failed. Retry or cancel." :
                            "Action failed. Try again or resume.");
                    }
                    if (!prompt && Root && Paused && !restarting) Refresh();
                });
                return button;
            }

            void AddSlider(string title, float y, float min, float max, double initial, string format,
                string unit, Action<float> apply, bool wholeNumbers = false)
            {
                var caption = Label(title, options, y, 236, 24, 16);
                var control = DefaultControls.CreateSlider(new DefaultControls.Resources());
                control.name = title;
                control.transform.SetParent(parent, false);
                Place((RectTransform)control.transform, options, y + 23, 236, 22);
                control.AddComponent<Image>().color = PanelColor;
                var slider = control.GetComponent<Slider>();
                controls.Add(slider);
                slider.minValue = min;
                slider.maxValue = max;
                slider.wholeNumbers = wholeNumbers;
                slider.SetValueWithoutNotify((float)initial);
                LabelValue((float)initial);
                slider.fillRect.GetComponent<Image>().color = Accent;
                var track = slider.transform.Find("Background");
                if (track) track.GetComponent<Image>().color = new Color(.26f, .33f, .38f);
                var colors = slider.colors;
                colors.selectedColor = new Color(1f, .69f, .22f);
                slider.colors = colors;
                slider.onValueChanged.AddListener(value =>
                {
                    if (restarting) return;
                    apply(value);
                    LabelValue(value);
                    dirty = true;
                    if (!confirmingQuit && !confirmingSaveQuit) return;
                    confirmingQuit = confirmingSaveQuit = false;
                    Feedback.text = OneMapText.Ui("");
                    Refresh();
                });

                void LabelValue(float value) => caption.text = OneMapText.Ui(title) + "   " + value.ToString(format) + OneMapText.Ui(unit);
            }
        }

        static readonly Color Accent = new Color(.41f, .89f, .8f);

        void Changed(bool accepted)
        {
            if (!accepted) Feedback.text = OneMapText.Ui("Setting unavailable. Try again after resuming.");
        }

        internal static string WeaponHelp(bool district, bool archery) =>
            "Left click   Attack      Right click   Aim\n1   M1911     2   AKX200     3   Knife\nR   Reload" +
            (district ? "" : "      B   Restart...") +
            (archery ? "\n4   Bow (hold)      5   Crossbow" : "");

        internal static string ExtraHelp(bool district, bool scenes, string treatment) =>
            district ? "F5   Credits      F6   Guide\nF7   Frame times\nUse Restart Tavda to start over" :
                "G   Lead      T   Follow      H   Cover\nF7   Frame times" +
                (scenes ? "    Hold Space   Skip" : "") +
                (string.IsNullOrEmpty(treatment) ? "" : "\n" + treatment);

        void Refresh()
        {
            Caption(quit, confirmingQuit ? "Confirm quit" : "Quit");
            Caption(restart, tavda ? "Restart Tavda" : actions.Restart == null ? "Restart courtyard" : "Restart");
#if !KVARTAL_ONE_MAP
            combat.text = WeaponHelp(tavda, actions.Archery);
            shortcuts.text = ExtraHelp(tavda, actions.CutscenesEnabled != null, actions.TreatmentHint);
#endif
            try
            {
                bool slots = actions.HasSlots;
                foreach (var extra in new[] { latest, slot, saveQuit })
                {
                    extra.gameObject.SetActive(slots);
                    extra.interactable = slots;
                }
                bool canSave = actions.MaySave && (!slots || actions.SelectedSlot != 0);
                if (slots)
                {
                    Caption(latest, "Continue latest", actions.CanContinue());
                    Caption(slot, actions.SlotLabel(actions.SelectedSlot) + "  >", true);
                    Caption(saveQuit, confirmingSaveQuit ? "Confirm save and quit" : "Save and quit", canSave);
                }
                Caption(save, canSave ? "Save game" : "Save unavailable", canSave);
                bool available = slots ? actions.CanLoadSlot(actions.SelectedSlot) : actions.MayLoad;
                Caption(load, available ? "Load game" : "No save available", available);
                bool light = actions.IsEvening != null && actions.SetEvening != null;
                Caption(evening, !light ? "Lighting unavailable" :
                    actions.IsEvening() ? "Lighting    Evening" : "Lighting    Day", light);
                bool scenes = actions.CutscenesEnabled != null && actions.SetCutscenesEnabled != null;
                Caption(cutscenes, !scenes ? "Cutscenes unavailable" :
                    actions.CutscenesEnabled() ? "Cutscenes    On" : "Cutscenes    Off", scenes);
                bool blood = actions.StainIntensity != null && actions.SetStainIntensity != null;
                float intensity = blood ? actions.StainIntensity() : 0;
                Caption(stains, !blood ? "Stains unavailable" :
                    "Blood stains    " + (intensity <= 0 ? "Off" : intensity.ToString("0%")), blood);
            }
            catch (Exception error)
            {
                Debug.LogWarning("KV-MENU: " + error.Message);
                Feedback.text = OneMapText.Ui("Some settings are unavailable. Resume to continue.");
            }

            // Up/down traverse all enabled controls. Left/right remain native slider adjustments.
            Selectable previous = resume;
            foreach (var control in controls)
            {
                if (control == resume || !control.gameObject.activeSelf || !control.interactable) continue;
                Link(previous, control);
                previous = control;
            }
#if KVARTAL_ONE_MAP
            foreach (var item in mainPanel.GetComponentsInChildren<Selectable>())
            {
                if (controls.Contains(item) || !item.interactable) continue;
                Link(previous,item);
                previous=item;
            }
#endif
            Link(previous, resume);
        }

        static void Pair(Button button, Button other)
        {
            button.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = other, selectOnDown = other, selectOnLeft = other, selectOnRight = other
            };
        }

        static void Link(Selectable above, Selectable below)
        {
            var down = above.navigation;
            down.mode = Navigation.Mode.Explicit;
            down.selectOnDown = below;
            above.navigation = down;
            var up = below.navigation;
            up.mode = Navigation.Mode.Explicit;
            up.selectOnUp = above;
            below.navigation = up;
        }

        static void Caption(Button button, string value, bool enabled = true)
        {
            button.interactable = enabled;
            var label = button.GetComponentInChildren<Text>(true);
            label.color = enabled ? Ink : new Color(.68f, .74f, .76f);
            label.text = OneMapText.Ui(value);
        }

        static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }
    }
}
