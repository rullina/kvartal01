using System;
using UnityEngine;
using UnityEngine.UI;

namespace Kvartal.OfficerImpactLab
{
    internal sealed class OfficerPanel
    {
        readonly RectTransform root;
        readonly Font font;
        readonly Image[] backgrounds = new Image[9];
        int nextButton;
        readonly Text[] buttons = new Text[9];
        readonly Text title, values, help;
        readonly Color normal = new Color(.14f, .19f, .25f);
        readonly Color selected = new Color(.035f, .39f, .42f);
        public float Height => 148 * root.GetComponent<Canvas>().scaleFactor / Screen.height;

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
            var bg = Box("Panel", root, 0, 0, 0, 148);
            bg.anchorMax = Vector2.right;
            bg.gameObject.AddComponent<Image>().color = new Color(.064f,.09f,.125f);
            buttons[0] = Button("1   D2", .012f, .14f, 104);
            buttons[1] = Button("2   D2 / Баланс", .16f, .21f, 104);
            buttons[2] = Button("B", .38f, .28f, 104);
            buttons[3] = Button("C", .67f, .17f, 104);
            buttons[4] = Button("Метки", .85f, .137f, 104);
            buttons[5] = Button("<", .012f, .045f, 64);
            buttons[6] = Button(">", .575f, .045f, 64);
            buttons[7] = Button("Пуск / R", .63f, .19f, 64);
            buttons[8] = Button("Сброс", .83f, .157f, 64);
            title = Label("Дубль", .07f, .49f, 64);
            values = Label("Кадр", .012f, .97f, 32);
            help = Label("Клавиши", .012f, .97f, 3);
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

        public int ButtonAt(Vector2 position)
        {
            for (int i = 0; i < buttons.Length; ++i)
                if (RectTransformUtility.RectangleContainsScreenPoint(buttons[i].rectTransform, position))
                    return i;
            return -1;
        }

        public void Draw(int variant, bool blocked, float offset, bool player, bool guides,
            OfficerTrial trial, OfficerLabStage.Frame f, string path)
        {
            for (int i = 0; i < 5; ++i)
            {
                bool active = i == variant || i == 2 && blocked || i == 3 && player || i == 4 && guides;
                backgrounds[i].color = active ? selected : normal;
            }
            buttons[2].text = blocked ? $"B   Тумба {offset:+0.00;-0.00;0.00} м" : "B   Свободно";
            buttons[3].text = player ? "C   От игрока" : "C   Сбоку";
            title.text = trial.Id + "   " + trial.Label.Replace("·", "/");
            float pitch = Mathf.Asin(Mathf.Clamp(f.Axis.y, -1, 1)) * Mathf.Rad2Deg;
            values.text = $"Тик {f.Tick}     HP {f.Hp:0.#}     Левая кисть {Vector3.Distance(f.Wrist, f.Grip)*100:0.00} см     Ствол {pitch:0.0} град.     Таз {f.Pelvis.y:0.00} м";
            help.text = path.Length == 0 ? "Пробел: пуск     1 / 2: B50     B: тумба     Q / E: сдвиг     Стрелки: дубли D2     Backspace: сброс" : path;
        }
    }
}
