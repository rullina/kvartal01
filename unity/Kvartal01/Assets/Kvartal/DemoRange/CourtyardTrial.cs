using System;
using System.Collections;
using Kvartal.Vehicles.Pilot;
using UnityEngine;

namespace Kvartal.DemoRange
{
    /// <summary>The comparison branch starts a single variation only on explicit request.</summary>
    internal sealed class CourtyardTrial : MonoBehaviour
    {
        NivaPilot driver;
        string title;
        bool exited;
        Func<string> hint;
        GUIStyle header, body;
        readonly GUIContent content = new GUIContent();

        // Bind directly to the initialized courtyard, including the first loaded scene.
        internal static void Attach(NivaPilot pilot)
        {
            if (!pilot || Mode() == "" || pilot.TryGetComponent<CourtyardTrial>(out _)) return;
            pilot.gameObject.AddComponent<CourtyardTrial>().driver = pilot;
        }

        static string Mode()
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-kvTrial");
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : "";
        }

        IEnumerator Start()
        {
            // Range.Start installs Yarik and the officer before the first full frame.
            yield return null;
            if (!driver) { Destroy(this); yield break; }
            string mode = Mode();
            switch (mode)
            {
                case "dusk":
                    var light = gameObject.AddComponent<DuskTrial>();
                    light.Begin(driver);
                    title = "01    BLUE HOUR";
                    hint = () => light.Hint;
                    break;
                case "parking":
                    var car = gameObject.AddComponent<ParkingTrial>();
                    car.Begin(driver);
                    title = "02    PARK THE NIVA";
                    hint = () => car.Hint;
                    break;
                case "aim":
                    var aim = gameObject.AddComponent<TargetTrial>();
                    aim.Begin(driver);
                    title = "03    FOUR HITS";
                    hint = () => aim.Hint;
                    break;
                case "guide":
                    var route = gameObject.AddComponent<GuideTrial>();
                    route.Begin(driver);
                    title = "04    ROOM 203";
                    hint = () => route.Hint;
                    break;
                case "sight":
                    var sight = gameObject.AddComponent<SightTrial>();
                    sight.Begin(driver);
                    title = "05    BREAK SIGHT";
                    hint = () => sight.Hint;
                    break;
                case "search":
                    title = "06    LOSE THE OFFICER";
                    driver.Exited += LeftCar;
                    hint = SearchHint;
                    break;
                default:
                    Destroy(this);
                    yield break;
            }
            Debug.Log($"KV-TRIAL READY {mode} | {hint()}");
        }

        void LeftCar() => exited = true;

        void OnDestroy()
        {
            if (driver) driver.Exited -= LeftCar;
        }

        string SearchHint() => driver.IsDriving ? "Stop the Niva and press E to exit."
            : exited ? "Fire once. Let him see you, then slip away behind the Niva."
                     : "Press E at the driver's door, then E again to leave.";

        void OnGUI()
        {
            if (hint == null || !driver || driver.MenuPaused || Event.current.type != EventType.Repaint) return;
            if (header == null)
            {
                header = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, fontSize = 13 };
                header.normal.textColor = new Color(1f, .79f, .39f);
                body = new GUIStyle(GUI.skin.label) { wordWrap = true, fontSize = 15 };
                body.normal.textColor = Color.white;
            }
            content.text = hint();
            float width = Mathf.Min(545f, Screen.width * .58f);
            float height = Mathf.Max(22f, body.CalcHeight(content, width - 24));
            Color original = GUI.color;
            GUI.color = new Color(.02f, .045f, .09f, .88f);
            GUI.DrawTexture(new Rect(12, 12, width, height + 36), Texture2D.whiteTexture);
            GUI.color = header.normal.textColor;
            GUI.DrawTexture(new Rect(12, 12, 3, height + 36), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(24, 17, width - 24, 22), title, header);
            GUI.Label(new Rect(24, 39, width - 24, height), content, body);
            GUI.color = original;
        }
    }
}
