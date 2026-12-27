using System;
using UnityEngine;
using UnityEngine.UI;

namespace Kvartal.OfficerImpactLab
{
    internal sealed class OfficerPanel
    {
        public enum Action
        {
            Stock, Balance, Block, View, Guides, Previous, Next, Run, Reset,
            OpenImpulse, BlockImpulse, Control, Slow, Pause, Step
        }

        readonly RectTransform root;
        readonly Font font;
        readonly Image[] backgrounds = new Image[Enum.GetValues(typeof(Action)).Length];
        int nextButton;
        readonly Text[] buttons = new Text[Enum.GetValues(typeof(Action)).Length];
        readonly Text title, values, help;
        readonly Color normal = new Color(.14f, .19f, .25f);
        readonly Color selected = new Color(.035f, .39f, .42f);
        public float Height => 186 * root.GetComponent<Canvas>().scaleFactor / Screen.height;

        public OfficerPanel(Transform parent)
        {
            font = Resources.Load<Font>("KvartalPauseFont");
            if (!font)
            {
                var available = Font.GetOSInstalledFontNames();
                var family = Array.Find(new[] { "Segoe UI", "Arial", "DejaVu Sans", "Liberation Sans" },
                    name => Array.IndexOf(available, name) >= 0);
                font = Font.CreateDynamicFontFromOSFont(family ?? "Arial", 17);
            }
            var canvas = new GameObject("I-13 Panel", typeof(Canvas), typeof(CanvasScaler)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            root = (RectTransform)canvas.transform;
            root.SetParent(parent, false);
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(960, 600);
            scaler.matchWidthOrHeight = .5f;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var bg = Box("Panel", root, 0, 0, 0, 186);
            bg.anchorMax = Vector2.right;
            bg.gameObject.AddComponent<Image>().color = new Color(.064f,.09f,.125f);
            buttons[0] = Button("1   " + OfficerLab.Variant, .012f, .14f, 142);
            buttons[1] = Button("2   D2 / Balance", .16f, .21f, 142);
            buttons[2] = Button("B", .38f, .28f, 142);
            buttons[3] = Button("C", .67f, .17f, 142);
            buttons[4] = Button("Markers", .85f, .137f, 142);
            buttons[5] = Button("<", .012f, .045f, 64);
            buttons[6] = Button(">", .575f, .045f, 64);
            buttons[7] = Button("Start / R", .63f, .19f, 64);
            buttons[8] = Button("Reset", .83f, .157f, 64);
            buttons[9] = Button("Impulse", .012f, .14f, 103);
            buttons[10] = Button("Impulse with block", .16f, .21f, 103);
            buttons[11] = Button("Control", .38f, .16f, 103);
            buttons[12] = Button("T   1x", .55f, .11f, 103);
            buttons[13] = Button("P   Pause", .67f, .17f, 103);
            buttons[14] = Button(".   Step", .85f, .137f, 103);
            title = Label("Take", .07f, .49f, 64);
            values = Label("Frame", .012f, .97f, 32);
            help = Label("Keys", .012f, .97f, 3);
            help.color = new Color(.6f, .77f, .84f);
        }

        static RectTransform Box(string name, Transform parent, float x, float y, float w, float h)
        {
            var box = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            box.SetParent(parent, false);
            box.anchorMin = new Vector2(x,0);
            box.anchorMax = new Vector2(x+w,0);
            box.pivot = Vector2.zero;
            box.sizeDelta = new Vector2(0,h);
            box.anchoredPosition = new Vector2(0,y);
            return box;
        }

        Text Button(string name, float x, float width, float y)
        {
            var background = Box(name, root, x, y, width, 34).gameObject.AddComponent<Image>();
            backgrounds[nextButton++] = background;
            background.color = normal;
            var text = Label(name, x, width, y);
            text.alignment = TextAnchor.MiddleCenter;
            return text;
        }

        Text Label(string name, float x, float width, float y)
        {
            var text = Box(name, root, x, y, width, 34).gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = 17;
            text.alignment = TextAnchor.MiddleLeft;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 11;
            text.resizeTextMaxSize = 17;
            text.text = name;
            return text;
        }

        public Action ButtonAt(Vector2 position)
        {
            for (int i = 0; i < buttons.Length; ++i)
                if (RectTransformUtility.RectangleContainsScreenPoint(buttons[i].rectTransform, position))
                    return (Action)i;
            return (Action)(-1);
        }

        public void Draw(int variant, bool blocked, float offset, bool player, bool guides,
            OfficerTrial trial, OfficerLabStage.Frame f, string path, string state, bool slow, bool paused)
        {
            for (int i = 0; i < 5; ++i)
            {
                bool active = i == variant && trial.Id.StartsWith("B50", StringComparison.Ordinal) || i == 2 && blocked || i == 3 && player || i == 4 && guides;
                backgrounds[i].color = active ? selected : normal;
            }
            buttons[2].text = blocked ? $"B   Block {offset:+0.00;-0.00;0.00} m" : "B   Clear";
            buttons[3].text = player ? "C   Player view" : "C   Side view";
            buttons[12].text = slow ? "T   0,25x" : "T   1x";
            buttons[13].text = paused ? "P   Resume" : "P   Pause";
            backgrounds[12].color = slow ? selected : normal;
            backgrounds[13].color = paused ? selected : normal;
            title.text = trial.Id + "   " + trial.Label.Replace("·", "/");
            float pitch = Mathf.Asin(Mathf.Clamp(f.Axis.y, -1, 1)) * Mathf.Rad2Deg;
            values.text = $"{state}     Tick {f.Tick}     HP {f.Hp:0.#}     L grip {Vector3.Distance(f.Wrist, f.Grip)*100:0.0} cm" +
                $"   R {Vector3.Distance(f.RightWrist, f.RightGrip)*100:0.0} cm     Barrel {pitch:0.0} deg     Pelvis {f.Pelvis.y:0.00} m";
            help.text = path.Length == 0 ? "Space   Start      1 / 2   B50      B   Block      Q / E   Shift      Arrows   D2 takes      Backspace   Reset" : path;
        }
    }
}
