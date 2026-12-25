using System;
using System.IO;
using Kvartal.Core.Ballistics;
using Kvartal.DemoCompare.ActorView;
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
    public sealed class ArsaRoomBinding : MonoBehaviour
    {
        const int TickRate = 60;
        const double TickSeconds = 1.0 / TickRate;
        const int MaxStepsPerFrame = 4;
        // Flat Lab Shove from the checked ARSA Playground profile.
        const float ShoveStrength = 190f;
        const float OpenShoveStrength = 42f;
        const float ContactRange = 6f;
        const float PlateStrength = 62f;
        const float ExposedStrength = 44f;

        DemoCompareRoom room;
        Session active;

        void Start()
        {
            room = GetComponent<DemoCompareRoom>();
            room.Bind(OpenRoom);
        }

        RoomLease OpenRoom(BackendChoice choice, ulong generation, Transform views)
        {
            active = null;
            var session = new Session(choice, generation, room, views,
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

        void Update()
        {
            var session = active;
            if (session == null || !room.Selection.Accepts(session.Generation)) return;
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
                    if (keyboard.f1Key.wasPressedThisFrame) session.ResetActor(0);
                    if (keyboard.f2Key.wasPressedThisFrame) session.ResetActor(1);
                    if (keyboard.tabKey.wasPressedThisFrame) session.SetMenu(!session.Menu);
                    if (keyboard.escapeKey.wasPressedThisFrame) session.SetMenu(true);
                }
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
                session.PresentWeapon(Mouse.current, Keyboard.current, Time.deltaTime);
                session.Advance(Time.deltaTime);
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
            if (active == null || active.Menu || !room.Selection.Accepts(active.Generation)) return;
            var pointer = active.Grab.Active ? active.Grab.Pointer : room.Camera.pixelRect.center;
            GUI.DrawTexture(new Rect(pointer.x - 1, Screen.height - pointer.y - 1, 3, 3), Texture2D.whiteTexture);
            if (active.WeaponSelected)
                GUI.Label(new Rect(Screen.width - 260, Screen.height - 49, 244, 32), active.WeaponStatus);
            if (Time.unscaledTime < active.FeedbackUntil)
                GUI.Label(new Rect(16, Screen.height - 42, Screen.width - 32, 28), active.LastContact);
        }

        sealed class Session : IDisposable, IBulletWorld
        {
            readonly RoomActor[] actors = new RoomActor[2];
            readonly BackendChoice choice;
            readonly DemoCompareRoom room;
            readonly Transform views;
            readonly GameObject tacticalModel, civilianModel;
            InputViewPresenter input;
            RoomFirstPerson firstPerson;
            OpenSdk open;
            bool fireQueued;
            long contactSerial;
            double accumulatedTime;
            long lastSerial;
            bool disposed;

            public ulong Generation { get; }
            public bool Menu { get; private set; } = true;
            public bool WantsGrab => !Menu && input.isActiveAndEnabled && input.SelectedItem == ViewItem.Marker;
            public bool WeaponSelected => input != null && input.SelectedItem == ViewItem.Shot;
            public string WeaponStatus => !firstPerson.Ready ? "Оружие: подготовьте модели через меню Kvartal"
                : firstPerson.Reloading ? "Перезарядка…" : $"{firstPerson.Magazine} / {firstPerson.Reserve}   E — магазин";
            public RoomGrabTool Grab { get; private set; }
            public string Revision => actors[0].Revision;
            bool UsesArsa => choice == BackendChoice.Arsa;
            public string Capabilities =>
                "Tab — камера/меню · WASD — движение\nЛКМ: 1 — захват · 2 — толчок" +
                " · 3 — оружие\nПКМ — прицел · E — магазин\nR — сброс · F1/F2 — по одному";
            public string LastContact { get; private set; }
            public float FeedbackUntil { get; private set; }

            public Session(BackendChoice choice, ulong generation, DemoCompareRoom room, Transform views,
                GameObject tacticalModel, GameObject civilianModel)
            {
                this.choice = choice;
                this.room = room;
                Generation = generation;
                this.views = views;
                this.tacticalModel = tacticalModel;
                this.civilianModel = civilianModel;
            }

            public void Start(Camera camera, Action<Session, ViewIntent> contact)
            {
                if (!UsesArsa)
                {
                    var sdkPath = Environment.GetEnvironmentVariable("KV_DEMOCOMPARE_OPEN_LIBRARY");
                    if (string.IsNullOrWhiteSpace(sdkPath))
                        sdkPath = Path.Combine(Application.dataPath, "Plugins", "x86_64", OpenSdk.FileName);
                    open = new OpenSdk(sdkPath);
                    Debug.Log($"DemoCompare Open SDK {open.Version} · {open.LoadedPath} · SHA-256 {open.Sha256}");
                }
                actors[0] = OpenActor(0);
                actors[1] = OpenActor(1);
                firstPerson = new RoomFirstPerson(camera, views);
                input = views.gameObject.AddComponent<InputViewPresenter>();
                input.Begin(camera, intent => contact(this, intent), initialItem: ViewItem.Shot, roomLimit: 3.38f, showToolMarker: false);
                input.SetMenuOrPause(Menu);
                Grab = new RoomGrabTool(camera, views, input);
            }

            RoomActor OpenActor(int index) => index == 0
                ? new RoomActor(views, "Спецназ", tacticalModel, .78f, true, TickRate, open)
                : new RoomActor(views, "Гражданский", civilianModel, -.78f, false, TickRate, open);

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
                if (open) Grab.Release();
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
                var actor = FindTarget(from, direction, range, false, out _, out _, out _, out _);
                if (actor == null) return;
                if (grab) Grab.Begin(actor, from, to);
                else RoomActor.Require(actor.Shove(++contactSerial, from, to, UsesArsa ? ShoveStrength : OpenShoveStrength));
            }

            public void PresentWeapon(Mouse mouse, Keyboard keyboard, float dt)
            {
                bool usable = !Menu && WeaponSelected && mouse != null && Application.isFocused && Time.timeScale > 0f;
                var muzzle = firstPerson.Muzzle - room.Camera.transform.position;
                bool blocked = fireQueued && room.RaycastSurface(new Ray(room.Camera.transform.position, muzzle.normalized),
                    muzzle.magnitude, out _);
                firstPerson.Frame(usable, mouse != null && mouse.leftButton.isPressed,
                    mouse != null && mouse.rightButton.isPressed, keyboard != null && keyboard.eKey.isPressed,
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
                bool surface = room.RaycastSurface(new Ray(from, direction), distance, out var wall);
                float limit = surface ? wall.distance : distance;
                var actor = FindTarget(from, direction, limit, true, out var part, out var at, out var normal, out var plate);
                if (actor != null && (!surface || (at - from).sqrMagnitude < limit * limit))
                {
                    var target = new ContactTarget(() => Strike(actor, from, from + direction * limit, part, at, normal, plate));
                    hit = new BallisticHit(UnityAxes.ToCore(at), UnityAxes.ToCore(normal), target, part);
                    return true;
                }
                if (!surface) return false;
                hit = new BallisticHit(UnityAxes.ToCore(wall.point), UnityAxes.ToCore(wall.normal), null, -1);
                Describe(wall.collider.name == "Floor" ? "Пол" : "Поверхность");
                return true;
            }

            public bool TryGetPlayerPosition(out BallisticVec position)
            {
                position = default;
                return false;
            }

            void Strike(RoomActor actor, Vector3 from, Vector3 to, int part, Vector3 at, Vector3 normal, bool plate)
            {
                var reply = actor.Strike(++contactSerial, from, to, plate ? PlateStrength : ExposedStrength,
                    part, plate ? at : (Vector3?)null);
                RoomActor.Require(reply);
                var confirmed = reply.Event.Value;
                actor.ShowHit(plate ? at : actor.World(confirmed.Point.Value), normal, plate);
                NativePoseMap.TrySlot(UsesArsa ? PoseSource.Arsa : PoseSource.Open, confirmed.PartId, out var slot);
                Describe(actor.Name + " · " + (plate ? "бронеплита" : "открытая часть") + " · " + slot);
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

            RoomActor FindTarget(Vector3 from, Vector3 direction, float range, bool shot,
                out int part, out Vector3 point, out Vector3 normal, out bool plate)
            {
                part = -1;
                point = normal = default;
                plate = false;
                if (range <= 1e-6f) return null;
                var to = from + direction * range;
                float nearest = float.PositiveInfinity;
                RoomActor selected = null;
                foreach (var actor in actors)
                {
                    var reply = actor.Probe(from, to);
                    bool hasBody = reply.Status != Status.Miss;
                    if (hasBody) RoomActor.Require(reply);
                    var hit = reply.Event.GetValueOrDefault();
                    var at = hasBody ? actor.World(hit.Point.Value) : default;
                    float distance = hasBody ? Vector3.Distance(from, at) : float.PositiveInfinity;

                    // A front plate hit can precede or extend beyond the chest collider. A closer
                    // arm or other native part still occludes the surface.
                    float plateLimit = hasBody && hit.PartId != actor.PlatePart
                        ? Mathf.Min(range, distance + .003f) : range;
                    Vector3 armorPoint = default, armorNormal = default;
                    bool armorHit = shot && actor.TryPlate(from, direction, plateLimit, out armorPoint, out armorNormal);
                    if (armorHit) distance = Vector3.Distance(from, armorPoint);
                    if (distance >= nearest) continue;
                    nearest = distance;
                    selected = actor;
                    part = armorHit ? actor.PlatePart : hit.PartId;
                    point = armorHit ? armorPoint : at;
                    normal = armorHit ? armorNormal : -direction;
                    plate = armorHit;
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
                accumulatedTime = Math.Min(accumulatedTime + seconds, MaxStepsPerFrame * TickSeconds);
                int steps = (int)(accumulatedTime / TickSeconds);
                accumulatedTime -= steps * TickSeconds;
                for (int i = 0; i < steps; i++)
                {
                    foreach (var actor in actors)
                    {
                        actor.Step();
                        actor.Present();
                    }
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
                    if (input) input.End();
                    try { Grab?.Dispose(); }
                    finally { firstPerson?.Dispose(); }
                }
                finally
                {
                    try
                    {
                        try { actors[0]?.Dispose(); }
                        finally { actors[1]?.Dispose(); }
                    }
                    finally { open?.Dispose(); }
                }
            }
        }
    }
}
