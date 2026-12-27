using System;
using Kvartal.DemoCompare.Contracts;
using UnityEngine;

namespace Kvartal.DemoCompare.RoomRuntime
{
    // Arena settings, shown with the menu (Tab). Hit and car settings act at once; squad and body
    // settings rebuild the fighters when the slider is released.
    public sealed partial class ArsaRoomBinding
    {
        sealed class ArenaPanel
        {
            static readonly string[] Tabs = { "Squads", "Hits", "Car", "ARSA body", "Open body" };
            static readonly string[] ArsaParts = WithAll(ArsaTuning.PartNames);
            static readonly string[] ArsaJoints = WithAll(ArsaTuning.JointNames);
            static readonly string[] OpenParts = WithAll(OpenTuning.PartNames);
            readonly Session session;
            Vector2 scroll;
            int tab, arsaPart, arsaJoint, openPart;
            bool stale, rebuild, unsaved;
            float width;

            public ArenaPanel(Session session) => this.session = session;

            ArenaSettings Settings => session.Settings;

            static string[] WithAll(string[] names)
            {
                var all = new string[names.Length + 1];
                all[0] = "All";
                names.CopyTo(all, 1);
                return all;
            }

            public bool TakeRebuild()
            {
                bool now = rebuild;
                rebuild = false;
                return now;
            }

            public void Show(int which) => tab = which;

            public void Draw()
            {
                width = Mathf.Clamp(Screen.width - 430f, 300f, 470f);
                GUILayout.BeginArea(new Rect(Screen.width - width - 8f, 8f, width, Screen.height - 16f), GUI.skin.box);
                tab = GUILayout.Toolbar(tab, Tabs);
                scroll = GUILayout.BeginScrollView(scroll);
                switch (tab)
                {
                    case 0: Squads(); break;
                    case 1: Hits(); break;
                    case 2: Car(); break;
                    case 3: ArsaBody(); break;
                    default: OpenBody(); break;
                }
                GUILayout.EndScrollView();
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Stand everyone up")) stale = true;
                if (GUILayout.Button("Defaults for all tabs"))
                {
                    JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(new ArenaSettings()), Settings);
                    stale = unsaved = true;
                }
                GUILayout.EndHorizontal();
                GUILayout.Label("Tab hides this panel. Settings are saved on this computer.");
                GUILayout.EndArea();

                // Wait until the mouse lets go: rebuilding every fighter takes a moment.
                if (GUIUtility.hotControl != 0 || Event.current.type != EventType.Repaint) return;
                if (stale) rebuild = true;
                if (unsaved) Settings.Save();
                stale = unsaved = false;
            }

            bool Slider(string label, ref float value, float min, float max, string format = "F2")
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(label, GUILayout.Width(170f));
                float next = GUILayout.HorizontalSlider(value, min, max, GUILayout.ExpandWidth(true));
                GUILayout.Label(next.ToString(format), GUILayout.Width(52f));
                GUILayout.EndHorizontal();
                if (Mathf.Approximately(next, value)) return false;
                value = next;
                unsaved = true;
                return true;
            }

            // A setting the fighters are built from.
            void Body(string label, ref float value, float min, float max, string format = "F2")
            {
                if (Slider(label, ref value, min, max, format)) stale = true;
            }

            void Count(string label, ref int value)
            {
                float number = value;
                if (!Slider(label, ref number, 0f, ArenaSettings.MaxPerKind, "F0")) return;
                int next = Mathf.RoundToInt(number);
                if (next == value) return;
                value = next;
                stale = true;
            }

            // One slider over a per-part table: the chosen part, or all of them.
            void Table(string label, float[] table, int selected, float min, float max)
            {
                float value = table[Mathf.Max(0, selected - 1)];
                if (!Slider(label, ref value, min, max)) return;
                if (selected == 0) for (int i = 0; i < table.Length; i++) table[i] = value;
                else table[selected - 1] = value;
                stale = true;
            }

            static void Title(string text)
            {
                GUILayout.Space(6f);
                GUILayout.Label("- " + text + " -");
            }

            void Squads()
            {
                var s = Settings;
                bool fast = GUILayout.Toggle(s.fpsMode, " FPS mode (disable dynamic shadows)");
                if (fast != s.fpsMode)
                {
                    s.fpsMode = fast;
                    unsaved = true;
                }
                Title("ARSA side (left)");
                Count("Armored", ref s.arsaArmored);
                Count("Civilians", ref s.arsaCivilians);
                Title("Open Delirium++ side (right)");
                Count("Armored", ref s.openArmored);
                Count("Civilians", ref s.openCivilians);
                Title("Weight of a fighter, both engines");
                Body("Armored, kg", ref s.armoredMass, 40f, 180f, "F0");
                Body("Civilian, kg", ref s.civilianMass, 40f, 180f, "F0");
                GUILayout.Label("Each fighter has its own physics world: they do not bump into each other. " +
                    "Many fighters make the game slower.");
            }

            void Hits()
            {
                var s = Settings;
                Title("Push (0 - 190) and damage (health is 100, down at 10)");
                for (int i = 0; i < ArenaSettings.Kinds; i++)
                {
                    var kind = (HitKind)i;
                    if (kind == HitKind.HandPush) continue;
                    var name = kind == HitKind.Plate ? "Armor plate" : kind == HitKind.Vest ? "Vest (soft armor)"
                        : kind == HitKind.Helmet ? "Helmet" : "Open " + kind.ToString().ToLowerInvariant();
                    if (kind == HitKind.Knife) name = "Knife";
                    Slider(name + " | push", ref s.push[i], 0f, ArenaSettings.MaxPush, "F0");
                    Slider(name + " | damage", ref s.damage[i], 0f, 100f, "F0");
                }
                Title("Blood (B switches in the game)");
                int option = GUILayout.SelectionGrid(s.BloodOption, ArenaSettings.BloodNames, 1);
                if (option != s.BloodOption)
                {
                    s.BloodOption = option;
                    unsaved = true;
                }
                if (s.hivemind)
                {
                    if (!session.HasHivemind) GUILayout.Label("Realistic Blood VFX package missing.");
                    Slider("Size", ref s.hiveSize, .15f, 1.5f);
                    Slider("Amount", ref s.hiveAmount, .25f, 3f);
                    Slider("Speed", ref s.hiveSpeed, .25f, 2f);
                    Slider("Lifetime", ref s.hiveLifetime, .25f, 2f);
                }
                else
                {
                    Slider("Blood size", ref s.bloodSize, .1f, 1.2f);
                    Slider("Pack playback speed", ref s.bloodSpeed, .5f, 3f);
                }
                Title("Hand push (key 2)");
                Slider("ARSA", ref s.handPushArsa, 0f, ArenaSettings.MaxPush, "F0");
                Slider("Open Delirium++", ref s.handPushOpen, 0f, ArenaSettings.MaxPush, "F0");
            }

            void Car()
            {
                var s = Settings;
                if (session.Car == null)
                {
                    GUILayout.Label("The car is not in this build.");
                    return;
                }
                Slider("Car mass, kg", ref s.carMass, 800f, 2000f, "F0");
                Slider("Dent strength", ref s.carDent, 0f, 6f);
                Slider("Damage to fighters ×", ref s.carDamage, 0f, 3f);
                Slider("Ram speed, km/h", ref s.carRamSpeed, 10f, 90f, "F0");
                if (GUILayout.Button("Ram the ARSA side")) session.Ram(true);
                if (GUILayout.Button("Ram the Open Delirium++ side")) session.Ram(false);
                if (GUILayout.Button("Repair and park the car")) session.Car.Repair();
                GUILayout.Label($"Dents so far: {session.Car.Dents}. Heavier fighters dent more.");
                GUILayout.Label(session.Car.LastHit);
                GUILayout.Label("To drive: close this panel (Tab), then press F.");
            }

            void ArsaBody()
            {
                var a = Settings.arsa;
                Title("World");
                Body("Gravity", ref a.gravity, 0f, 20f);
                Body("Floor friction", ref a.floorFriction, .02f, 1.5f);
                Body("Solver substeps", ref a.substeps, 1f, 24f, "F0");
                Body("Solver iterations", ref a.iterations, 1f, 16f, "F0");
                Title("Body");
                Body("Height, m", ref a.height, 1.5f, 2.1f);
                Body("Muscle strength ×", ref a.muscle, .25f, 2f);
                bool getUp = GUILayout.Toggle(a.autoGetUp, " Gets up by itself");
                if (getUp != a.autoGetUp)
                {
                    a.autoGetUp = getUp;
                    stale = unsaved = true;
                }
                Title("Body part");
                arsaPart = GUILayout.SelectionGrid(arsaPart, ArsaParts, 3);
                Table("Mass ×", a.partMass, arsaPart, .1f, 5f);
                Table("Friction", a.partFriction, arsaPart, 0f, 2f);
                Table("Bounce", a.partBounce, arsaPart, 0f, 1f);
                Title("Joint");
                arsaJoint = GUILayout.SelectionGrid(arsaJoint, ArsaJoints, 3);
                Table("Damping ×", a.jointDamping, arsaJoint, 0f, 8f);
                Table("Bend limit ×", a.jointSwing, arsaJoint, .1f, 2f);
                Table("Twist limit ×", a.jointTwist, arsaJoint, .1f, 2f);
            }

            void OpenBody()
            {
                var o = Settings.open;
                Title("World and strength");
                Body("Muscle strength ×", ref o.strength, .1f, 3f);
                Body("Floor friction", ref o.floorFriction, 0f, 3f);
                Body("Floor bounce", ref o.floorBounce, 0f, 1f);
                Title("Hold the pose (0 is off)");
                Body("Hold stiffness", ref o.holdStiffness, 0f, 60f, "F1");
                Body("Hold damping", ref o.holdDamping, 0f, 3f);
                Body("Hold against gravity", ref o.holdGravity, 0f, 1f);
                Title("Balance behaviour");
                foreach (var p in o.behaviour)
                {
                    if (p.toggle)
                    {
                        bool on = GUILayout.Toggle(p.value > .5f, " " + p.label);
                        if (on == p.value > .5f) continue;
                        p.value = on ? 1f : 0f;
                        p.set = stale = unsaved = true;
                    }
                    else if (Slider((p.set ? "- " : "") + p.label, ref p.value, p.min, p.max))
                        p.set = stale = true;
                }
                if (GUILayout.Button("Engine's own behaviour values"))
                {
                    o.behaviour = OpenTuning.Behaviour();
                    stale = unsaved = true;
                }
                Title("Body part");
                openPart = GUILayout.SelectionGrid(openPart, OpenParts, 3);
                Table("Thickness ×", o.partRadius, openPart, .35f, 2.5f);
                Table("Length ×", o.partLength, openPart, .35f, 2.5f);
            }
        }
    }
}
