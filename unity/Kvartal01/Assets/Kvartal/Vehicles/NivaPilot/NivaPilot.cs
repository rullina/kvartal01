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
        const float DoorApproachOutset = .20f;
        const float EntryGroundClearance = .01f;
        const float ExitSpeed = .15f;
        const float ExitFloorClearance = .035f;
        const float ViewFov = 62f; // При 16:9 это 94° по горизонтали.
        const float CabinPitch = 12f;
        static readonly Vector3 DriverEye = new Vector3(-.411f, 1.215f, -.065f);
        static readonly Vector3 ChaseOffset = new Vector3(2.8f, 2.2f, -4.8f);
        static readonly int ExitMask = CollisionLayers.ToUnityMask(LayerMasks.PlayerMove);

        [SerializeField] NivaPilotCar car;
        [SerializeField] CharacterController walker;
        [SerializeField] Camera view;

        readonly Collider[] occupied = new Collider[16];
        readonly RaycastHit[] exitHits = new RaycastHit[16];
        PhysicsScene physicsScene;
        float yaw, pitch, fallSpeed, noteUntil;
        bool canEnter;
        string note;
        GUIStyle label;

        internal bool Seated { get; private set; }
        internal bool CabinView { get; private set; }
        internal bool Walking => walker.enabled;
        internal Camera View => view;
        internal NivaPilotCar Car => car;
        internal bool DrivingCheck { get; set; }
        internal PilotInput CheckInput { get; set; }

        public void Configure(NivaPilotCar vehicle, CharacterController player, Camera camera)
        {
            car = vehicle;
            walker = player;
            view = camera;
        }

        void Start()
        {
            physicsScene = gameObject.scene.GetPhysicsScene();
            yaw = walker.transform.eulerAngles.y;
            pitch = 9f;
            view.nearClipPlane = .035f;
            view.fieldOfView = ViewFov;
            if (!DrivingCheck) Cursor.lockState = CursorLockMode.Locked;
        }

        void OnDisable() => Cursor.lockState = CursorLockMode.None;

        void Update()
        {
            PilotInput input = DrivingCheck ? CheckInput : ReadControls();
            // Импульсные команды поглощаются в Update, удерживаемые живут до следующего ввода.
            if (DrivingCheck) CheckInput = new PilotInput(input.Move, Vector2.zero, input.Brake, false, false);
            canEnter = !Seated && (CanApproachDoor(-1f) || CanApproachDoor(1f));
            if (input.Interact) Interact();

            if (Seated)
            {
                if (input.ChangeView)
                {
                    CabinView = !CabinView;
                    yaw = pitch = 0f;
                }
                yaw = Mathf.Clamp(yaw + input.Look.x, -55f, 55f);
                pitch = Mathf.Clamp(pitch - input.Look.y, -23f, 28f);
                car.SetControls(input.Move, input.Brake);
                return;
            }

            yaw = Mathf.Repeat(yaw + input.Look.x, 360f);
            pitch = Mathf.Clamp(pitch - input.Look.y, -80f, 80f);
            fallSpeed = walker.isGrounded ? -2f : Mathf.Max(fallSpeed + Physics.gravity.y * Time.deltaTime, -30f);
            Vector2 step = Vector2.ClampMagnitude(input.Move, 1f);
            Vector3 walk = Quaternion.Euler(0f, yaw, 0f) * new Vector3(step.x, 0f, step.y) * 3.5f;
            walker.Move((walk + Vector3.up * fallSpeed) * Time.deltaTime);
        }

        bool CanApproachDoor(float side)
        {
            Transform vehicle = car.transform;
            Vector3 localDoor = vehicle.InverseTransformPoint(car.DriverDoor);
            Vector3 door = vehicle.TransformPoint(new Vector3(-side * localDoor.x, localDoor.y, localDoor.z));
            Vector3 offset = walker.transform.position - door;
            Vector3 planarOffset = Vector3.ProjectOnPlane(offset, Vector3.up);
            if (Mathf.Abs(offset.y) >= walker.height || planarOffset.sqrMagnitude > DoorReach * DoorReach)
                return false;

            Vector3 outward = Vector3.ProjectOnPlane(vehicle.right * side, Vector3.up).normalized;
            // С той стороны, где находится дверь, и без прохода через собственный кузов.
            float skin = Mathf.Min(walker.skinWidth, walker.radius * .5f);
            if (outward.sqrMagnitude < .01f || Vector3.Dot(planarOffset, outward) < -skin) return false;
            Vector3 travel = outward * DoorApproachOutset - planarOffset;
            float radius = walker.radius - skin;
            Vector3 bottom = walker.transform.position + Vector3.up * (walker.radius + EntryGroundClearance);
            Vector3 top = walker.transform.position + Vector3.up * (walker.height - walker.radius + EntryGroundClearance);
            Vector3 approachBottom = bottom + travel;
            Vector3 approachTop = top + travel;
            if (physicsScene.OverlapCapsule(bottom, top, radius, occupied, ExitMask, QueryTriggerInteraction.Ignore) != 0 ||
                physicsScene.OverlapCapsule(approachBottom, approachTop, radius, occupied, ExitMask,
                    QueryTriggerInteraction.Ignore) != 0) return false;

            float distance = travel.magnitude;
            if (distance > .001f && physicsScene.CapsuleCast(bottom, top, radius, travel / distance,
                    out _, distance, ExitMask, QueryTriggerInteraction.Ignore)) return false;

            // Только в створе двери свой кузов ожидаемо пересекает капсулу.
            int count = physicsScene.CapsuleCast(approachBottom, approachTop, radius, -outward, exitHits,
                DoorApproachOutset, ExitMask, QueryTriggerInteraction.Ignore);
            if (count == exitHits.Length) return false;
            for (int i = 0; i < count; i++)
                if (!IsOwnCar(exitHits[i].collider)) return false;

            Vector3 inset = outward * DoorApproachOutset;
            count = physicsScene.OverlapCapsule(approachBottom - inset, approachTop - inset, radius, occupied,
                ExitMask, QueryTriggerInteraction.Ignore);
            if (count == occupied.Length) return false;
            for (int i = 0; i < count; i++)
                if (!IsOwnCar(occupied[i])) return false;
            return true;
        }

        void Interact()
        {
            if (!Seated)
            {
                if (!canEnter) return;
                car.SetDriver(true);
                walker.enabled = false;
                Seated = true;
                CabinView = false;
                note = null;
                yaw = pitch = 0f;
                return;
            }

            if (car.Speed > ExitSpeed)
            {
                ShowNote("Остановите машину, чтобы выйти");
                return;
            }

            if (!TryExit(-1f, out Vector3 feet) && !TryExit(1f, out feet))
            {
                ShowNote("Рядом с машиной мало места");
                return;
            }

            car.SetDriver(false);
            Seated = CabinView = false;
            walker.transform.position = feet;
            walker.enabled = true;
            fallSpeed = 0f;
            Vector3 towardCar = car.DriverDoor - feet;
            yaw = Mathf.Atan2(towardCar.x, towardCar.z) * Mathf.Rad2Deg;
            pitch = 12f;
            note = null;
        }

        bool TryExit(float side, out Vector3 feet)
        {
            Vector3 probe = car.transform.TransformPoint(new Vector3(1.48f * side, 1.6f, 0f));
            feet = default;
            if (!physicsScene.Raycast(probe, Vector3.down, out RaycastHit floor, 2.5f,
                    NivaPilotCar.RoadMask, QueryTriggerInteraction.Ignore) || floor.normal.y < .7f) return false;

            Vector3 door = car.transform.TransformPoint(new Vector3(.95f * side, 0f, 0f));
            // Луч видит и верх препятствия. Нельзя сразу высадить игрока выше доступного шага.
            if (floor.point.y - door.y > walker.stepOffset + ExitFloorClearance) return false;

            feet = floor.point + Vector3.up * ExitFloorClearance;
            float radius = walker.radius;
            Vector3 bottom = feet + Vector3.up * radius;
            Vector3 top = feet + Vector3.up * (walker.height - radius);
            if (physicsScene.OverlapCapsule(bottom, top, radius, occupied, ExitMask,
                    QueryTriggerInteraction.Ignore) != 0) return false;

            // Капсула идёт от двери по высоте найденного пола. Капсула может перекрывать собственный кузов у двери.
            Vector3 travel = Vector3.ProjectOnPlane(feet - door, Vector3.up);
            Vector3 startBottom = bottom - travel;
            Vector3 startTop = top - travel;
            int count = physicsScene.OverlapCapsule(startBottom, startTop, radius, occupied, ExitMask,
                QueryTriggerInteraction.Ignore);
            // При заполнении буфера за видимыми контактами могут быть другие препятствия.
            if (count == occupied.Length) return false;
            for (int i = 0; i < count; i++)
                if (!IsOwnCar(occupied[i])) return false;

            float distance = travel.magnitude;
            if (distance <= .001f) return true;
            count = physicsScene.CapsuleCast(startBottom, startTop, radius, travel / distance, exitHits, distance,
                ExitMask, QueryTriggerInteraction.Ignore);
            if (count == exitHits.Length) return false;
            for (int i = 0; i < count; i++)
                if (!IsOwnCar(exitHits[i].collider)) return false;
            return true;
        }

        bool IsOwnCar(Collider obstacle) => obstacle != null && obstacle.transform.IsChildOf(car.transform);

        void LateUpdate()
        {
            if (!Seated)
            {
                view.transform.SetPositionAndRotation(walker.transform.position + Vector3.up * StandingEye,
                    Quaternion.Euler(pitch, yaw, 0f));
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

        void ShowNote(string value)
        {
            note = value;
            noteUntil = Time.unscaledTime + 2f;
        }

        PilotInput ReadControls()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard keys = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (keys?.escapeKey.wasPressedThisFrame == true) Cursor.lockState = CursorLockMode.None;
            if (mouse?.leftButton.wasPressedThisFrame == true && Application.isFocused) Cursor.lockState = CursorLockMode.Locked;
            if (!Application.isFocused || Cursor.lockState != CursorLockMode.Locked || keys == null) return PilotInput.Paused;
            Vector2 direction = new Vector2(Axis(keys.dKey.isPressed, keys.aKey.isPressed), Axis(keys.wKey.isPressed, keys.sKey.isPressed));
            return new PilotInput(direction, (mouse?.delta.ReadValue() ?? Vector2.zero) * .12f, keys.spaceKey.isPressed,
                keys.eKey.wasPressedThisFrame, keys.cKey.wasPressedThisFrame);
#else
            if (Input.GetKeyDown(KeyCode.Escape)) Cursor.lockState = CursorLockMode.None;
            if (Input.GetMouseButtonDown(0) && Application.isFocused) Cursor.lockState = CursorLockMode.Locked;
            if (!Application.isFocused || Cursor.lockState != CursorLockMode.Locked) return PilotInput.Paused;
            Vector2 direction = new Vector2(Axis(Input.GetKey(KeyCode.D), Input.GetKey(KeyCode.A)), Axis(Input.GetKey(KeyCode.W), Input.GetKey(KeyCode.S)));
            Vector2 look = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 2.2f;
            return new PilotInput(direction, look, Input.GetKey(KeyCode.Space), Input.GetKeyDown(KeyCode.E), Input.GetKeyDown(KeyCode.C));
#endif
        }

        static int Axis(bool positive, bool negative) => (positive ? 1 : 0) - (negative ? 1 : 0);

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label) { fontSize = 16, clipping = TextClipping.Clip };
                label.normal.textColor = Color.white;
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
                else if (canEnter) help = "E · сесть за руль";
            }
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
