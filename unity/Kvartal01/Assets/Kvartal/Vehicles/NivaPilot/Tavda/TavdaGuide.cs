using System.Collections.Generic;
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
            TavdaSpace.XZ(-1226.644f, -326.194f), TavdaSpace.XZ(-1225.651f, -329.727f),
            TavdaSpace.XZ(-1229.5f, -316.46f), TavdaSpace.XZ(-1230.87f, -312.61f),
            TavdaSpace.XZ(-1197.48f, -302.53f), TavdaSpace.XZ(-1193.56f, -287.64f),
            TavdaSpace.XZ(-1205.337f, -267.334f), TavdaSpace.XZ(-1217.728f, -216.538f),
            TavdaSpace.XZ(-1218.741f, -212.153f), TavdaWorld.Crossing, TavdaSpace.XZ(-1219.02f, -199.389f),
            TavdaSpace.XZ(-1225.645f, -200.919f), TavdaSpace.XZ(-1224.2f, -206.7f)
        };
        static readonly string[] Steps = {
            "School No. 1", "Front steps", "School gate", "Footpath",
            "East along the fence", "Junction", "Narodnaya Street", "Toward Kirova",
            "Pass the Niva", "Cross into Q02", "Kirova approach", "Cross the road", "Back into Q01"
        };
        internal static readonly Vector2[] Frontage = {
            TavdaSpace.XZ(-1228f, -174f), TavdaSpace.XZ(-1146f, -156f),
            TavdaSpace.XZ(-1143f, -153f), TavdaSpace.XZ(-1131f, -151f),
            TavdaSpace.XZ(-1119f, -149f), TavdaSpace.XZ(-1110f, -144f)
        };
        internal static readonly Vector2 East = TavdaSpace.XZ(-1060f, -144f);
        static readonly Vector2 Stop = TavdaSpace.XZ(-1223.9f, -198.5f);
        static readonly string[] Addresses = {
            "Kirova Street", "East along Kirova", "Around the birch",
            "Kirova 59", "Kirova 59 gate", "Kirova 59A"
        };

        TavdaWorld world;
        NivaPilot pilot;
        GUIStyle small, title, body;
        // The Niva keeps its own handedness. These are car-local positions,
        // independent of the Map coordinate conversion.
        internal static readonly Vector3 DoorApproach = new Vector3(-1.94f, 0, 3.1f);
        internal static readonly Vector3 DriverStand = new Vector3(-1.72f, 0, .02f);
        int next, street;
        bool besideCar;
        bool hidden, crossed, wasDriving, toured, credits, returning;
        int returnStep, schoolStep = -1;
        bool arrived, showArrow;
        internal bool BackAtSchool => arrived;
        internal string ViewedAddress => address;
        internal bool CompletedDrive => toured;
        internal void ToggleCredits() => credits = !credits;
        internal static bool ExitZone(Vector2 position) =>
            position.y > TavdaWorld.Seam + 2 && Vector2.Distance(position, Stop) < 14f;
        float angle;
        readonly Dictionary<long, string> addresses = new Dictionary<long, string>();
        readonly Dictionary<string, string> headings = new Dictionary<string, string>();
        readonly Dictionary<(int, int), string> directions = new Dictionary<(int, int), string>();
        string heading, instruction, caption, address, attribution;

        internal void Bind(TavdaWorld district, NivaPilot player)
        {
            world = district;
            pilot = player;
            var release = district.Release;
            addresses.Clear();
            foreach (var lot in release.lots)
                addresses[lot.feature] = $"Kirova {lot.label}";
            headings.Clear();
            foreach (var cell in release.cells)
                headings[cell.id] = $"TAVDA  /  {cell.id}   ·   F6 Guide   F5 Credits";
            attribution = release.attribution + "\nGround textures by Poly Haven (CC0).";
        }

        string Direction(float distance, int turn)
        {
            int meters = Mathf.FloorToInt(distance + .5f);
            var key = (meters, turn);
            if (!directions.TryGetValue(key, out var text))
            {
                string cue = turn == 0 ? "Straight ahead" : turn > 0 ? "Turn right" : "Turn left";
                directions[key] = text = $"{meters} m   ·   {cue}";
            }
            return text;
        }

        static Vector2 Flat(Vector3 v) => new Vector2(v.x, v.z);

        void LateUpdate()
        {
            // A lot belongs only to this frame's first visible hit.
            address = null;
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
                // Rejoin only the current leg after cutting a bend.
                if (next >= 7 && next <= 9 && world.At(position) == "Q02" &&
                    Vector2.Distance(p, Path[10]) < 1.55f) next = 10;
                if (Vector2.Distance(p, Path[next]) < (next == 1 ? .92f : 1.55f)) ++next;
            }
            if (toured && !driving && !returning)
            {
                if (street == 1 && Vector2.Distance(p, Frontage[2]) < 1.75f) street = 2;
                if (street < Frontage.Length && Vector2.Distance(p, Frontage[street]) < 1.75f) ++street;
                if (street == Frontage.Length && (world.PairOnly || Vector2.Distance(p, East) < 1.75f))
                {
                    returning = true;
                    returnStep = Frontage.Length - (world.PairOnly ? 2 : 1);
                }
            }
            if (returning && !driving && returnStep >= 0 && Vector2.Distance(p, Frontage[returnStep]) < 1.75f)
                --returnStep;
            // After the tour, offer the car. Follow a walker who instead takes
            // the east side of the road back to the school.
            if (returning && returnStep < 0 && !driving && !arrived)
            {
                if (schoolStep < 0 && (Vector2.Distance(p, Path[10]) < 1.75f ||
                    Vector2.Distance(p, Path[9]) < 1.75f)) schoolStep = 9;
                if (schoolStep >= 2 && Vector2.Distance(p, Path[schoolStep]) < 1.75f) --schoolStep;
                if (schoolStep == 1 && Vector2.Distance(p, TavdaWorld.Gate) < 1.55f) arrived = true;
            }
            bool school = schoolStep >= 1 && !arrived;
            bool frontage = toured && !returning;
            bool east = frontage && street == Frontage.Length;
            bool back = returning && returnStep >= 0;
            Vector2 carTarget = default;
            if (!driving && !frontage && !back && !school && (toured || next == Path.Length))
            {
                var car = pilot.Car.transform;
                carTarget = Flat(car.TransformPoint(DriverStand));
                if (!toured && !besideCar)
                {
                    var approach = Flat(car.TransformPoint(DoorApproach));
                    besideCar = Vector2.Distance(p, approach) < .52f || Vector2.Distance(p, carTarget) < 1.1f;
                    if (!besideCar) carTarget = approach;
                }
            }
            Vector2 target = driving ? Stop : east ? East : frontage ? Frontage[street] :
                back ? Frontage[returnStep] : school ? (schoolStep == 1 ? TavdaWorld.Gate : Path[schoolStep]) :
                next < Path.Length && !toured ? Path[next] : carTarget;
            Vector2 delta = target - p;
            angle = Mathf.DeltaAngle(pilot.View.transform.eulerAngles.y,
                Mathf.Atan2(delta.x, delta.y) * Mathf.Rad2Deg);
            int turn = Mathf.Abs(angle) < 10 ? 0 : angle > 0 ? 1 : -1;
            if (hidden || credits || pilot.ComparisonOpen) return;
            if (!headings.TryGetValue(world.At(position) ?? "", out heading))
                heading = "TAVDA  /     ·   F6 Guide   F5 Credits";
            bool atDoor = !driving && !frontage && !back && pilot.AtDriverDoor();
            bool slow = driving && pilot.Car.Speed <= .15f;
            showArrow = driving ? !toured && !crossed : !atDoor && !arrived;
            instruction = driving ? toured ? "Free drive" : crossed ? (slow ? "Leave the Niva" : "Brake to a stop") : "Drive toward Kirova" :
                east ? "East into Q03" : frontage ? Addresses[street] : back ? "West on Kirova" :
                atDoor ? "Enter the Niva" : arrived ? "Back at school" : school ? "Return to school" :
                toured ? "Return to the Niva" :
                next < Path.Length ? Steps[next] : besideCar ? "Driver’s door" : "Around the Niva";
            caption = driving && toured ? "C camera   ·   Space brake" :
                driving && crossed ? (slow ? "E to exit" : "Hold Space to brake") :
                arrived && !atDoor ? "Route complete   ·   B to restart" :
                atDoor ? "Press E to drive" : Direction(delta.magnitude, turn);
            if (driving) return;
            var camera = pilot.View.transform;
            if (!Physics.Raycast(camera.position, camera.forward, out var hit, 35f,
                    NivaPilotCar.RoadMask, QueryTriggerInteraction.Ignore) ||
                !hit.collider.TryGetComponent<TavdaAddress>(out var lot)) return;
            addresses.TryGetValue(lot.Feature, out address);
        }

        static void Block(float x, float y, float w, float h, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || (hidden && !credits) || !pilot || !world ||
                !pilot.InTavda || pilot.MenuPaused || pilot.ComparisonOpen || (!credits && heading == null)) return;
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
                    attribution, body);
                GUI.Label(new Rect(left + 18, 298, 538, 23), "F5   Close", small);
                GUI.color = color;
                GUI.matrix = old;
                return;
            }
            float x = Screen.width / scale - 326f;
            float height = address == null ? 90 : 112;
            Block(x, 20, 306, height, Ink);
            Block(x, 20, 3, height, Accent);
            GUI.Label(new Rect(x + 16, 27, 281, 19), heading, small);
            GUI.color = Color.white;
            GUI.Label(new Rect(x + 16, 46, 233, 28), instruction, title);
            GUI.color = new Color(.80f,.87f,.89f);
            GUI.Label(new Rect(x + 16, 75, 278, 22), caption, small);
            if (address != null)
            {
                GUI.color = Accent;
                GUI.Label(new Rect(x + 16, 97, 278, 22), address, small);
            }
            if (showArrow)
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
