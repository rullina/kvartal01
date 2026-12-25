using System;
using Kvartal.Contracts;
using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Kvartal.Vehicles.Pilot
{
    public sealed class NivaPilot : MonoBehaviour
    {
        const float StandingEye = 1.62f;
        const float DoorReach = 2.1f;
        const float ExitSpeed = .15f;
        const float ViewFov = 62f; // Horizontal FOV is 94° at 16:9.
        const float CabinPitch = 12f;
        const float CabinYawLimit = 135f;
        const float ExitViewSeconds = .22f;
        const float ExitViewRadius = .08f; // Clearance around the camera's near plane.
        static readonly Vector3 DriverEye = new Vector3(-.411f, 1.28f, -.065f);
        static readonly Vector3 ChaseOffset = new Vector3(2.8f, 2.2f, -4.8f);
        static readonly int ExitMask = CollisionLayers.ToUnityMask(LayerMasks.PlayerMove);

        [SerializeField] NivaPilotCar car;
        [SerializeField] CharacterController walker;
        [SerializeField] Camera view;
        [SerializeField] bool courtyard;
        [SerializeField] string sourceRevision = "local";

        readonly Collider[] occupied = new Collider[1];
        PhysicsScene physicsScene;
        float yaw, pitch, fallSpeed, noteUntil;
        float nextTrace;
        bool routeTrace;
        string traceRun;
        bool controlsFocused, controlsLocked, appPaused;
        int blockedFrame = -1, inputFrame = -1;
        Vector3 exitEye;
        Quaternion exitRotation;
        float exitBlendRemaining;
        string note;
        GUIStyle label;
        CourtyardPauseMenu pauseMenu;

        // Public interface for one player and one camera. Listeners do not set the camera pose.
        public event Action<bool> ViewReady;
        public event Action Exited;
        public bool CanUseWeapon
        {
            get
            {
                var (frame, focused, locked) = ControlContext();
                return inputFrame == frame && AllowsFootAction(focused, locked, Time.timeScale, frame);
            }
        }
        public bool IsDriving => Seated;
        public bool ComparisonMode { get; set; }
        public bool ComparisonOpen { get; set; }
        public bool MenuPaused => pauseMenu != null && pauseMenu.Paused;
        public Vector3 PlayerPosition => Seated && car != null ? car.transform.TransformPoint(DriverEye) :
            (walker != null ? WalkerFeet : transform.position);
        // Actual horizontal displacement in meters per Update, excluding exit teleport and vehicle motion.
        public Vector3 GroundDisplacement { get; private set; }
        public float VehicleSpeed => car != null ? car.Speed : 0f; // m/s
        public int VehicleGear => car != null ? car.Gear : 0;
        public float BaseFieldOfView => ViewFov; // vertical degrees

        bool AllowsFootAction(bool focused, bool locked, float timeScale, int frame) =>
            !Seated && isActiveAndEnabled && walker != null && walker.enabled && walker.gameObject.activeInHierarchy &&
            view != null && view.isActiveAndEnabled && !appPaused && focused && locked && timeScale > 0f &&
            frame != blockedFrame && exitBlendRemaining <= 0f;

        // Degrees, +X right and +Y up. Corrections from ViewReady apply to the next pose.
        // Never rotate the camera Transform independently after the event.
        public void AddLookOffset(Vector2 degrees)
        {
            if (!CanUseWeapon) return;
            yaw = Mathf.Repeat(yaw + degrees.x, 360f);
            pitch = Mathf.Clamp(pitch - degrees.y, -80f, 80f);
        }

        internal bool Seated { get; private set; }
        internal bool CabinView { get; private set; }
        internal bool Walking => walker.enabled;
        internal bool Courtyard => courtyard;
        internal string SourceRevision => sourceRevision;
        internal Vector3 WalkerFeet => walker.transform.position;
        internal Camera View => view;
        internal NivaPilotCar Car => car;
        internal CourtyardPauseMenu PauseMenu => pauseMenu;
        internal bool DrivingCheck { get; set; }
        internal PilotInput CheckInput { get; set; }
        // Substitute only external window state and frame number in EditMode.
        internal Func<(int Frame, bool Focused, bool Locked)> CheckControlContext { get; set; }
#if !ENABLE_INPUT_SYSTEM
        // Substitute only raw mouse axes. The legacy Input Manager rejects virtual devices.
        internal Func<string, float> CheckLegacyMouseAxis { get; set; }

        float ReadLegacyMouseAxis(string name) => CheckLegacyMouseAxis?.Invoke(name) ?? Input.GetAxisRaw(name);
#endif

        (int Frame, bool Focused, bool Locked) ControlContext() => CheckControlContext?.Invoke() ??
            (Time.frameCount, Application.isFocused, Cursor.lockState == CursorLockMode.Locked);

        public void Configure(NivaPilotCar vehicle, CharacterController player, Camera camera,
            bool sharedCourtyard = false, string revision = "local")
        {
            car = vehicle;
            walker = player;
            view = camera;
            courtyard = sharedCourtyard;
            sourceRevision = revision;
        }

        void Start()
        {
            physicsScene = gameObject.scene.GetPhysicsScene();
            yaw = ComparisonMode ? 43f : walker.transform.eulerAngles.y;
            pitch = 9f;
            view.nearClipPlane = .035f;
            view.fieldOfView = ViewFov;
            if (!DrivingCheck) Cursor.lockState = CursorLockMode.Locked;
            if (courtyard)
            {
                if (!DrivingCheck)
                    pauseMenu = new CourtyardPauseMenu(gameObject.scene,
                        Environment.GetEnvironmentVariable(CourtyardPauseMenu.ProfileVariable));
                routeTrace = Environment.GetEnvironmentVariable("KVARTAL_ROUTE_TRACE") == "1";
                traceRun = Environment.GetEnvironmentVariable("KVARTAL_ROUTE_RUN") ?? "-";
                if (routeTrace && traceRun != "-")
                {
                    car.BeginRouteTrace(traceRun);
                    Debug.Log($"KV-ROUTE SESSION run={traceRun} scene={gameObject.scene.handle}");
                }
                Debug.Log($"KV-PLAYABLE START mode={(DrivingCheck ? "smoke" : "normal")} scene={gameObject.scene.name} sha={sourceRevision}");
            }
        }

        void OnEnable() => blockedFrame = ControlContext().Frame;

        void OnDisable()
        {
            pauseMenu?.Close();
            GroundDisplacement = Vector3.zero;
            inputFrame = -1;
            exitBlendRemaining = 0f;
            if (view != null) view.fieldOfView = BaseFieldOfView;
            Cursor.lockState = CursorLockMode.None;
            if (pauseMenu != null) Cursor.visible = true;
        }

        void OnDestroy() => pauseMenu?.DestroyUi();

        void ObserveControlState(bool focused, bool locked)
        {
            if (focused != controlsFocused || locked != controlsLocked) blockedFrame = ControlContext().Frame;
            controlsFocused = focused;
            controlsLocked = locked;
        }

        void OnApplicationFocus(bool focused)
        {
            blockedFrame = ControlContext().Frame;
            ObserveControlState(focused, Cursor.lockState == CursorLockMode.Locked);
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) blockedFrame = ControlContext().Frame;
            appPaused = paused;
        }

        void Update()
        {
            inputFrame = -1;
            GroundDisplacement = Vector3.zero;
            var before = ControlContext();
            ObserveControlState(before.Focused, before.Locked);
            if (pauseMenu != null)
            {
                // An open comparison panel consumes Escape before the pause menu.
                if (!ComparisonOpen && !appPaused && before.Focused && EscapePressed()) pauseMenu.Escape();
                if (pauseMenu.BlocksInput(before.Frame))
                {
                    if (Seated) car.SetControls(Vector2.zero, false);
                    return;
                }
            }

            if (ComparisonOpen)
            {
                if (Seated) car.SetControls(Vector2.zero, true);
                return;
            }

            bool controlsAccepted = true;
            PilotInput input = DrivingCheck ? CheckInput : ReadControls(out controlsAccepted);
            var (frame, focused, locked) = ControlContext();
            ObserveControlState(focused, locked);
            bool paused = appPaused || Time.timeScale <= 0f;
            if (paused) input = PilotInput.Paused;
            // On capture or focus regain, the mouse may report a delta from the previous state.
            Vector2 look = !DrivingCheck && frame == blockedFrame ? Vector2.zero : input.Look;
            // Update consumes one-shot commands. Held commands persist until the next input.
            if (DrivingCheck) CheckInput = new PilotInput(input.Move, Vector2.zero, input.Brake, false, false);
            if (!Seated && (!walker.enabled || !walker.gameObject.activeInHierarchy)) return;
            if (input.Interact) Interact();

            if (Seated)
            {
                if (input.ChangeView)
                {
                    CabinView = !CabinView;
                    yaw = pitch = 0f;
                    if (courtyard) Debug.Log($"KV-PLAYABLE CAMERA {(CabinView ? "cabin" : "exterior")}");
                }
                yaw += look.x;
                yaw = CabinView ? Mathf.Clamp(yaw, -CabinYawLimit, CabinYawLimit) : Mathf.Repeat(yaw, 360f);
                pitch = Mathf.Clamp(pitch - look.y, -23f, 28f);
                car.SetControls(input.Move, input.Brake);
                return;
            }

            // Restoring timeScale later cannot recover skipped input.
            if (controlsAccepted && !paused && focused && locked) inputFrame = frame;
            yaw = Mathf.Repeat(yaw + look.x, 360f);
            pitch = Mathf.Clamp(pitch - look.y, -80f, 80f);
            fallSpeed = walker.isGrounded ? -2f : Mathf.Max(fallSpeed + Physics.gravity.y * Time.deltaTime, -30f);
            Vector2 step = Vector2.ClampMagnitude(input.Move, 1f);
            Vector3 walk = Quaternion.Euler(0f, yaw, 0f) * new Vector3(step.x, 0f, step.y) * 3.5f;
            Vector3 from = WalkerFeet;
            walker.Move((walk + Vector3.up * fallSpeed) * Time.deltaTime);
            if (walker.isGrounded) GroundDisplacement = Vector3.ProjectOnPlane(WalkerFeet - from, Vector3.up);
        }

        internal bool AtDriverDoor() => AtDriverDoor(WalkerFeet);

        internal bool AtDriverDoor(Vector3 feet)
        {
            Vector3 door = car.DriverDoor;
            Vector3 offset = feet - door;
            return Mathf.Abs(offset.y) < walker.height &&
                Vector3.Dot(offset, car.transform.right) <= .15f &&
                Vector3.ProjectOnPlane(offset, Vector3.up).sqrMagnitude <= DoorReach * DoorReach &&
                HasDoorAccess(feet, door);
        }

        internal CharacterController AudioWalker => walker;

        bool HasDoorAccess(Vector3 feet, Vector3 door)
        {
            Vector3 origin = feet + Vector3.up * (walker.height * .5f);
            Vector3 path = door - origin;
            return !physicsScene.Raycast(origin, path.normalized, path.magnitude, NivaPilotCar.RoadMask,
                QueryTriggerInteraction.Ignore);
        }

        void Interact()
        {
            if (!Seated)
            {
                if (!AtDriverDoor()) return;
                blockedFrame = ControlContext().Frame;
                exitBlendRemaining = 0f;
                car.SetDriver(true);
                walker.enabled = false;
                Seated = true;
                CabinView = false;
                note = null;
                yaw = pitch = 0f;
                if (courtyard) Debug.Log("KV-PLAYABLE ENTER");
                return;
            }

            if (car.Speed > ExitSpeed)
            {
                ShowNote("Остановите машину, чтобы выйти");
                if (routeTrace) Debug.Log("KV-ROUTE EXIT_BLOCKED speed");
                return;
            }

            if (!TryExit(-1f, out Vector3 feet) && !TryExit(1f, out feet))
            {
                ShowNote("Рядом с машиной мало места");
                return;
            }

            blockedFrame = ControlContext().Frame;
            exitEye = view.transform.position;
            exitRotation = view.transform.rotation;
            exitBlendRemaining = ExitViewSeconds;
            car.SetDriver(false);
            Seated = CabinView = false;
            walker.transform.position = feet;
            walker.enabled = true;
            fallSpeed = 0f;
            Vector3 towardCar = car.DriverDoor - feet;
            yaw = Mathf.Atan2(towardCar.x, towardCar.z) * Mathf.Rad2Deg;
            pitch = 12f;
            note = null;
            if (courtyard) Debug.Log("KV-PLAYABLE EXIT");
            Exited?.Invoke();
        }

        bool TryExit(float side, out Vector3 feet)
        {
            Vector3 probe = car.transform.TransformPoint(new Vector3(1.48f * side, 1.6f, 0f));
            feet = default;
            if (!physicsScene.Raycast(probe, Vector3.down, out RaycastHit floor, 2.5f,
                    NivaPilotCar.RoadMask, QueryTriggerInteraction.Ignore) || floor.normal.y < .7f) return false;

            feet = floor.point + Vector3.up * .035f;
            float radius = walker.radius;
            Vector3 bottom = feet + Vector3.up * radius;
            Vector3 top = feet + Vector3.up * (walker.height - radius);
            return ExitEyeClear(feet + Vector3.up * StandingEye) && HasDoorAccess(feet, car.DoorPosition(side)) &&
                physicsScene.OverlapCapsule(bottom, top, radius, occupied, ExitMask,
                QueryTriggerInteraction.Ignore) == 0;
        }

        void LateUpdate()
        {
            TraceRoute();
            var (frame, focused, locked) = ControlContext();
            if (pauseMenu != null && pauseMenu.BlocksInput(frame))
            {
                // Account for cursor capture after a UI button click. ViewReady subscribers also handle B.
                ObserveControlState(focused, locked);
                return;
            }
            UpdateViewPose(Time.deltaTime, frame);
            bool ready = CanUseWeapon;
            if (!ready) view.fieldOfView = BaseFieldOfView;
            ViewReady?.Invoke(ready);
        }

        void UpdateViewPose(float deltaSeconds, int frame)
        {
            if (!Seated)
            {
                Vector3 footEye = WalkerFeet + Vector3.up * StandingEye;
                Quaternion footRotation = Quaternion.Euler(pitch, yaw, 0f);
                if (exitBlendRemaining > 0f)
                {
                    // Check the current eye position instead of the one at the start of the exit.
                    // If an obstacle later covers the target, keep the pose and leave the action disabled.
                    if (!ExitEyeClear(footEye)) return;

                    float remaining = blockedFrame == frame ? exitBlendRemaining :
                        Mathf.Max(0f, exitBlendRemaining - Mathf.Max(0f, deltaSeconds));
                    float t = Mathf.SmoothStep(0f, 1f, 1f - remaining / ExitViewSeconds);
                    Vector3 candidate = Vector3.Lerp(exitEye, footEye, t);
                    // If an obstacle separates the poses, cut directly to the clear on-foot view.
                    // Skip the Niva's own collider. Its solid body proxy includes the driver's seat.
                    if (ExitViewPathClear(view.transform.position, candidate))
                    {
                        footEye = candidate;
                        footRotation = Quaternion.Slerp(exitRotation, footRotation, t);
                    }
                    else
                    {
                        remaining = 0f;
                    }
                    exitBlendRemaining = remaining;
                }
                view.transform.SetPositionAndRotation(footEye, footRotation);
                return;
            }

            Transform vehicle = car.transform;
            if (CabinView)
            {
                view.transform.SetPositionAndRotation(vehicle.TransformPoint(DriverEye),
                    vehicle.rotation * Quaternion.Euler(CabinPitch + pitch, yaw, 0f));
                return;
            }

            Vector3 forward = Vector3.ProjectOnPlane(vehicle.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < .01f) forward = Vector3.forward;
            Quaternion heading = Quaternion.LookRotation(forward) * Quaternion.Euler(0f, yaw, 0f);
            Vector3 focus = vehicle.position + Vector3.up * .85f;
            Vector3 offset = heading * (Quaternion.Euler(pitch, 0f, 0f) * ChaseOffset);
            Vector3 direction = offset.normalized;
            float distance = offset.magnitude;
            if (physicsScene.SphereCast(focus, .2f, direction, out RaycastHit hit, distance,
                    NivaPilotCar.RoadMask, QueryTriggerInteraction.Ignore)) distance = Mathf.Max(.25f, hit.distance - .08f);
            Vector3 eye = focus + direction * distance;
            view.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(focus + forward * .8f - eye));
        }

        bool ExitEyeClear(Vector3 eye) => physicsScene.OverlapSphere(eye, ExitViewRadius, occupied,
            NivaPilotCar.RoadMask, QueryTriggerInteraction.Ignore) == 0;

        bool ExitViewPathClear(Vector3 from, Vector3 to)
        {
            // SphereCast misses obstacles that already contain the sphere.
            if (!ExitEyeClear(from) || !ExitEyeClear(to)) return false;
            Vector3 segment = to - from;
            float distance = segment.magnitude;
            return distance <= .0001f || !physicsScene.SphereCast(from, ExitViewRadius, segment / distance,
                out _, distance, NivaPilotCar.RoadMask, QueryTriggerInteraction.Ignore);
        }

        void TraceRoute()
        {
            if (!routeTrace || Time.unscaledTime < nextTrace) return;
            nextTrace = Time.unscaledTime + .15f;
            Vector3 player = walker.transform.position, vehicle = car.transform.position;
            string mode = !Seated ? "walk" : (CabinView ? "cabin" : "exterior");
            int near = !Seated && AtDriverDoor() ? 1 : 0;
            Debug.Log(FormattableString.Invariant(
                $"KV-ROUTE STATE run={traceRun} scene={gameObject.scene.handle} frame={Time.frameCount} mode={mode} near={near} px={player.x:F3} py={player.y:F3} pz={player.z:F3} cx={vehicle.x:F3} cy={vehicle.y:F3} cz={vehicle.z:F3} cyaw={car.transform.eulerAngles.y:F3} speed={car.Speed:F3} gear={car.Gear} pedal={car.PedalInput:F2} handbrake={(car.HandbrakeInput ? 1 : 0)} damage_ready={(car.DamageReady ? 1 : 0)} impacts={car.DamageImpacts} damage={car.DamageScore:F6} mesh={car.MeshDent:F6}{car.TraceWindshield()}"));
        }

        void ShowNote(string value)
        {
            note = value;
            noteUntil = Time.unscaledTime + 2f;
        }

        static bool EscapePressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current?.escapeKey.wasPressedThisFrame == true;
#else
            return Input.GetKeyDown(KeyCode.Escape);
#endif
        }

        PilotInput ReadControls(out bool accepted)
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard keys = Keyboard.current;
            Mouse mouse = Mouse.current;
            UpdateCursor(mouse?.leftButton.wasPressedThisFrame == true);
            var (_, focused, locked) = ControlContext();
            accepted = focused && locked && keys != null;
            if (!accepted) return PilotInput.Paused;
            Vector2 direction = new Vector2(Axis(keys.dKey.isPressed, keys.aKey.isPressed), Axis(keys.wKey.isPressed, keys.sKey.isPressed));
            return new PilotInput(direction, ScaleLook((mouse?.delta.ReadValue() ?? Vector2.zero) * .18f), keys.spaceKey.isPressed,
                keys.eKey.wasPressedThisFrame, keys.cKey.wasPressedThisFrame);
#else
            UpdateCursor(Input.GetMouseButtonDown(0));
            var (_, focused, locked) = ControlContext();
            accepted = focused && locked;
            if (!accepted) return PilotInput.Paused;
            Vector2 direction = new Vector2(Axis(Input.GetKey(KeyCode.D), Input.GetKey(KeyCode.A)), Axis(Input.GetKey(KeyCode.W), Input.GetKey(KeyCode.S)));
            Vector2 look = new Vector2(ReadLegacyMouseAxis("Mouse X"), ReadLegacyMouseAxis("Mouse Y")) * 3.3f;
            return new PilotInput(direction, ScaleLook(look), Input.GetKey(KeyCode.Space), Input.GetKeyDown(KeyCode.E), Input.GetKeyDown(KeyCode.C));
#endif
        }

        void UpdateCursor(bool clicked)
        {
            if (pauseMenu == null && EscapePressed()) Cursor.lockState = CursorLockMode.None;
            else if (clicked && ControlContext().Focused) Cursor.lockState = CursorLockMode.Locked;
        }

        Vector2 ScaleLook(Vector2 look)
        {
            if (pauseMenu == null) return look;
            var (x, y) = pauseMenu.MouseFactor;
            return new Vector2(look.x * (float)x, look.y * (float)y);
        }

        static int Axis(bool positive, bool negative) => (positive ? 1 : 0) - (negative ? 1 : 0);

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || MenuPaused || ComparisonOpen) return;
            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label) { fontSize = 16, clipping = TextClipping.Clip };
                label.normal.textColor = Color.white;
                if (ComparisonMode) label.font = Resources.Load<Font>(CourtyardPauseMenu.FontResource);
            }

            float scale = Mathf.Clamp(Screen.height / 720f, .7f, 3f);
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            bool captured = DrivingCheck || Cursor.lockState == CursorLockMode.Locked;
            if (Seated)
            {
                string gear = car.Gear < 0 ? "R" : car.Gear.ToString();
                string camera = CabinView ? "Салон" : "Снаружи";
                DrawLabel(22f, $"{car.Speed * 3.6f:0} км/ч    {gear}    {camera}");
            }

            string help = "Щелчок · вернуть управление";
            if (captured)
            {
                help = "WASD · идти    Мышь · смотреть";
                if (Seated) help = "WASD · вести    Пробел · тормоз    C · камера    E · выйти";
                else if (AtDriverDoor()) help = "E · сесть за руль";
            }
            if (ComparisonMode && !Seated && captured)
                help += "    ЛКМ  огонь    F  удар    F2  сравнение";
            if (pauseMenu != null) help += "    Esc · пауза";
            if (ComparisonMode) help = help.Replace("·", "–");
            if (note != null && Time.unscaledTime < noteUntil) DrawLabel(Screen.height / scale - 80f, note);
            DrawLabel(Screen.height / scale - 48f, help);
            GUI.matrix = previous;
        }

        void DrawLabel(float y, string value)
        {
            var text = new GUIContent(value);
            float width = label.CalcSize(text).x + 22f;
            Color previous = GUI.color;
            GUI.color = new Color(.055f, .073f, .078f, .88f);
            GUI.DrawTexture(new Rect(20f, y, width, 28f), Texture2D.whiteTexture);
            GUI.color = previous;
            GUI.Label(new Rect(30f, y + 2f, width - 18f, 24f), text, label);
        }

        internal readonly struct PilotInput
        {
            public static readonly PilotInput Paused = new PilotInput(Vector2.zero, Vector2.zero, true, false, false);

            public readonly Vector2 Move, Look;
            public readonly bool Brake, Interact, ChangeView;

            public PilotInput(Vector2 move, Vector2 look, bool brake, bool interact, bool changeView)
            {
                Move = move;
                Look = look;
                Brake = brake;
                Interact = interact;
                ChangeView = changeView;
            }
        }
    }
}
