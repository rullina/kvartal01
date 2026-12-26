using System;
using System.Collections.Generic;
using System.IO;
using Kvartal.Core.Ballistics;
using Kvartal.DemoCompare.ActorView;
using Kvartal.DemoCompare.BackendArsa;
using Kvartal.DemoCompare.BackendOpen;
using Kvartal.DemoCompare.Contracts;
using Kvartal.DemoCompare.Host;
using Kvartal.DemoCompare.InputView;
using UnityEngine;
using UnityEngine.InputSystem;
using BallisticVec = Kvartal.Contracts.Vec3;
using BallisticHit = Kvartal.Contracts.RayHit;
using Kvartal.Contracts;

namespace Kvartal.DemoCompare.RoomRuntime
{
    [DisallowMultipleComponent, RequireComponent(typeof(DemoCompareRoom)), DefaultExecutionOrder(-20)]
    public sealed partial class ArsaRoomBinding : MonoBehaviour
    {
        const int TickRate = 60;
        const double TickSeconds = 1.0 / TickRate;
        const int MaxStepsPerFrame = 4;
        // A crowded arena that cannot keep up runs slow rather than in ever longer jumps.
        const int MaxArenaStepsPerFrame = 2;
        // Flat Lab Shove from the checked ARSA Playground profile.
        const float ShoveStrength = 190f;
        const float OpenShoveStrength = 42f;
        const float ContactRange = 6f;
        // One plate hit pushes hard without a knockdown on both engines (ARSA falls from about 80).
        // A burst knocks down.
        const float PlateStrength = 70f;
        // Proposed, not yet approved by the owner: vest and helmet push less than the plate, no wound.
        const float VestStrength = 50f;
        const float HelmetStrength = 35f;
        const float KnifeStrength = 40f;
        const float KnifeReach = 1.4f;
        const float ExposedStrength = 44f;

        DemoCompareRoom room;
        Session active;
        ArenaSettings settings;

        void Start()
        {
            room = GetComponent<DemoCompareRoom>();
            room.Bind(OpenRoom);
            // The unattended checks use the default settings and pick their own layouts.
            if (StartSmoke())
            {
                settings = new ArenaSettings();
                return;
            }
            settings = ArenaSettings.Load();
            room.Selection.Select(BackendChoice.Arena);
        }

        RoomLease OpenRoom(BackendChoice choice, ulong generation, Transform views)
        {
            active = null;
            var session = new Session(choice, generation, room, views, settings ?? (settings = new ArenaSettings()),
                Resources.Load<GameObject>("DemoCompareModels/Tactical"),
                Resources.Load<GameObject>("DemoCompareModels/Civilian"));
            try
            {
                session.Start(room.Camera, ApplyInput);
                var lease = new RoomLease(choice, session.Revision, session.Capabilities, session);
                active = session;
                return lease;
            }
            catch
            {
                session.Dispose();
                throw;
            }
        }

        // Frame rate and physics cost over the last half second, for the corner of the screen.
        int frames;
        float elapsed, slowest;
        long physicsAt;
        string performance = "";

        void Measure(Session session)
        {
            float seconds = Time.unscaledDeltaTime;
            frames++;
            elapsed += seconds;
            slowest = Mathf.Max(slowest, seconds);
            if (elapsed < .5f) return;
            double physics = (session.PhysicsTicks - physicsAt) * 1000.0 / System.Diagnostics.Stopwatch.Frequency / frames;
            physicsAt = session.PhysicsTicks;
            performance = $"FPS {frames / elapsed:F0} | worst {slowest * 1000f:F0} ms" +
                (session.Arena ? $" | physics {physics:F1} ms" : "");
            frames = 0;
            elapsed = slowest = 0f;
        }

        void Update()
        {
            var session = active;
            if (session == null || !room.Selection.Accepts(session.Generation)) return;
            Measure(session);
            try
            {
                var keyboard = Keyboard.current;
                if (Application.isFocused && keyboard != null)
                {
                    if (keyboard.rKey.wasPressedThisFrame)
                    {
                        room.Selection.Restart();
                        return;
                    }
                    if (session.Arena) session.ArenaKeys(keyboard);
                    else
                    {
                        if (keyboard.f1Key.wasPressedThisFrame) session.ResetActor(0);
                        if (keyboard.f2Key.wasPressedThisFrame) session.ResetActor(1);
                    }
                    if (keyboard.tabKey.wasPressedThisFrame) session.SetMenu(!session.Menu);
                    if (keyboard.escapeKey.wasPressedThisFrame) session.SetMenu(true);
                }
                session.ArenaUpdate();
            }
            catch (Exception error) { room.Selection.Fail(session.Generation, error.Message); }
        }

        void ApplyInput(Session session, ViewIntent intent)
        {
            if (!room.Selection.Accepts(session.Generation)) return;
            try { session.Apply(intent); }
            catch (Exception error) { room.Selection.Fail(session.Generation, error.Message); }
        }

        void LateUpdate()
        {
            var session = active;
            if (session == null || !room.Selection.Accepts(session.Generation)) return;
            try
            {
                if (session.Grab.Active)
                {
                    var mouse = Mouse.current;
                    if (!Application.isFocused || Time.timeScale <= 0f || !session.WantsGrab || mouse == null
                        || !mouse.leftButton.isPressed || mouse.leftButton.wasReleasedThisFrame)
                        session.Grab.Release();
                    else
                        session.Grab.UpdatePointer(mouse.delta.ReadValue());
                }
                long began = HitProfile.Start();
                session.PresentWeapon(Mouse.current, Keyboard.current, Time.deltaTime);
                session.Advance(Time.deltaTime);
                HitProfile.Max("frame", began);
                session.ArenaLate(Keyboard.current, Time.deltaTime);
                session.Grab.Draw();
            }
            catch (Exception error) { room.Selection.Fail(session.Generation, error.Message); }
        }

        void OnApplicationFocus(bool focused) { if (!focused) CancelGrab(); }
        void OnApplicationPause(bool paused) { if (paused) CancelGrab(); }
        void OnDisable() => CancelGrab();

        void CancelGrab()
        {
            var session = active;
            if (session == null || !room || !room.Selection.Accepts(session.Generation)) return;
            try { session.Grab.Release(); }
            catch (Exception error) { room.Selection.Fail(session.Generation, error.Message); }
        }

        void OnGUI()
        {
            if (active == null || !room.Selection.Accepts(active.Generation)) return;
            DemoCompareRoom.UseUiFont();
            if (active.Arena) active.ArenaGUI();
            if (performance.Length > 0) GUI.Box(new Rect(8f, Screen.height - 30f, 290f, 24f), performance);
            if (active.Menu || active.Driving) return;
            var pointer = active.Grab.Active ? active.Grab.Pointer : room.Camera.pixelRect.center;
            GUI.DrawTexture(new Rect(pointer.x - 1, Screen.height - pointer.y - 1, 3, 3), Texture2D.whiteTexture);
            if (active.WeaponSelected)
                GUI.Label(new Rect(Screen.width - 456, Screen.height - 49, 440, 32), active.WeaponStatus);
            if (Time.unscaledTime < active.FeedbackUntil)
                GUI.Label(new Rect(16, Screen.height - 58, Screen.width - 32, 28), active.LastContact);
        }

        sealed partial class Session : IDisposable, IBulletWorld
        {
            readonly List<RoomActor> actors = new List<RoomActor>();
            readonly ArenaSettings settings;
            readonly BackendChoice choice;
            readonly DemoCompareRoom room;
            readonly Transform views;
            readonly GameObject tacticalModel, civilianModel;
            InputViewPresenter input;
            RoomFirstPerson firstPerson;
            RoomHitFeedback.Shared effects;
            OpenSdk open;
            bool fireQueued;
            long contactSerial;
            double accumulatedTime;
            long lastSerial;
            bool disposed;

            public ulong Generation { get; }
            public bool Menu { get; private set; } = true;
            public bool WantsGrab => !Menu && input.isActiveAndEnabled && input.SelectedItem == ViewItem.Marker;
            public bool WeaponSelected => automated || (input != null && input.SelectedItem == ViewItem.Shot);
            public string WeaponStatus => !firstPerson.Ready ? "Prepare weapon models in the Kvartal menu"
                : firstPerson.Status;
            public RoomGrabTool Grab { get; private set; }
            public bool Arena => choice == BackendChoice.Arena;
            // Time spent stepping the fighters, in stopwatch ticks, since the session began.
            public long PhysicsTicks { get; private set; }
            public long PoseTicks { get; private set; }
            public string Revision => Arena
                ? "ARSA " + ArsaBackend.SdkRevision.Substring(0, 7) + " + Open " + OpenSdk.Revision.Substring(0, 7)
                : actors[0].Revision;
            public string Capabilities => Arena
                ? "Tab - arena settings | WASD - move | F - drive" +
                  "\nLMB: 1 - grab | 2 - push | 3/4/5 - weapons\nF1/F2 - stand up ARSA/Open | R - rebuild"
                : "Tab - camera/menu | WASD - move\nLMB: 1 - grab | 2 - push" +
                " | 3/4/5 - M1911, AKX200, knife\nRMB - aim | E - reload\nR - reset | F1/F2 - reset one actor";
            public string LastContact { get; private set; }
            public float FeedbackUntil { get; private set; }

            public Session(BackendChoice choice, ulong generation, DemoCompareRoom room, Transform views,
                ArenaSettings settings, GameObject tacticalModel, GameObject civilianModel)
            {
                this.settings = settings;
                this.choice = choice;
                this.room = room;
                Generation = generation;
                this.views = views;
                this.tacticalModel = tacticalModel;
                this.civilianModel = civilianModel;
            }

            public void Start(Camera camera, Action<Session, ViewIntent> contact)
            {
                if (choice != BackendChoice.Arsa)
                {
                    var sdkPath = Environment.GetEnvironmentVariable("KV_DEMOCOMPARE_OPEN_LIBRARY");
                    if (string.IsNullOrWhiteSpace(sdkPath))
                        sdkPath = Path.Combine(Application.dataPath, "Plugins", "x86_64", OpenSdk.FileName);
                    open = new OpenSdk(sdkPath);
                    Debug.Log($"DemoCompare Open SDK {open.Version} · {open.LoadedPath} · SHA-256 {open.Sha256}");
                }
                // Uncapped, so the frame counter shows what the computer can do.
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
                room.UseArena(Arena);
                if (Arena) camera.transform.SetPositionAndRotation(ArenaEye, ArenaLook);
                effects = new RoomHitFeedback.Shared(views, Arena);
                SpawnActors();
                BloodStyle.Viewer = camera.transform;
                RoomHitFeedback.Prewarm(camera);
                firstPerson = new RoomFirstPerson(camera, views);
                firstPerson.Stab += Stab;
                input = views.gameObject.AddComponent<InputViewPresenter>();
                BeginInput(camera, intent => contact(this, intent));
                input.SetMenuOrPause(Menu);
                Grab = new RoomGrabTool(camera, views, input);
                if (Arena) StartArena();
            }

            void BeginInput(Camera camera, Action<ViewIntent> intent) =>
                input.Begin(camera, intent, moveSpeed: Arena ? 5f : 3.5f,
                    initialItem: ViewItem.Shot, roomLimit: Arena ? DemoCompareRoom.ArenaHalf - 1f : 3.38f,
                    showToolMarker: false);

            void SpawnActors()
            {
                if (Arena) places = ArenaPlaces();
                int count = Arena ? places.Count : 2;
                for (int i = 0; i < count; i++) actors.Add(OpenActor(i));
            }

            RoomActor OpenActor(int index)
            {
                if (Arena) return OpenArenaActor(places[index]);
                var engine = choice == BackendChoice.Open ? open : null;
                return index == 0
                    ? new RoomActor(views, "Tactical", tacticalModel, new Vector3(.78f, 0f, 0f), true, TickRate, engine, effects)
                    : new RoomActor(views, "Civilian", civilianModel, new Vector3(-.78f, 0f, 0f), false, TickRate, engine, effects);
            }

            public void ResetActor(int index)
            {
                var old = actors[index];
                if (Grab.Actor == old) Grab.Release();
                actors[index] = OpenActor(index);
                old.Dispose();
                FeedbackUntil = 0f;
            }

            public void SetMenu(bool open)
            {
                Menu = open;
                room.MenuVisible = open;
                if (open)
                {
                    Grab.Release();
                    LeaveCar();
                }
                input.SetMenuOrPause(open);
            }

            public void Apply(ViewIntent intent)
            {
                long serial = checked((long)intent.Serial);
                if (serial <= lastSerial) return;
                lastSerial = serial;
                bool grab = intent.Item == ViewItem.Marker;
                if (grab && Grab.Active) return;
                if (!grab) Grab.Release();
                if (intent.Item == ViewItem.Shot)
                {
                    fireQueued = true;
                    return;
                }

                var view = intent.Pose;
                var from = new Vector3(view.X, view.Y, view.Z);
                var direction = Quaternion.Euler(view.Pitch, view.Yaw, 0f) * Vector3.forward;
                float range = grab ? RoomGrabTool.RayLength : ContactRange;
                var to = from + direction * range;
                if (Driving) return;
                var actor = FindTarget(from, direction, range);
                if (actor == null) return;
                if (grab) Grab.Begin(actor, from, to);
                else
                {
                    float strength = !Arena ? (actor.Arsa ? ShoveStrength : OpenShoveStrength)
                        : actor.Arsa ? settings.handPushArsa : settings.handPushOpen;
                    if (strength > 0f) RoomActor.Require(actor.Shove(++contactSerial, from, to, strength));
                }
            }

            public void PresentWeapon(Mouse mouse, Keyboard keyboard, float dt)
            {
                bool usable = !Driving && (automated ||
                    (!Menu && WeaponSelected && mouse != null && Application.isFocused && Time.timeScale > 0f));
                if (usable && keyboard != null)
                {
                    if (keyboard.digit3Key.wasPressedThisFrame) firstPerson.Select(RoomWeapon.Pistol);
                    if (keyboard.digit4Key.wasPressedThisFrame) firstPerson.Select(RoomWeapon.Rifle);
                    if (keyboard.digit5Key.wasPressedThisFrame) firstPerson.Select(RoomWeapon.Knife);
                }
                var muzzle = firstPerson.Muzzle - room.Camera.transform.position;
                bool blocked = fireQueued && room.RaycastSurface(new Ray(room.Camera.transform.position, muzzle.normalized),
                    muzzle.magnitude, out _);
                firstPerson.Frame(usable, automated ? autoHold : mouse != null && mouse.leftButton.isPressed,
                    !automated && mouse != null && mouse.rightButton.isPressed, keyboard != null && keyboard.eKey.isPressed,
                    fireQueued, keyboard != null && keyboard.eKey.wasPressedThisFrame, !blocked, dt);
                fireQueued = false;
            }

            public bool Raycast(BallisticVec start, BallisticVec end, bool excludePlayer, out BallisticHit hit)
            {
                var from = UnityAxes.ToUnity(start);
                var to = UnityAxes.ToUnity(end);
                var delta = to - from;
                float distance = delta.magnitude;
                hit = default;
                if (distance <= 1e-6f) return false;
                var direction = delta / distance;
                bool surface = RaycastSolid(new Ray(from, direction), distance, out var wall);
                float limit = surface ? wall.distance : distance;
                var actor = FindShot(from, direction, limit, out var skin);
                if (actor != null)
                {
                    var target = new ContactTarget(() => Strike(actor, from, from + direction * limit, skin, false));
                    hit = new BallisticHit(UnityAxes.ToCore(skin.Point), UnityAxes.ToCore(skin.Normal), target, skin.Part);
                    return true;
                }
                if (!surface) return false;
                hit = new BallisticHit(UnityAxes.ToCore(wall.point), UnityAxes.ToCore(wall.normal), null, -1);
                Describe(wall.collider.name == "Floor" ? "Floor" : "Surface");
                return true;
            }

            void Stab()
            {
                var from = room.Camera.transform.position;
                var direction = room.Camera.transform.forward;
                float reach = RaycastSolid(new Ray(from, direction), KnifeReach, out var wall)
                    ? wall.distance : KnifeReach;
                var actor = FindShot(from, direction, reach, out var skin);
                if (actor != null) Strike(actor, from, from + direction * KnifeReach, skin, true);
            }

            public bool TryGetPlayerPosition(out BallisticVec position)
            {
                position = default;
                return false;
            }

            void Strike(RoomActor actor, Vector3 from, Vector3 to, SkinHit skin, bool blade)
            {
                long began = HitProfile.Start();
                try { Land(actor, from, to, skin, blade); }
                finally { HitProfile.Add("strike", began); }
            }

            void Land(RoomActor actor, Vector3 from, Vector3 to, SkinHit skin, bool blade)
            {
                if (Arena)
                {
                    ArenaStrike(actor, from, to, skin, blade);
                    return;
                }
                // Plate and vest hits shove the whole torso; other hits act on the struck part.
                bool armored = skin.Zone != HitZone.Open;
                bool torso = !blade && armored && actor.TorsoReachable(from, skin.Point);
                bool plate = torso && skin.Zone == HitZone.Plate;
                if (torso)
                    RoomActor.Require(actor.Strike(++contactSerial, from, to,
                        plate ? PlateStrength : VestStrength, actor.PlatePart, skin.Point));
                else if (actor.TryAim(from, to, skin.Point, skin.Part, out var aimFrom, out var aimTo, out var part))
                    RoomActor.Require(actor.Strike(++contactSerial, aimFrom, aimTo,
                        blade ? KnifeStrength : armored ? HelmetStrength : ExposedStrength, part, null));
                actor.ShowHit(skin.Point, skin.Normal, plate);
                // Damage follows the visible hit, not the engine's thinner volumes, so no part has gaps.
                // Plate, vest and helmet leave no wound for now.
                int wounds = armored ? 0 : actor.Wound(skin, (to - from).normalized, !blade);
                var slot = actor.Slot(skin.Part);
                var zone = skin.Zone == HitZone.Plate ? "armor plate" : armored ? "soft armor" : "exposed";
                Describe(actor.Name + " | " + zone + " | " + slot + (armored ? " | no wound" : " | wounds: " + wounds));
            }

            sealed class ContactTarget : IBulletCollider, IBulletTarget
            {
                readonly Action strike;
                public ContactTarget(Action strike) => this.strike = strike;
                public IBulletTarget Target => this;
                public string SurfaceMeta => SurfaceKinds.Flesh;
                public bool IsVehicle => false;
                public bool BulletHit(BulletHitInfo info)
                {
                    strike();
                    info.IsTarget = true;
                    return true;
                }
            }

            RoomActor FindShot(Vector3 from, Vector3 direction, float range, out SkinHit skin)
            {
                skin = default;
                RoomActor selected = null;
                float nearest = range;
                if (range <= 1e-6f) return null;
                foreach (var actor in actors)
                {
                    if (actor.Broken || !actor.TrySkin(from, direction, nearest, out var candidate)) continue;
                    nearest = candidate.Distance;
                    selected = actor;
                    skin = candidate;
                }
                return selected;
            }

            // Hand grab and push keep using the native hit volumes.
            RoomActor FindTarget(Vector3 from, Vector3 direction, float range)
            {
                var to = from + direction * range;
                float nearest = float.PositiveInfinity;
                RoomActor selected = null;
                foreach (var actor in actors)
                {
                    if (actor.Broken) continue;
                    var reply = actor.Probe(from, to);
                    if (reply.Status == Status.Miss) continue;
                    RoomActor.Require(reply);
                    float distance = Vector3.Distance(from, actor.World(reply.Event.Value.Point.Value));
                    if (distance >= nearest) continue;
                    nearest = distance;
                    selected = actor;
                }
                return selected;
            }

            void Describe(string text)
            {
                LastContact = text;
                FeedbackUntil = Time.unscaledTime + 1.6f;
            }

            public void Advance(float seconds)
            {
                if (frozen) { accumulatedTime = 0; return; }
                accumulatedTime = Math.Min(accumulatedTime + seconds,
                    (Arena ? MaxArenaStepsPerFrame : MaxStepsPerFrame) * TickSeconds);
                int steps = (int)(accumulatedTime / TickSeconds);
                accumulatedTime -= steps * TickSeconds;
                for (int i = 0; i < steps; i++)
                {
                    Ticks++;
                    car?.Tick((float)TickSeconds);
                    StepActors();
                    firstPerson.Step((float)TickSeconds, this);
                }
                foreach (var actor in actors) actor.UpdateFeedback();
                firstPerson.PresentTraces();
            }

            public void Dispose()
            {
                if (disposed) return;
                disposed = true;
                try
                {
                    hive?.Dispose();
                    if (input) input.End();
                    try { Grab?.Dispose(); }
                    finally { firstPerson?.Dispose(); }
                }
                finally
                {
                    try { DisposeActors(); }
                    finally { effects?.Dispose(); open?.Dispose(); }
                }
            }
        }
    }
}
