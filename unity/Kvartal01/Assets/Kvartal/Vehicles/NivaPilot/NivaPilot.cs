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
        const float ExitSpeed = .15f;
        const float ViewFov = 62f; // Horizontal FOV is 94° at 16:9.
        const float CabinYawLimit = 135f;
        const float LookReturnDelay = 1.5f;   // Seconds without mouse movement while driving.
        const float LookReturnSpeed = 1f;     // m/s: a parked car keeps the free look.
        static readonly Vector3 DriverEye = new Vector3(-.411f, 1.28f, -.065f);

        [SerializeField] NivaPilotCar car;
        [SerializeField] CharacterController walker;
        [SerializeField] Camera view;
        [SerializeField] bool courtyard;
        [SerializeField] string sourceRevision = "local";

        PilotWalker onFoot;
        PilotCamera cameraRig;
        PilotDoor door;
        float yaw, pitch, noteUntil, lookIdle;
        float nextTrace;
        bool routeTrace;
        string traceRun;
        bool controlsFocused, controlsLocked, appPaused;
        int blockedFrame = -1, inputFrame = -1;
        string note;
        GUIStyle label;
        CourtyardPauseMenu pauseMenu;
        float lastBaseFov;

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
        public CharacterController WalkingController => walker;
        public (double Crouch, double Prone) WalkingStance => onFoot?.Stance ?? (0d, 0d);
        public bool ComparisonMode { get; set; }
        public bool ComparisonOpen { get; set; }
        public bool MenuPaused => pauseMenu != null && pauseMenu.Paused;
        public Vector3 PlayerPosition => Seated && car != null ? car.transform.TransformPoint(DriverEye) :
            (walker != null ? WalkerFeet : transform.position);
        // Actual horizontal displacement in meters per Update, excluding exit teleport and vehicle motion.
        public Vector3 GroundDisplacement { get; private set; }
        public float VehicleSpeed => car != null ? car.Speed : 0f; // m/s
        public int VehicleGear => car != null ? car.Gear : 0;
        public float BaseFieldOfView => pauseMenu != null && view != null
            ? pauseMenu.VerticalFov(view.aspect) : ViewFov;

        bool AllowsFootAction(bool focused, bool locked, float timeScale, int frame) =>
            !Seated && isActiveAndEnabled && walker != null && walker.enabled && walker.gameObject.activeInHierarchy &&
            view != null && view.isActiveAndEnabled && !appPaused && focused && locked && timeScale > 0f &&
            frame != blockedFrame && !Rig.Leaving;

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
        internal bool OnGround => !Seated && walker.enabled && OnFoot.OnGround;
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

        // Built on first use: tests call single methods without Start.
        PilotWalker OnFoot => onFoot ??= new PilotWalker(walker, gameObject.scene.GetPhysicsScene());
        PilotCamera Rig => cameraRig ??= new PilotCamera(view, gameObject.scene.GetPhysicsScene());
        PilotDoor Door => door ??= new PilotDoor(car, walker, gameObject.scene.GetPhysicsScene());

        public void Configure(NivaPilotCar vehicle, CharacterController player, Camera camera,
            bool sharedCourtyard = false, string revision = "local")
        {
            car = vehicle;
            walker = player;
            view = camera;
            courtyard = sharedCourtyard;
            sourceRevision = revision;
            onFoot = null;
            cameraRig = null;
            door = null;
        }

        void Start()
        {
            OnFoot.Stand(false);
            yaw = ComparisonMode ? 43f : walker.transform.eulerAngles.y;
            pitch = 9f;
            view.nearClipPlane = .035f;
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
            view.fieldOfView = lastBaseFov = BaseFieldOfView;
        }

        void OnEnable() => blockedFrame = ControlContext().Frame;

        void OnDisable()
        {
            pauseMenu?.Close();
            GroundDisplacement = Vector3.zero;
            inputFrame = -1;
            cameraRig?.CancelExit();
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
            if (DrivingCheck) CheckInput = new PilotInput(input.Move, Vector2.zero, input.Brake, false, false,
                input.Run, input.Crouch, input.Jump, false);
            if (!Seated && (!walker.enabled || !walker.gameObject.activeInHierarchy)) return;
            if (input.Interact) Interact();

            if (Seated)
            {
                if (!DrivingCheck && !paused && focused && locked && RecoverPressed()) car.Recover();
                if (!DrivingCheck && !paused && focused && locked && LightsPressed()) car.ToggleLights();
                if (input.ChangeView)
                {
                    CabinView = !CabinView;
                    yaw = pitch = 0f;
                    if (courtyard) Debug.Log($"KV-PLAYABLE CAMERA {(CabinView ? "cabin" : "exterior")}");
                }
                yaw += look.x;
                yaw = CabinView ? Mathf.Clamp(yaw, -CabinYawLimit, CabinYawLimit) : Mathf.Repeat(yaw, 360f);
                pitch = Mathf.Clamp(pitch - look.y, -23f, 28f);
                ReturnFreeLook(look, Time.deltaTime);
                car.SetControls(input.Move, input.Brake);
                return;
            }

            // Restoring timeScale later cannot recover skipped input.
            if (controlsAccepted && !paused && focused && locked) inputFrame = frame;
            yaw = Mathf.Repeat(yaw + look.x, 360f);
            pitch = Mathf.Clamp(pitch - look.y, -80f, 80f);
            GroundDisplacement = OnFoot.Step(input, yaw, Time.deltaTime);
        }

        void ReturnFreeLook(Vector2 look, float deltaSeconds)
        {
            lookIdle = look.sqrMagnitude > 0f ? 0f : lookIdle + deltaSeconds;
            if (CabinView || lookIdle < LookReturnDelay || car.Speed < LookReturnSpeed) return;
            yaw = Mathf.Repeat(Mathf.MoveTowardsAngle(yaw, 0f, 120f * deltaSeconds), 360f);
            pitch = Mathf.MoveTowards(pitch, 0f, 40f * deltaSeconds);
        }

        internal bool AtDriverDoor() => AtDriverDoor(WalkerFeet);

        internal bool AtDriverDoor(Vector3 feet) => Door.Reaches(feet);

        internal CharacterController AudioWalker => walker;

        void Interact()
        {
            if (!Seated)
            {
                if (!AtDriverDoor()) return;
                blockedFrame = ControlContext().Frame;
                Rig.CancelExit();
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
                ShowNote("Stop the car to get out");
                if (routeTrace) Debug.Log("KV-ROUTE EXIT_BLOCKED speed");
                return;
            }

            OnFoot.Stand(JumpKeyHeld());
            if (!Door.TryExit(Rig, out Vector3 feet))
            {
                ShowNote("Not enough room beside the car");
                return;
            }

            blockedFrame = ControlContext().Frame;
            Rig.BeginExit();
            car.SetDriver(false);
            Seated = CabinView = false;
            walker.transform.position = feet;
            walker.enabled = true;
            Vector3 towardCar = car.DriverDoor - feet;
            yaw = Mathf.Atan2(towardCar.x, towardCar.z) * Mathf.Rad2Deg;
            pitch = 12f;
            note = null;
            if (courtyard) Debug.Log("KV-PLAYABLE EXIT");
            Exited?.Invoke();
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
            // Leave an active weapon zoom intact unless the player changes the base view.
            float baseFov = BaseFieldOfView;
            if (!ready || baseFov != lastBaseFov) view.fieldOfView = baseFov;
            lastBaseFov = baseFov;
            ViewReady?.Invoke(ready);
        }

        void UpdateViewPose(float deltaSeconds, int frame)
        {
            if (!Seated || CabinView) Rig.ResetChase();
            if (!Seated)
                Rig.Foot(WalkerFeet + Vector3.up * OnFoot.EyeHeight, Quaternion.Euler(pitch, yaw, 0f),
                    deltaSeconds, blockedFrame == frame);
            else if (CabinView) Rig.Cabin(car.transform, DriverEye, yaw, pitch);
            else Rig.Chase(car.transform, yaw, pitch, deltaSeconds);
        }

        void TraceRoute()
        {
            if (!routeTrace || Time.unscaledTime < nextTrace) return;
            nextTrace = Time.unscaledTime + .15f;
            Vector3 player = walker.transform.position, vehicle = car.transform.position;
            string mode = !Seated ? "walk" : (CabinView ? "cabin" : "exterior");
            int near = !Seated && AtDriverDoor() ? 1 : 0;
            Debug.Log(FormattableString.Invariant(
                $"KV-ROUTE STATE run={traceRun} scene={gameObject.scene.handle} frame={Time.frameCount} mode={mode} near={near} px={player.x:F3} py={player.y:F3} pz={player.z:F3} cx={vehicle.x:F3} cy={vehicle.y:F3} cz={vehicle.z:F3} cyaw={car.transform.eulerAngles.y:F3} speed={car.Speed:F3} gear={car.Gear} pedal={car.PedalInput:F2} handbrake={(car.HandbrakeInput ? 1 : 0)} damage_ready={(car.DamageReady ? 1 : 0)} impacts={car.DamageImpacts} damage={car.DamageScore:F6} mesh={car.MeshDent:F6}{car.TraceWindshield()}{TraceInput()}"));
        }

        // Tells a key that Unity never saw from a key the pilot ignored: bits w=1, s=2, space=4.
        string TraceInput()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard keys = Keyboard.current;
            int held = keys == null ? 0 : (keys.wKey.isPressed ? 1 : 0) | (keys.sKey.isPressed ? 2 : 0) | (keys.spaceKey.isPressed ? 4 : 0);
#else
            int held = (Input.GetKey(KeyCode.W) ? 1 : 0) | (Input.GetKey(KeyCode.S) ? 2 : 0) | (Input.GetKey(KeyCode.Space) ? 4 : 0);
#endif
            var (_, focused, locked) = ControlContext();
            return FormattableString.Invariant(
                $" dt={Time.unscaledDeltaTime:F3} keys={held} focus={(focused ? 1 : 0)} lock={(locked ? 1 : 0)} menu={(pauseMenu != null && pauseMenu.Paused ? 1 : 0)}");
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

        static bool RecoverPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current?.rKey.wasPressedThisFrame == true;
#else
            return Input.GetKeyDown(KeyCode.R);
#endif
        }

        static bool LightsPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current?.lKey.wasPressedThisFrame == true;
#else
            return Input.GetKeyDown(KeyCode.L);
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
                keys.eKey.wasPressedThisFrame, keys.cKey.wasPressedThisFrame,
                keys.leftShiftKey.isPressed || keys.rightShiftKey.isPressed,
                keys.leftCtrlKey.isPressed || keys.rightCtrlKey.isPressed || keys.cKey.isPressed,
                keys.spaceKey.isPressed, keys.zKey.wasPressedThisFrame);
#else
            UpdateCursor(Input.GetMouseButtonDown(0));
            var (_, focused, locked) = ControlContext();
            accepted = focused && locked;
            if (!accepted) return PilotInput.Paused;
            Vector2 direction = new Vector2(Axis(Input.GetKey(KeyCode.D), Input.GetKey(KeyCode.A)), Axis(Input.GetKey(KeyCode.W), Input.GetKey(KeyCode.S)));
            Vector2 look = new Vector2(ReadLegacyMouseAxis("Mouse X"), ReadLegacyMouseAxis("Mouse Y")) * 3.3f;
            return new PilotInput(direction, ScaleLook(look), Input.GetKey(KeyCode.Space), Input.GetKeyDown(KeyCode.E), Input.GetKeyDown(KeyCode.C),
                Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift),
                Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) || Input.GetKey(KeyCode.C),
                Input.GetKey(KeyCode.Space), Input.GetKeyDown(KeyCode.Z));
#endif
        }

        static bool JumpKeyHeld()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current?.spaceKey.isPressed == true;
#else
            return Input.GetKey(KeyCode.Space);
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
                string camera = CabinView ? "Interior" : "Exterior";
                DrawLabel(22f, $"{car.Speed * 3.6f:0} km/h    {gear}    {camera}");
                string faults = car.Faults;
                if (faults.Length > 0) DrawLabel(56f, faults);
            }

            string help = "Click · regain control";
            if (captured)
            {
                help = "WASD · walk    Shift · run    Space · jump    Ctrl · crouch    Mouse · look";
                if (Seated) help = "WASD · drive    Space · brake    C · camera    R · repair    L · lights    E · exit";
                else if (AtDriverDoor()) help = "E · drive";
            }
            if (ComparisonMode && !Seated && captured)
                help += "    LMB  fire    F  strike    F2  compare";
            if (pauseMenu != null) help += "    Esc · pause";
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
            public readonly bool Run, Crouch, Jump, Prone; // On foot only.

            public PilotInput(Vector2 move, Vector2 look, bool brake, bool interact, bool changeView)
            {
                Move = move;
                Look = look;
                Brake = brake;
                Interact = interact;
                ChangeView = changeView;
                Run = Crouch = Jump = Prone = false;
            }

            public PilotInput(Vector2 move, Vector2 look, bool brake, bool interact, bool changeView,
                bool run, bool crouch, bool jump, bool prone) : this(move, look, brake, interact, changeView)
            {
                Run = run;
                Crouch = crouch;
                Jump = jump;
                Prone = prone;
            }
        }
    }
}
