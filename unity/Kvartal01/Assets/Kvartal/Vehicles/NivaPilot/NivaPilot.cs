using System;
using Kvartal.Contracts;
using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Kvartal.Vehicles.Pilot
{
    // Deliver each command before NivaPilotCar.FixedUpdate (order 0).
    [DefaultExecutionOrder(-10)]
    public sealed class NivaPilot : MonoBehaviour
    {
        const float ExitSpeed = .15f;
        const float ViewFov = 62f; // Horizontal FOV is 94° at 16:9.
        const float CabinYawLimit = 135f;
        const float LookReturnDelay = 1.5f;   // Seconds without mouse movement while driving.
        const float LookReturnSpeed = 1f;     // m/s: a parked car keeps the free look.
        Vector3 DriverEye => SeatEye?.Invoke(car) ?? new Vector3(-.411f, 1.28f, -.065f);
        internal Func<Vector3, NivaPilotCar> SeatAt { get; set; }
        internal Func<NivaPilotCar, Vector3> SeatEye { get; set; }
        public NivaPilotCar ActiveCar => Seated ? car : null;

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
        bool controlsFocused, controlsLocked, appPaused, focusPausePending;
        int blockedFrame = -1, inputFrame = -1;
        string note;
        GUIStyle label;
        CourtyardPauseMenu pauseMenu;
        float lastBaseFov;
        PilotDriveInput drive;
        bool downed, inCutscene;
        bool GameplayBlocked => downed || inCutscene || ComparisonOpen;

        public bool InCutscene
        {
            get => inCutscene;
            set
            {
                if (inCutscene && !value && !Seated && walker != null && JumpKeyHeld())
                    OnFoot.BlockHeldJump(true);
                SetGate(ref inCutscene, value);
                if (!value) PauseAfterFocusLoss();
            }
        }

        public void SetDowned(bool value) => SetGate(ref downed, value);

        void SetGate(ref bool gate, bool value)
        {
            if (gate == value) return;
            gate = value;
            blockedFrame = ControlContext().Frame;
            inputFrame = -1;
            GroundDisplacement = Vector3.zero;
            StopDrivingInput();
        }

        // Public interface for one player and one camera. Listeners do not set the camera pose.
        public event Action<bool> ViewReady;
        public event Action Exited;
        public static event Action<NivaPilot, string, int, Vector2, bool, bool> DriveTraced;
        public bool CanUseWeapon
        {
            get
            {
                var (frame, focused, locked) = ControlContext();
                return inputFrame == frame && AllowsFootAction(focused, locked, Time.timeScale, frame);
            }
        }
        public bool IsDriving => Seated;
        public bool InTavda { get; internal set; }
        public TavdaWorld District { get; internal set; }

        // Preserve this pilot, inventory and controller. Never bypass seat or cutscene locks.
        public bool Visit(Vector3 feet, float heading, float elevation = 0)
        {
            if (!CanUseWeapon || !District) return false;
            walker.enabled = false;
            walker.transform.SetPositionAndRotation(feet, Quaternion.Euler(0f, heading, 0f));
            walker.enabled = true;
            ResetWalkingMotion();
            GroundDisplacement = Vector3.zero;
            yaw = Mathf.Repeat(heading, 360);
            pitch = Mathf.Clamp(elevation, -80f, 80f);
            Physics.SyncTransforms();
            return true;
        }
        public bool ShowControlHints { get; private set; } = true;
        public CharacterController WalkingController => walker;
        public (double Crouch, double Prone) WalkingStance => onFoot?.Stance ?? (0d, 0d);
        public bool ComparisonMode { get; set; }
        public bool ComparisonOpen { get; set; }
#if KVARTAL_ONE_MAP
        public void ResumeSchool() { if (MenuPaused) pauseMenu.Escape(); }

        // One sample per locomotion tick, including the ticks bracketing a jump.
        public delegate void FootingSample(Vector3 start, Vector3 end, float yaw, float seconds,
            bool supported, bool walking);
        public event FootingSample Footing
        {
            add => OnFoot.Footing += value;
            remove { if (onFoot != null) onFoot.Footing -= value; }
        }
        public float FootSink
        {
            get => onFoot?.Sink ?? 0f;
            set { if (onFoot != null) onFoot.Sink = Mathf.Clamp(value, 0f, .02f); }
        }
#endif
        public bool MenuPaused => pauseMenu != null && pauseMenu.Paused;
        public Vector3 PlayerPosition => Seated && car != null ? car.transform.TransformPoint(DriverEye) :
            (walker != null ? onFoot?.SolePosition ?? WalkerFeet : transform.position);
        // Actual horizontal displacement in meters per Update, excluding exit teleport and vehicle motion.
        public Vector3 GroundDisplacement { get; private set; }
        public float VehicleSpeed => car != null ? car.Speed : 0f; // m/s
        public int VehicleGear => car != null ? car.Gear : 0;
        public float BaseFieldOfView => pauseMenu != null && view != null
            ? pauseMenu.VerticalFov(view.aspect) : ViewFov;

        bool AllowsFootAction(bool focused, bool locked, float timeScale, int frame) =>
            !GameplayBlocked && !MenuPaused && !Seated && isActiveAndEnabled && walker != null && walker.enabled && walker.gameObject.activeInHierarchy &&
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
            (Time.frameCount, ReplayWindow.Focused, ReplayWindow.Virtual || Cursor.lockState == CursorLockMode.Locked);

        // Built on first use: tests call single methods without Start.
        PilotWalker OnFoot => onFoot ??= new PilotWalker(walker, gameObject.scene.GetPhysicsScene());
        PilotCamera Rig => cameraRig ??= new PilotCamera(view, gameObject.scene.GetPhysicsScene());
        PilotDoor Door => door ??= new PilotDoor(car, walker, gameObject.scene.GetPhysicsScene());

        public void Configure(NivaPilotCar vehicle, CharacterController player, Camera camera,
            bool sharedCourtyard = false, string revision = "local")
        {
            if (Seated && car != null)
            {
                StopDrivingInput();
                car.SetDriver(false);
                walker.enabled = true;
            }
            Seated = CabinView = false;
            SeatAt = null;
            SeatEye = null;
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
            if (!DrivingCheck && !ReplayWindow.Virtual) Cursor.lockState = CursorLockMode.Locked;
            if (courtyard)
            {
                if (!DrivingCheck)
                    pauseMenu = new CourtyardPauseMenu(gameObject.scene,
                        Environment.GetEnvironmentVariable(CourtyardPauseMenu.ProfileVariable), InTavda);
                routeTrace = Environment.GetEnvironmentVariable("KVARTAL_ROUTE_TRACE") == "1";
                PauseAfterFocusLoss();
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
            focusPausePending = false;
            StopDrivingInput();
            pauseMenu?.Close();
            GroundDisplacement = Vector3.zero;
            inputFrame = -1;
            cameraRig?.CancelExit();
            if (view != null) view.fieldOfView = BaseFieldOfView;
            if (ReplayWindow.Virtual) return;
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
            if (ReplayWindow.Virtual) return;
            if (!focused && !DrivingCheck && isActiveAndEnabled)
            {
                StopDrivingInput();
                focusPausePending = true;
                PauseAfterFocusLoss();
            }
            blockedFrame = ControlContext().Frame;
            ObserveControlState(focused, Cursor.lockState == CursorLockMode.Locked);
        }

        void PauseAfterFocusLoss()
        {
            // Focus can arrive before Start or before the cinematic restores time and audio.
            if (District && ComparisonOpen) { focusPausePending = false; return; }
            if (!focusPausePending || pauseMenu == null || InCutscene) return;
            focusPausePending = false;
            if (!routeTrace && !DrivingCheck && !MenuPaused) pauseMenu.Escape();
        }

        void OnApplicationPause(bool paused)
        {
            blockedFrame = ControlContext().Frame;
            appPaused = paused;
            if (paused) StopDrivingInput();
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
                    if (!Seated && walker != null) OnFoot.BlockHeldJump(JumpKeyHeld());
                    // Resume blocks movement for this frame, but coasting and a held brake differ.
                    bool brake = GameplayBlocked || appPaused || (DrivingCheck ? CheckInput.Brake :
                        !before.Focused || JumpKeyHeld());
                    RejectDrive(before.Frame, brake);
                    return;
                }
            }

            if (GameplayBlocked)
            {
                RejectDrive(before.Frame);
                return;
            }

            bool controlsAccepted = true;
            PilotInput input = DrivingCheck ? CheckInput : ReadControls(out controlsAccepted);
            var (frame, focused, locked) = ControlContext();
            ObserveControlState(focused, locked);
            bool paused = appPaused || Time.timeScale <= 0f;
            if (paused) input = PilotInput.Paused;
            if (courtyard && !paused && !ComparisonMode && !DrivingCheck && controlsAccepted &&
                focused && locked && frame != blockedFrame && HintsPressed())
                ShowControlHints = !ShowControlHints;
            // On capture or focus regain, the mouse may report a delta from the previous state.
            Vector2 look = !DrivingCheck && frame == blockedFrame ? Vector2.zero : input.Look;
            // Update consumes one-shot commands. Held commands persist until the next input.
            if (DrivingCheck) CheckInput = new PilotInput(input.Move, Vector2.zero, input.Brake, false, false,
                input.Run, input.Crouch, input.Jump, false);
            if (!Seated && (!walker.enabled || !walker.gameObject.activeInHierarchy)) return;
            bool startedSeated = Seated;
            if (input.Interact) Interact();
            if (GameplayBlocked) return; // Exited can start a cinematic.
            if (!DrivingCheck && startedSeated != Seated) look = Vector2.zero;

            if (Seated)
            {
                if (paused || !controlsAccepted || !DrivingCheck && (!focused || !locked))
                {
                    RejectDrive(frame);
                    return;
                }
                if (startedSeated && !DrivingCheck && RecoverPressed())
                {
                    StopDrivingInput();
                    car.Recover();
                    note = null;
                }
                else if (startedSeated && !DrivingCheck && frame != blockedFrame && !ComparisonOpen)
                    HandleTransfer(input.Pedal.Sample != 0);
                // Scripted checks can request a cabin start. Physical C on entry was crouch.
                if ((startedSeated || DrivingCheck) && input.ChangeView)
                {
                    CabinView = !CabinView;
                    yaw = pitch = 0f;
                    if (courtyard) Debug.Log($"KV-PLAYABLE CAMERA {(CabinView ? "cabin" : "exterior")}");
                }
                yaw += look.x;
                yaw = CabinView ? Mathf.Clamp(yaw, -CabinYawLimit, CabinYawLimit) : Mathf.Repeat(yaw, 360f);
                pitch = Mathf.Clamp(pitch - look.y, -23f, 28f);
                ReturnFreeLook(look, Time.deltaTime);
                SampleDrive(frame, input);
                return;
            }

            // Restoring timeScale later cannot recover skipped input.
            if (controlsAccepted && !paused && focused && locked) inputFrame = frame;
            yaw = Mathf.Repeat(yaw + look.x, 360f);
            pitch = Mathf.Clamp(pitch - look.y, -80f, 80f);
            GroundDisplacement = OnFoot.Step(input, yaw, Time.deltaTime, controlsAccepted && !paused,
                followWalkableSlopes: InTavda);
        }

        void SampleDrive(int frame, in PilotInput input)
        {
            var sample = new Vector2(input.Steer.Sample, input.Pedal.Sample);
            bool brake = input.Brake || input.BrakePressed;
            drive.Sample(frame, input.Steer, input.Pedal, input.Brake, input.BrakePressed);
            // Keep route telemetry and externally stepped cars current between ticks.
            car.SetControls(input.Move, input.Brake, input.Pedal.Cancel);
            DriveTraced?.Invoke(this, "sample", frame, sample, brake, true);
        }

        void StopDrivingInput(bool brake = true)
        {
            bool reset = drive.Ready;
            drive = default;
            if (!Seated || car == null) return;
            car.SetControls(Vector2.zero, brake);
            if (reset) DriveTraced?.Invoke(this, "reset", -1, Vector2.zero, brake, false);
        }

        void RejectDrive(int frame, bool brake = true)
        {
            StopDrivingInput(brake);
            if (Seated) DriveTraced?.Invoke(this, "sample", frame, Vector2.zero, brake, false);
        }

        void FixedUpdate()
        {
            if (!Seated || !drive.Ready || car == null || car.ExternalClock) return;
            var (frame, focused, locked) = ControlContext();
            if (GameplayBlocked || appPaused || Time.timeScale <= 0f ||
                pauseMenu?.BlocksInput(frame) == true || !DrivingCheck && (!focused || !locked) ||
                !car.isActiveAndEnabled)
            {
                StopDrivingInput();
                return;
            }
            var move = new Vector2(drive.Steering, drive.Pedal);
            car.SetControls(move, drive.Brake, drive.BothPedals);
            DriveTraced?.Invoke(this, "apply", drive.SourceFrame, move, drive.Brake, true);
            drive.Consume();
        }

        void ReturnFreeLook(Vector2 look, float deltaSeconds)
        {
            lookIdle = look.sqrMagnitude > 0f ? 0f : lookIdle + deltaSeconds;
            if (CabinView || lookIdle < LookReturnDelay || car.Speed < LookReturnSpeed) return;
            yaw = Mathf.Repeat(Mathf.MoveTowardsAngle(yaw, 0f, 120f * deltaSeconds), 360f);
            pitch = Mathf.MoveTowards(pitch, 0f, 40f * deltaSeconds);
        }

        internal void ResetWalkingMotion() => OnFoot.Stand(true);

        internal bool AtDriverDoor() => AtDriverDoor(WalkerFeet);

        NivaPilotCar ReachableCar(Vector3 feet) =>
            SeatAt != null ? SeatAt(feet) : (Door.Reaches(feet) ? car : null);

        internal bool AtDriverDoor(Vector3 feet) => ReachableCar(feet) != null;

        internal CharacterController AudioWalker => walker;

        void Interact()
        {
            if (!Seated)
            {
                var selected = ReachableCar(WalkerFeet);
                if (selected == null) return;
                if (selected != car)
                {
                    car = selected;
                    door = null;
                    Rig.ResetChase();
                }
                blockedFrame = ControlContext().Frame;
                Rig.CancelExit();
                car.SetDriver(true);
                walker.enabled = false;
                Seated = true;
                drive = default;
                DriveTraced?.Invoke(this, "reset", -1, Vector2.zero, false, false);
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
            StopDrivingInput();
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
                Rig.Foot(OnFoot.SolePosition + Vector3.up * OnFoot.EyeHeight, Quaternion.Euler(pitch, yaw, 0f),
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

        void HandleTransfer(bool pedalPressed)
        {
            bool range = car.HasLowRange && RangePressed();
            bool center = car.HasCenterLock && CenterLockPressed();
            if (!range && !center) return;
            if (range && center)
                ShowNote(District ? "Нажимайте N и U по очереди" : "Press N and U separately");
            else if (car.Speed >= ExitSpeed)
                ShowNote(District ? "Остановитесь перед переключением" : "Stop before shifting");
            else if (car.ShiftInProgress)
                ShowNote(District ? "Идёт переключение. Повторите через мгновение" : "Shift in progress. Try again shortly");
            else if (range)
            {
                if (!car.TryToggleRange()) ShowNote(District ? "Повторите переключение" : "Retry the shift");
                else if (District) ShowNote(car.LowRange ? "Пониженная передача" : "Обычная передача");
                else ShowNote(car.LowRange ? "Low range" : "High range");
            }
            else if (pedalPressed || !car.TryToggleCenterLock())
                ShowNote(District ? "Отпустите газ и снова нажмите U" : "Release the accelerator and press U again");
            else if (District)
                ShowNote(car.CenterLocked ? "Межосевая блокировка включена" : "Межосевая блокировка выключена");
            else ShowNote(car.CenterLocked ? "Center locked" : "Center unlocked");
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

        static bool CenterLockPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current?.uKey.wasPressedThisFrame == true;
#else
            return Input.GetKeyDown(KeyCode.U);
#endif
        }

        static bool RangePressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current?.nKey.wasPressedThisFrame == true;
#else
            return Input.GetKeyDown(KeyCode.N);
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

        PilotInput ReadControls(out bool accepted)
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard keys = Keyboard.current;
            Mouse mouse = Mouse.current;
            UpdateCursor(mouse?.leftButton.wasPressedThisFrame == true);
            var (_, focused, locked) = ControlContext();
            accepted = focused && locked && keys != null;
            if (!accepted) return PilotInput.Paused;
            var steer = new PilotDriveInput.Axis(keys.dKey.isPressed, keys.aKey.isPressed,
                keys.dKey.wasPressedThisFrame, keys.aKey.wasPressedThisFrame);
            var pedal = new PilotDriveInput.Axis(keys.wKey.isPressed, keys.sKey.isPressed,
                keys.wKey.wasPressedThisFrame, keys.sKey.wasPressedThisFrame);
            return new PilotInput(steer, pedal, keys.spaceKey.wasPressedThisFrame,
                ScaleLook((mouse?.delta.ReadValue() ?? Vector2.zero) * .18f), keys.spaceKey.isPressed,
                keys.eKey.wasPressedThisFrame, keys.cKey.wasPressedThisFrame,
                keys.leftShiftKey.isPressed || keys.rightShiftKey.isPressed,
                keys.leftCtrlKey.isPressed || keys.rightCtrlKey.isPressed || keys.cKey.isPressed,
                keys.spaceKey.isPressed, keys.zKey.wasPressedThisFrame);
#else
            UpdateCursor(Input.GetMouseButtonDown(0));
            var (_, focused, locked) = ControlContext();
            accepted = focused && locked;
            if (!accepted) return PilotInput.Paused;
            var steer = new PilotDriveInput.Axis(Input.GetKey(KeyCode.D), Input.GetKey(KeyCode.A),
                Input.GetKeyDown(KeyCode.D), Input.GetKeyDown(KeyCode.A));
            var pedal = new PilotDriveInput.Axis(Input.GetKey(KeyCode.W), Input.GetKey(KeyCode.S),
                Input.GetKeyDown(KeyCode.W), Input.GetKeyDown(KeyCode.S));
            Vector2 look = new Vector2(ReadLegacyMouseAxis("Mouse X"), ReadLegacyMouseAxis("Mouse Y")) * 3.3f;
            return new PilotInput(steer, pedal, Input.GetKeyDown(KeyCode.Space),
                ScaleLook(look), Input.GetKey(KeyCode.Space), Input.GetKeyDown(KeyCode.E), Input.GetKeyDown(KeyCode.C),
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

        static bool HintsPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current?.f1Key.wasPressedThisFrame == true;
#else
            return Input.GetKeyDown(KeyCode.F1);
#endif
        }

        // F8 exercises a real unlocked cursor independently of Escape and the pause menu.
        bool RouteUnlockPressed()
        {
            if (!routeTrace || Seated || !ControlContext().Focused) return false;
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current?.f8Key.wasPressedThisFrame != true) return false;
#else
            if (!Input.GetKeyDown(KeyCode.F8)) return false;
#endif
            return Environment.GetEnvironmentVariable("KVARTAL_ROUTE_UNLOCK") == "1" &&
                Array.IndexOf(Environment.GetCommandLineArgs(), "-kvGameReplay") < 0;
        }

        void UpdateCursor(bool clicked)
        {
            if (ReplayWindow.Virtual) return;
            if ((pauseMenu == null && EscapePressed()) || RouteUnlockPressed()) Cursor.lockState = CursorLockMode.None;
            else if (clicked && ControlContext().Focused) Cursor.lockState = CursorLockMode.Locked;
        }

        Vector2 ScaleLook(Vector2 look)
        {
            if (pauseMenu == null) return look;
            var (x, y) = pauseMenu.MouseFactor;
            return new Vector2(look.x * (float)x, look.y * (float)y);
        }

        readonly GUIContent drivingLabel = new GUIContent();
        (int speed, int gear, bool low, bool locked, bool cabin, bool district) displayed;
        string speedText;

        string DrivingStatus()
        {
            var next = (Mathf.RoundToInt(car.Speed * 3.6f), car.Gear, car.LowRange,
                car.CenterLocked, CabinView, District);
            if (speedText != null && displayed == next) return speedText;
            displayed = next;
            string gear = displayed.gear < 0 ? "R" : displayed.gear.ToString();
            if (displayed.low) gear += District ? "П" : "L";
            string state = District ? (CabinView ? "Салон" : "Снаружи") : (CabinView ? "Interior" : "Exterior");
            if (displayed.locked) state = District ? "Блокировка" : "Locked";
            string units = District ? "км/ч" : "km/h";
            speedText = $"{displayed.speed} {units}  {gear}  {state}";
            return speedText;
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || MenuPaused || GameplayBlocked) return;
            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label) { fontSize = 16, clipping = TextClipping.Clip };
                label.normal.textColor = Color.white;
                if (ComparisonMode || District) label.font = Resources.Load<Font>(CourtyardPauseMenu.FontResource);
            }

            var layout = CourtyardHudLayout.Current;
            float scale = layout.Factor;
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            bool captured = DrivingCheck || ReplayWindow.Virtual || Cursor.lockState == CursorLockMode.Locked;
            if (Seated) DrawLabel(layout.HealthOrSpeed, DrivingStatus());

            bool enter = captured && !Seated && AtDriverDoor();
            string help = "Click · regain control";
            if (captured && !District)
            {
                help = "WASD · walk   Shift · run   Space · jump   Ctrl · crouch";
                if (Seated) help = "WASD · drive   Space · brake   C · camera   R · repair   E · exit" +
                    (car.HasLowRange ? "   N · range" : "") + (car.HasCenterLock ? "   U · lock" : "");
                else if (enter) help = "E · drive";
                if (courtyard && !ComparisonMode && !DrivingCheck && ShowControlHints) help += "   F1 · hints";
            }
            if (ComparisonMode && !Seated && captured)
                help += "    LMB  fire    F  strike    F2  compare";
            if (!District && pauseMenu != null) help += "    Esc · pause";
            if (ComparisonMode) help = help.Replace("·", "–");
            if (District)
            {
                help = !captured ? "Щелчок мышью   Вернуться в игру" :
                    enter ? "E   Сесть за руль" :
                    Seated ? "WASD   Ход   Пробел   Тормоз   C   Камера   E   Выход   R   Ремонт" :
                    "WASD   Шаг   Shift   Бег   Пробел   Прыжок   Ctrl   Присесть";
                if (captured && Seated && car.HasLowRange)
                    help = "WASD Ход  Пробел Тормоз  N Пониженная  C Вид  E Выход  R Ремонт";
                if (captured && Seated && car.HasCenterLock)
                    help = "WASD  Пробел Ручник  N Пониж.  U Блокировка  C Вид  E Выход  R Ремонт";
                if (captured && ShowControlHints) help += "    Esc   Меню";
                if (captured && !ShowControlHints && Seated)
                {
                    help = car.HasLowRange && car.Speed < ExitSpeed ? "E   Выход     N   Пониженная" : "E   Выход";
                    if (car.HasCenterLock && car.Speed < ExitSpeed) help += "     U   Блокировка";
                }
            }
            if (note != null && Time.unscaledTime < noteUntil) DrawLabel(layout.Note, OneMapText.Ui(note));
            if (ShowControlHints || !captured || enter || Seated)
                DrawLabel(layout.Help, !District && !ShowControlHints && captured ? (Seated ? "E · exit" : "E · drive") : help);
            GUI.matrix = previous;
        }

        void DrawLabel(Rect bounds, string value)
        {
            var text = drivingLabel;
            text.text = value;
            bounds.width = Mathf.Min(bounds.width, label.CalcSize(text).x + 22f);
            Color previous = GUI.color;
            GUI.color = new Color(.055f, .073f, .078f, .88f);
            GUI.DrawTexture(bounds, Texture2D.whiteTexture);
            GUI.color = previous;
            GUI.Label(new Rect(bounds.x + 10f, bounds.y + 2f, bounds.width - 18f, 24f), text, label);
        }

        internal readonly struct PilotInput
        {
            public static readonly PilotInput Paused = new PilotInput(Vector2.zero, Vector2.zero, true, false, false);

            public readonly Vector2 Move, Look;
            public readonly PilotDriveInput.Axis Steer, Pedal;
            public readonly bool BrakePressed;
            public readonly bool Brake, Interact, ChangeView;
            public readonly bool Run, Crouch, Jump, Prone; // On foot only.

            public PilotInput(Vector2 move, Vector2 look, bool brake, bool interact, bool changeView)
            {
                Move = move;
                Steer = new PilotDriveInput.Axis(move.x);
                Pedal = new PilotDriveInput.Axis(move.y);
                BrakePressed = false;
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

            public PilotInput(PilotDriveInput.Axis steer, PilotDriveInput.Axis pedal, bool brakePressed,
                Vector2 look, bool brake, bool interact, bool changeView, bool run, bool crouch, bool jump, bool prone)
                : this(new Vector2(steer.Held, pedal.Held), look, brake, interact, changeView, run, crouch, jump, prone)
            {
                Steer = steer;
                Pedal = pedal;
                BrakePressed = brakePressed;
            }
        }
    }
}
