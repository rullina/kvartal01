using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Kvartal.Vehicles.Pilot
{
    // Gameplay waypoints are an overlay. No survey UI, scene canvas or second camera.
    [DisallowMultipleComponent]
    public sealed class TavdaGuide : MonoBehaviour
    {
        static readonly Color Ink = new Color(.035f, .066f, .078f, .93f);
        static readonly Color Accent = new Color(.99f, .77f, .35f);
        internal static readonly Vector2[] Path = {
            new Vector2(-1226.644f, -326.194f), new Vector2(-1225.651f, -329.727f),
            new Vector2(-1229.5f, -316.46f), new Vector2(-1230.87f, -312.61f),
            new Vector2(-1197.48f, -302.53f), new Vector2(-1193.56f, -287.64f),
            new Vector2(-1205.337f, -267.334f), new Vector2(-1217.728f, -216.538f),
            new Vector2(-1218.741f, -212.153f), TavdaWorld.Crossing, new Vector2(-1219.02f, -199.389f),
            new Vector2(-1225.645f, -200.919f), new Vector2(-1224.2f, -206.7f)
        };
        static readonly string[] Steps = {
            "School No. 1", "Front steps", "School gate", "Footpath",
            "East along the fence", "Junction", "Narodnaya Street", "Toward Kirova",
            "Pass the Niva", "Cross into Q02", "Kirova approach", "Cross the road", "Back into Q01"
        };
        internal static readonly Vector2[] Frontage = {
            new Vector2(-1228f, -174f), new Vector2(-1146f, -156f),
            new Vector2(-1143f, -153f), new Vector2(-1131f, -151f),
            new Vector2(-1119f, -149f), new Vector2(-1110f, -144f)
        };
        internal static readonly Vector2 East = new Vector2(-1060f, -144f);
        static readonly Vector2 Stop = new Vector2(-1223.9f, -198.5f);
        static readonly string[] Addresses = {
            "Kirova Street", "East along Kirova", "Around the birch",
            "Kirova 59", "Kirova 59 gate", "Kirova 59A"
        };

        TavdaWorld world;
        NivaPilot pilot;
        GUIStyle small, title, body;
        int next, street;
        bool hidden, crossed, wasDriving, toured, credits, returning;
        int returnStep;
        internal bool CompletedDrive => toured;
        internal void ToggleCredits() => credits = !credits;
        internal static bool ExitZone(Vector2 position) =>
            position.y > TavdaWorld.Seam + 2 && Vector2.Distance(position, Stop) < 14f;
        float angle;
        string heading, instruction, caption;
        float nextLabel;
        int labelTurn;
        internal void Bind(TavdaWorld district, NivaPilot player)
        {
            world = district;
            pilot = player;
        }

        static Vector2 Flat(Vector3 v) => new Vector2(v.x, v.z);

        void LateUpdate()
        {
            if (!pilot || !world || pilot.MenuPaused || !pilot.InTavda) return;
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current?.f6Key.wasPressedThisFrame == true) hidden = !hidden;
            if (Keyboard.current?.f5Key.wasPressedThisFrame == true) credits = !credits;
#else
            if (Input.GetKeyDown(KeyCode.F6)) hidden = !hidden;
            if (Input.GetKeyDown(KeyCode.F5)) credits = !credits;
#endif
            Vector3 position = pilot.PlayerPosition;
            Vector2 p = Flat(position);
            bool driving = pilot.IsDriving;
            crossed = ExitZone(Flat(pilot.Car.transform.position));
            if (!driving && wasDriving && crossed && world.At(position) == "Q02") toured = true;
            wasDriving = driving;

            // Allow a player who has skipped the entrance to join the route at the gate.
            if (!driving && next < Path.Length)
            {
                if (next < 3 && Vector2.Distance(p, Path[3]) < 2) next = 3;
                if (Vector2.Distance(p, Path[next]) < (next == 1 ? .92f : 1.55f)) ++next;
            }
            if (toured && !driving && !returning)
            {
                if (street < Frontage.Length && Vector2.Distance(p, Frontage[street]) < 1.75f) ++street;
                if (street == Frontage.Length && (world.PairOnly || Vector2.Distance(p, East) < 1.75f))
                {
                    returning = true;
                    returnStep = Frontage.Length - (world.PairOnly ? 2 : 1);
                }
            }
            if (returning && !driving && returnStep >= 0 && Vector2.Distance(p, Frontage[returnStep]) < 1.75f)
                --returnStep;
            bool frontage = toured && !returning;
            bool east = frontage && street == Frontage.Length;
            bool back = returning && returnStep >= 0;
            Vector2 target = driving ? Stop : east ? East : frontage ? Frontage[street] :
                back ? Frontage[returnStep] : next < Path.Length && !toured ? Path[next] : Flat(pilot.Car.DriverDoor);
            Vector2 delta = target - p;
            angle = Mathf.DeltaAngle(pilot.View.transform.eulerAngles.y,
                Mathf.Atan2(delta.x, delta.y) * Mathf.Rad2Deg);
            int turn = Mathf.Abs(angle) < 10 ? 0 : angle > 0 ? 1 : -1;
            if (hidden || (turn == labelTurn && Time.unscaledTime < nextLabel)) return;
            labelTurn = turn;
            nextLabel = Time.unscaledTime + .1f;
            string cell = world.At(position);
            heading = $"TAVDA  /  {cell}   ·   F6 Guide   F5 Credits";
            instruction = driving ? toured ? "Free drive" : crossed ? "Brake and exit" : "Drive toward Kirova" :
                east ? "East into Q03" : frontage ? Addresses[street] : back ? "West on Kirova" :
                pilot.AtDriverDoor() ? "Enter the Niva" : toured ? "Return to the Niva" :
                next < Path.Length ? Steps[next] : "Driver’s door";
            caption = driving && toured ? "C camera   ·   Space brake" :
                driving && crossed ? "Space to brake   ·   E to exit" :
                !driving && pilot.AtDriverDoor() && !frontage && !back ? "Press E to drive" :
                $"{delta.magnitude:0} m   ·   {(turn == 0 ? "Straight ahead" : turn > 0 ? "Turn right" : "Turn left")}";
            if (driving) return;
            var camera = pilot.View.transform;
            if (!Physics.Raycast(camera.position, camera.forward, out var hit, 35f,
                    NivaPilotCar.RoadMask, QueryTriggerInteraction.Ignore) ||
                !hit.collider.TryGetComponent<TavdaAddress>(out var lot)) return;
            foreach (var entry in world.Release.lots)
                if (entry.feature == lot.Feature)
                {
                    caption = $"Kirova  {entry.label}   /   {lot.Feature}";
                    break;
                }
        }

        static void Block(float x, float y, float w, float h, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || (hidden && !credits) || !pilot || !world ||
                pilot.MenuPaused || pilot.ComparisonOpen || heading == null) return;
            if (small == null)
            {
                small = new GUIStyle(GUI.skin.label) { fontSize = 13, alignment = TextAnchor.MiddleLeft,
                    wordWrap = false, clipping = TextClipping.Clip, padding = new RectOffset(0, 0, 0, 0) };
                title = new GUIStyle(small) { fontSize = 19, fontStyle = FontStyle.Bold };
                small.normal.textColor = title.normal.textColor = Color.white;
                body = new GUIStyle(small) { wordWrap = true };
            }
            Matrix4x4 old = GUI.matrix;
            Color color = GUI.color;
            float scale = Mathf.Clamp(Screen.height / 720f, .65f, 3f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            if (credits)
            {
                float left = Screen.width / scale * .5f - 290;
                Block(left, 132, 580, 202, Ink);
                Block(left, 132, 3, 202, Accent);
                GUI.color = Color.white;
                GUI.Label(new Rect(left + 18, 144, 538, 28), "Tavda    /    Map credits", title);
                GUI.Label(new Rect(left + 18, 174, 540, 118),
                    world.Release.attribution + "\nGround textures by Poly Haven (CC0).", body);
                GUI.Label(new Rect(left + 18, 298, 538, 23), "F5   Close", small);
                GUI.color = color;
                GUI.matrix = old;
                return;
            }
            float x = Screen.width / scale - 326f;
            Block(x, 20, 306, 90, Ink);
            Block(x, 20, 3, 90, Accent);
            GUI.Label(new Rect(x + 16, 27, 281, 19), heading, small);
            GUI.color = Color.white;
            GUI.Label(new Rect(x + 16, 46, 233, 28), instruction, title);
            GUI.color = new Color(.80f,.87f,.89f);
            GUI.Label(new Rect(x + 16, 75, 278, 22), caption, small);
            if (!pilot.IsDriving || (!crossed && !toured))
            {
                var arrow = GUI.matrix * Matrix4x4.TRS(new Vector3(x + 275, 60, 0),
                    Quaternion.Euler(0, 0, angle), Vector3.one);
                GUI.matrix = arrow;
                Block(-1.5f, -10f, 3, 22, Accent);
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    GUI.matrix = arrow * Matrix4x4.TRS(new Vector3(0, -11, 0),
                        Quaternion.Euler(0, 0, sign * 40), Vector3.one);
                    Block(-1.5f, -1f, 3, 13, Accent);
                }
            }
            GUI.color = color;
            GUI.matrix = old;
        }
    }
}
