using System.Collections.Generic;
using Kvartal.Core.State;
using UnityEngine;
using UnityEngine.UI;

namespace Kvartal.DemoRange
{
    /// <summary>Save slots beside the pause menu: continue, load, save, save and quit.</summary>
    sealed class CourtyardSavePanel
    {
        static readonly Color PanelColor = new Color(.075f, .1f, .115f);
        static readonly Color Ink = new Color(.93f, .95f, .96f);

        readonly CourtyardMission mission;
        readonly GameObject menuRoot;
        readonly Font font = Font();
        readonly List<Text> titles = new List<Text>();
        readonly List<Button> loads = new List<Button>();
        readonly Button resumeLatest;
        readonly Text status;
        bool open;

        internal static Font Font() => Resources.Load<Font>("KvartalPauseFont") ??
            Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        internal CourtyardSavePanel(CourtyardMission mission, GameObject menuRoot)
        {
            this.mission = mission;
            this.menuRoot = menuRoot;
            var panel = new GameObject("Saves", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(menuRoot.transform, false);
            var rect = (RectTransform)panel.transform;
            // The pause panel is 460 wide in a 960-wide reference. This column fits beside it.
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, .5f);
            rect.anchoredPosition = new Vector2(-8f, 0f);
            rect.sizeDelta = new Vector2(232f, 390f);
            panel.GetComponent<Image>().color = PanelColor;

            resumeLatest = Button(panel.transform, "Continue", 8f, 0f, 216f, 32f, () =>
            {
                var latest = SaveSlots.Latest(mission.SaveRoot);
                Say(latest == null ? "Nothing to load." : mission.Load(latest.Index));
            });
            for (int i = 0; i < SaveSlots.Count; i++)
            {
                int slot = i;
                float y = 46f + 60f * i;
                titles.Add(Label(panel.transform, "", y, 18f, 13));
                bool manual = slot != SaveSlots.Auto;
                if (manual)
                    Button(panel.transform, "Save", y + 22f, -56f, 104f, 28f, () =>
                    {
                        Say(mission.SaveTo(slot));
                        Refresh();
                    });
                loads.Add(Button(panel.transform, "Load", y + 22f, manual ? 56f : 0f, manual ? 104f : 216f, 28f,
                    () => Say(mission.Load(slot))));
            }
            Button(panel.transform, "Save and quit", 290f, 0f, 216f, 34f, mission.Quit);
            status = Label(panel.transform, "", 330f, 56f, 13);
            status.color = new Color(1f, .74f, .49f);
        }

        internal void Say(string message) => status.text = message ?? "";

        internal void Tick()
        {
            if (!menuRoot) return;
            bool visible = menuRoot.activeInHierarchy;
            if (visible == open) return;
            open = visible;
            if (visible) Refresh();
            else Say("");
        }

        void Refresh()
        {
            for (int i = 0; i < SaveSlots.Count; i++)
            {
                var info = SaveSlots.Read(mission.SaveRoot, i);
                titles[i].text = SaveSlots.Title(info);
                loads[i].interactable = info.Data != null;
            }
            resumeLatest.interactable = SaveSlots.Latest(mission.SaveRoot) != null;
        }

        Text Label(Transform parent, string value, float y, float height, int size)
        {
            var go = new GameObject("Label", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            Place((RectTransform)go.transform, y, 0f, 216f, height);
            var text = go.GetComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Ink;
            text.text = value;
            text.raycastTarget = false;
            return text;
        }

        Button Button(Transform parent, string title, float y, float x, float width, float height,
            UnityEngine.Events.UnityAction action)
        {
            var go = DefaultControls.CreateButton(new DefaultControls.Resources());
            go.name = title;
            go.transform.SetParent(parent, false);
            Place((RectTransform)go.transform, y, x, width, height);
            var caption = go.GetComponentInChildren<Text>();
            caption.font = font;
            caption.fontSize = 15;
            caption.text = title;
            var button = go.GetComponent<Button>();
            button.onClick.AddListener(action);
            return button;
        }

        static void Place(RectTransform rect, float y, float x, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }
    }
}
