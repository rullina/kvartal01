using System;
using System.Collections.Generic;
using System.IO;
using Kvartal.Core.State;
using Kvartal.Core.State.UnityAdapters;
using Kvartal.DemoPistol;
using Kvartal.Vehicles.Pilot;
using UnityEngine;
using UnityEngine.UI;
using Vec3 = Kvartal.Core.State.Vec3;

namespace Kvartal.DemoRange
{
    /// <summary>
    /// The courtyard errand: objectives, checkpoints, save slots, save and quit, continue.
    /// Restoring reloads the courtyard and then puts the saved values back, so anything not saved
    /// (broken glass, car damage, pushed boxes) starts fresh.
    /// </summary>
    public sealed class CourtyardMission : MonoBehaviour, IWorldSnapshotBridge
    {
        const float RoomRadius = 3f, YarikRadius = 2f;
        const string Slot = "slot", Officer = "officer", Follow = "follow", Cover = "cover";
        const int OfficerAway = 0, OfficerActive = 1, OfficerDown = 2;

        readonly Objectives objectives = new Objectives();
        CourtyardRange range;
        NivaPilot pilot;
        Chapter chapter;
        UnityChapterWorld world;
        ObjectivesOverlayBehaviour overlay;
        UnityMarkerCamera markerCamera;
        CourtyardSavePanel panel;
        CarTarget carTarget;
        Text notice;
        RectTransform hud;
        float noticeLeft;
        bool ready, officerCleared, finishedRun;

        public int Step { get; private set; }
        public string Objective => objectives.Caption;
        /// <summary>Checkpoints and slots are written. Off in scripted route checks, which share the profile.</summary>
        public bool Persistent { get; private set; }
        public string SaveRoot { get; private set; }
        public Chapter Chapter => chapter;

        public static CourtyardMission Install(CourtyardRange range)
        {
            var mission = new GameObject("Courtyard mission").AddComponent<CourtyardMission>();
            mission.transform.SetParent(range.transform, false);
            mission.range = range;
            CourtyardCheckpoint.Current = mission;
            return mission;
        }

        // ---------- Start ----------

        // The pause menu is built in NivaPilot.Start, so wait for the first frame.
        void Prepare()
        {
            ready = true;
            pilot = range.Pilot;
            carTarget = new CarTarget(pilot.Vehicle.transform);
            string profile = Environment.GetEnvironmentVariable("KVARTAL_SETTINGS_DIR");
            SaveRoot = string.IsNullOrEmpty(profile) ? Application.persistentDataPath : profile;
            Persistent = pilot.PauseRoot &&
                (Environment.GetEnvironmentVariable("KVARTAL_ROUTE_TRACE") != "1" || !string.IsNullOrEmpty(profile));

            world = new UnityChapterWorld(this);
            world.CheckpointNotified += (name, error) => Notify(error ? name : "Checkpoint: " + name);
            chapter = new Chapter(world, WriteAutosave);
            range.Health.Damaged += chapter.Damaged;
            range.Health.Downed += chapter.Downed;
            markerCamera = new UnityMarkerCamera(range.Pilot.View);
            BuildHud();

            var pending = CourtyardCheckpoint.Pending;
            CourtyardCheckpoint.Pending = null;
            chapter.Setup(pending, Persistent);
            if (pending != null) chapter.ContinueGame();
            else chapter.Point = Capture(CourtyardErrand.CheckpointId(CourtyardErrand.Board), 0, chapter.Stats);
            ShowGoal();

            if (!Persistent) return;
            panel = new CourtyardSavePanel(this, pilot.PauseRoot);
            if (pending == null && !CourtyardCheckpoint.Prompted && SaveSlots.Latest(SaveRoot) != null)
            {
                pilot.OpenPause();
                panel.Say("Continue a save, or Resume to start over.");
            }
            CourtyardCheckpoint.Prompted = true;
        }

        // The start of a run never replaces a saved game.
        StoreResult WriteAutosave(CheckpointData data) =>
            data.Id == CourtyardErrand.CheckpointId(CourtyardErrand.Board) ? StoreResult.Ok : Write(data, SaveSlots.Auto);

        StoreResult Write(CheckpointData data, int slot)
        {
            try { Directory.CreateDirectory(SaveRoot); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return StoreResult.IoError; }
            return CheckpointStore.Write(data, SaveSlots.PathOf(SaveRoot, slot));
        }

        // ---------- Frame ----------

        void Update()
        {
            if (!range || !range.Pilot) return;
            if (!ready) Prepare();
            panel?.Tick();
            if (pilot.MenuPaused) objectives.Hide();
            else
            {
                objectives.Show();
                chapter.Tick(Time.deltaTime, Time.timeScale, false, true, range.Health.IsDowned,
                    CoreStateAxes.ToCore(pilot.PlayerPosition));
                Advance();
                noticeLeft -= Time.unscaledDeltaTime;
            }
            float scale = Mathf.Clamp(Screen.height / 720f, .7f, 3f);
            hud.localScale = notice.rectTransform.localScale = new Vector3(scale, scale, 1f);
            notice.rectTransform.anchoredPosition = new Vector2(0f, -(objectives.PanelTop + 52f * scale));
            notice.gameObject.SetActive(!pilot.MenuPaused && noticeLeft > 0f);
            overlay.Refresh(objectives, markerCamera, Screen.width, Screen.height, true);
        }

        void Advance()
        {
            int next = CourtyardErrand.Advance(Step, Facts());
            if (next == Step) return;
            Step = next;
            ShowGoal();
            string id = CourtyardErrand.CheckpointId(Step);
            if (id != null) chapter.Checkpoint(id, 0, range.Health.IsDowned);
        }

        ErrandFacts Facts()
        {
            Vector3 room = range.Yard.TransformPoint(YarikCompanion.Route[YarikCompanion.Route.Length - 1]);
            var yarik = range.Yarik;
            return new ErrandFacts
            {
                Driving = pilot.IsDriving,
                Downed = range.Health.IsDowned,
                PlayerInRoom = !pilot.IsDriving && Near(pilot.PlayerPosition, room, RoomRadius),
                // Without Yarik (no material in a bare scene) the player alone completes the trip.
                YarikInRoom = !yarik || Near(yarik.Bird.transform.position, room, YarikRadius),
                PlayerAtCar = pilot.NearDriverDoor,
            };
        }

        static bool Near(Vector3 a, Vector3 b, float radius) =>
            Mathf.Abs(a.y - b.y) < 1.5f && Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z)) < radius;

        void ShowGoal()
        {
            string text = CourtyardErrand.Text(Step);
            object target = null;
            if (Step == CourtyardErrand.Board || Step == CourtyardErrand.Return) target = carTarget;
            else if (Step == CourtyardErrand.Escort)
                target = CoreStateAxes.ToCore(range.Yard.TransformPoint(
                    YarikCompanion.Route[YarikCompanion.Route.Length - 1]) + Vector3.up * 1.6f);
            else if (Step == CourtyardErrand.Done)
            {
                var t = TimeSpan.FromSeconds(chapter.Stats.Seconds);
                text += $"  ·  {(int)t.TotalMinutes:00}:{t.Seconds:00}  ·  deaths {chapter.Stats.Deaths}";
                finishedRun = true;
            }
            objectives.Set(new Goal(text, target));
        }

        void Notify(string text)
        {
            notice.text = text;
            noticeLeft = 3f;
        }

        // ---------- Saves ----------

        bool CanSaveHere => ready && !pilot.IsDriving && !range.Health.IsDowned && range.Health.Hp > 0;

        /// <summary>Write the current state to a manual slot. Returns the message to show.</summary>
        public string SaveTo(int slot)
        {
            if (!CanSaveHere) return pilot.IsDriving ? "Get out of the car to save." : "You cannot save now.";
            var data = Capture(CourtyardErrand.CheckpointId(Step), 0, chapter.Stats);
            if (Write(data, slot) != StoreResult.Ok) return "Save failed.";
            chapter.Point = data;
            return "Saved to slot " + slot + ".";
        }

        /// <summary>Reload the courtyard with a slot's state. Returns a message only on failure.</summary>
        public string Load(int slot)
        {
            var info = SaveSlots.Read(SaveRoot, slot);
            return info.Data == null ? "Nothing to load." : Reload(info.Data) ? "" : "Cannot reload the courtyard.";
        }

        internal bool ContinueFromLast()
        {
            var point = chapter?.Point;
            if (point == null || point.Id == CourtyardErrand.CheckpointId(CourtyardErrand.Board)) return false;
            var data = point.Clone();
            data.Stats = chapter.Stats.Clone();
            return Reload(data);
        }

        bool Reload(CheckpointData data)
        {
            CourtyardCheckpoint.Pending = data;
            if (pilot.ReloadCourtyard()) return true;
            CourtyardCheckpoint.Pending = null;
            return false;
        }

        /// <summary>Autosave where the player stands. Keeps the last checkpoint if that is not possible.</summary>
        public void SaveOnLeave()
        {
            // An untouched new run must not replace an older game.
            if (!Persistent || !ready || (Step == CourtyardErrand.Board && !finishedRun)) return;
            if (CanSaveHere) Write(Capture(CourtyardErrand.CheckpointId(Step), 0, chapter.Stats), SaveSlots.Auto);
            else chapter.OnLeave(range.Health.IsDowned);
        }

        public void Quit()
        {
            SaveOnLeave();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void OnApplicationQuit() => SaveOnLeave();

        void OnDestroy()
        {
            if (CourtyardCheckpoint.Current == this) CourtyardCheckpoint.Current = null;
            if (chapter == null || !range || range.Health == null) return;
            range.Health.Damaged -= chapter.Damaged;
            range.Health.Downed -= chapter.Downed;
        }

        // ---------- World snapshot ----------

        bool IWorldSnapshotBridge.OpeningBlocksRetry => false;
        void IWorldSnapshotBridge.HideDownedLabel() { }

        public CheckpointData Capture(string id, int wave, ChapterStats stats)
        {
            var (yaw, pitch) = pilot.LookAngles;
            var session = range.Session;
            var data = new CheckpointData
            {
                Id = id,
                Phase = "sandbox",
                Wave = wave,
                Stats = stats.Clone(),
                FreeLayout = true,
                Position = CoreStateAxes.ToCore(pilot.WalkingController.transform.position),
                Yaw = yaw * Mathf.Deg2Rad,
                Pitch = pitch * Mathf.Deg2Rad,
                Hp = range.Health.Hp,
                Car = ToXform(pilot.Vehicle.transform),
            };
            Rounds("pm", WeaponSlot.M1911);
            Rounds("ak", WeaponSlot.AKX200);
            var selected = session.Selected;
            string name = selected == WeaponSlot.M1911 ? "pm" : selected == WeaponSlot.AKX200 ? "ak" : "";
            data.Selected = data.Inventory.ContainsKey(name) ? name : "";
            data.Extra[Slot] = (int)selected;
            var officer = range.Encounter.Officer;
            data.Extra[Officer] = officerCleared || (officer.gameObject.activeSelf && !officer.IsAlive) ? OfficerDown :
                officer.gameObject.activeSelf ? OfficerActive : OfficerAway;
            var yarik = range.Yarik;
            if (yarik)
            {
                data.Yarik = ToXform(yarik.Bird.transform);
                data.Extra[Follow] = yarik.Following ? 1 : 0;
                data.Extra[Cover] = yarik.Covering ? 1 : 0;
            }
            return data;

            void Rounds(string key, WeaponSlot weapon)
            {
                if (session.TryGetRounds(weapon, out int magazine, out int reserve))
                    data.Inventory[key] = new Vec2i(magazine, reserve);
            }
        }

        public void Restore(CheckpointData point, bool cold)
        {
            pilot.PlaceWalker(CoreStateAxes.ToUnity(point.Position), (float)point.Yaw * Mathf.Rad2Deg,
                (float)point.Pitch * Mathf.Rad2Deg);
            var (carAt, carTurn) = FromXform(point.Car);
            pilot.Vehicle.Place(carAt, carTurn);
            range.Health.Hp = point.Hp;
            Rounds("pm", WeaponSlot.M1911);
            Rounds("ak", WeaponSlot.AKX200);
            range.Session.RestoreSelected((WeaponSlot)(int)Value(Slot));
            var yarik = range.Yarik;
            if (yarik)
            {
                var (at, turn) = FromXform(point.Yarik);
                yarik.Place(at, turn.eulerAngles.y, Value(Follow) > 0, Value(Cover) > 0);
            }
            int officer = (int)Value(Officer);
            if (officer == OfficerActive) range.Encounter.AfterExit();
            else if (officer == OfficerDown)
            {
                // A downed officer does not come back on the next exit.
                officerCleared = true;
                pilot.Exited -= range.Encounter.AfterExit;
            }
            Step = Mathf.Max(CourtyardErrand.Board, CourtyardErrand.StepOf(point.Id));
            Physics.SyncTransforms();

            double Value(string key) => point.Extra.TryGetValue(key, out double v) ? v : 0;
            void Rounds(string key, WeaponSlot weapon)
            {
                if (point.Inventory.TryGetValue(key, out var rounds))
                    range.Session.RestoreRounds(weapon, rounds.X, rounds.Y);
            }
        }

        // Godot-style transform: Z mirrored against Unity, like CoreStateAxes.
        static Xform ToXform(Transform t)
        {
            var m = Matrix4x4.Rotate(t.rotation);
            return new Xform(m.m00, m.m01, -m.m02, m.m10, m.m11, -m.m12, -m.m20, -m.m21, m.m22,
                CoreStateAxes.ToCore(t.position));
        }

        static (Vector3, Quaternion) FromXform(Xform x) => (CoreStateAxes.ToUnity(x.Origin),
            Quaternion.LookRotation(new Vector3(-x.M02, -x.M12, x.M22), new Vector3(x.M01, x.M11, -x.M21)));

        // ---------- Screen ----------

        void BuildHud()
        {
            var root = new GameObject("Objective HUD", typeof(RectTransform), typeof(Canvas));
            root.transform.SetParent(transform, false);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            overlay = root.AddComponent<ObjectivesOverlayBehaviour>();
            var font = CourtyardSavePanel.Font();
            var shade = new Color(.055f, .073f, .078f, .88f);

            // Top centre: the car speed sits top left and Yarik's commands top right.
            hud = Box("Objective", root.transform, new Vector2(.5f, 1f), new Vector2(520f, 46f), shade);
            var caption = Line("Caption", hud, font, 17);
            overlay.panelRoot = hud.gameObject;
            overlay.panelRect = hud;
            overlay.captionText = caption;

            notice = Line("Notice", root.transform, font, 15);
            var line = notice.rectTransform;
            line.anchorMin = line.anchorMax = line.pivot = new Vector2(.5f, 1f);
            line.sizeDelta = new Vector2(520f, 24f);
            notice.color = new Color(.62f, .89f, .72f);

            var marker = new GameObject("Marker", typeof(RectTransform)).GetComponent<RectTransform>();
            marker.SetParent(root.transform, false);
            marker.anchorMin = marker.anchorMax = new Vector2(0f, 1f);
            marker.sizeDelta = Vector2.zero;
            var diamond = Box("Diamond", marker, new Vector2(.5f, .5f), new Vector2(12f, 12f), new Color(1f, .8f, .35f));
            diamond.localRotation = Quaternion.Euler(0f, 0f, 45f);
            var distance = Line("Distance", marker, font, 14);
            var below = distance.rectTransform;
            below.anchorMin = below.anchorMax = new Vector2(.5f, .5f);
            below.anchoredPosition = new Vector2(0f, -20f);
            below.sizeDelta = new Vector2(90f, 20f);
            overlay.markerRoot = marker.gameObject;
            overlay.markerRect = marker;
            overlay.markerDistanceText = distance;
        }

        static RectTransform Box(string name, Transform parent, Vector2 anchor, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.sizeDelta = size;
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        static Text Line(string name, Transform parent, Font font, int size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Shadow));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
            var text = go.GetComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.raycastTarget = false;
            return text;
        }

        /// <summary>A point above the car roof, so the marker does not cover the windows.</summary>
        sealed class CarTarget : IGoalTarget
        {
            readonly Transform car;
            public CarTarget(Transform car) => this.car = car;
            public bool IsValid => car;
            public Vec3 Position => CoreStateAxes.ToCore(car.position + Vector3.up * 2.1f);
        }
    }
}
