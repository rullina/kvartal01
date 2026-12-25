using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Kvartal.DemoCompare.InputView
{
    // Explicitly owned by the DemoCompare entry point, never attached by a static initializer.
    [DisallowMultipleComponent]
    public sealed class InputViewPresenter : MonoBehaviour
    {
        private InputViewMode mode;
        private Camera view;
        private Action<ViewIntent> emit;
        private bool menuOrPause, capturedCursor, allowShot, showToolMarker;
        private CursorLockMode oldLock;
        private bool oldVisible;
        public ViewItem SelectedItem => mode?.Item ?? ViewItem.Marker;
        public bool MouseLookBlocked { get; set; }
        // Keeps the cursor but ignores walking, looking and tools, while the owner drives something.
        public bool Paused { get; set; }

        // D3 supplies its dedicated perspective camera and the session's command sink.
        // With either missing the mode cannot start. It does not search for a Camera/controller/backend.
        public void Begin(Camera dedicatedCamera, Action<ViewIntent> sessionInput,
            float verticalFov = InputViewMode.ReferenceVerticalFov, float moveSpeed = 3.5f, float degreesPerPixel = 0.12f, bool allowShot = true,
            ViewItem initialItem = ViewItem.Marker, float roomLimit = float.PositiveInfinity, bool showToolMarker = true)
        {
            if (mode != null) throw new InvalidOperationException("The InputView session is already running.");
            if (dedicatedCamera == null) throw new ArgumentNullException(nameof(dedicatedCamera));
            if (sessionInput == null) throw new ArgumentNullException(nameof(sessionInput));
            if (!isActiveAndEnabled || !dedicatedCamera.isActiveAndEnabled || dedicatedCamera.orthographic ||
                dedicatedCamera.usePhysicalProperties)
                throw new InvalidOperationException("Use an active perspective DemoCompare camera without physical lens overrides.");

            var pivot = dedicatedCamera.transform;
            var position = pivot.position;
            var angles = pivot.eulerAngles;
            mode = new InputViewMode(new ViewPose {
                X = position.x, Y = position.y, Z = position.z, Yaw = angles.y,
                Pitch = Mathf.DeltaAngle(0, angles.x), VerticalFov = verticalFov
            }, moveSpeed, degreesPerPixel, initialItem, roomLimit);
            this.allowShot = allowShot;
            this.showToolMarker = showToolMarker;
            view = dedicatedCamera;
            emit = sessionInput;
            menuOrPause = false;
            ApplyPose();
        }

        // Call on transitions, even if a pause/menu opens and closes between rendered frames.
        public void SetMenuOrPause(bool blocked)
        {
            if (mode == null || blocked == menuOrPause) return;
            menuOrPause = blocked;
            mode.Disarm();
            if (blocked) ReleaseCursor();
        }

        public void End()
        {
            ReleaseCursor();
            MouseLookBlocked = false;
            Paused = false;
            mode = null;
            emit = null;
            view = null;
        }

        private void OnDisable() => End();

        private void OnApplicationFocus(bool focused)
        {
            mode?.Disarm();
            if (!focused) ReleaseCursor();
        }

        private void OnApplicationPause(bool paused)
        {
            mode?.Disarm();
            if (paused) ReleaseCursor();
        }

        private void Update()
        {
            if (mode == null) return;
            if (view == null || !view.isActiveAndEnabled) { End(); return; }

            var kb = Keyboard.current;
            var mouse = Mouse.current;
            bool blocked = menuOrPause || !Application.isFocused || Time.timeScale <= 0f || mouse == null;
            if (blocked) ReleaseCursor();
            else if (!capturedCursor)
            {
                oldLock = Cursor.lockState;
                oldVisible = Cursor.visible;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                capturedCursor = true;
            }

            var delta = !blocked && !MouseLookBlocked && !Paused ? mouse.delta.ReadValue() : Vector2.zero;
            var intent = mode.Sample(new ViewFrame {
                Side = kb == null ? 0f : Axis(kb.dKey.isPressed, kb.aKey.isPressed),
                Forward = kb == null ? 0f : Axis(kb.wKey.isPressed, kb.sKey.isPressed),
                LookX = delta.x, LookY = delta.y, Seconds = Time.unscaledDeltaTime,
                Select = kb != null && kb.digit1Key.wasPressedThisFrame ? (ViewItem?)ViewItem.Marker :
                         kb != null && kb.digit2Key.wasPressedThisFrame ? (ViewItem?)ViewItem.Probe :
                         allowShot && kb != null && (kb.digit3Key.wasPressedThisFrame || kb.digit4Key.wasPressedThisFrame ||
                                                   kb.digit5Key.wasPressedThisFrame) ? (ViewItem?)ViewItem.Shot : null,
                Pressed = mouse != null && mouse.leftButton.wasPressedThisFrame,
                Held = mouse != null && mouse.leftButton.isPressed, Blocked = blocked || Paused
            });
            ApplyPose();
            if (intent.HasValue) emit(intent.Value);
        }

        private static float Axis(bool plus, bool minus) => (plus ? 1f : 0f) - (minus ? 1f : 0f);

        private void ApplyPose()
        {
            if (Paused) return; // whoever paused the view moves the camera
            var p = mode.Pose;
            view.fieldOfView = p.VerticalFov;
            view.transform.SetPositionAndRotation(new Vector3(p.X, p.Y, p.Z), Quaternion.Euler(p.Pitch, p.Yaw, 0f));
        }

        private void ReleaseCursor()
        {
            if (!capturedCursor) return;
            Cursor.lockState = oldLock;
            Cursor.visible = oldVisible;
            capturedCursor = false;
        }

        // Original screen-space geometry only. Neither marker is a contact or hit indicator.
        private void OnGUI()
        {
            if (!showToolMarker || mode == null || view == null || menuOrPause || Event.current.type != EventType.Repaint) return;
            var vp = view.pixelRect;
            var box = new Rect(vp.x, Screen.height - vp.yMax, vp.width, vp.height);
            if (box.width < 1 || box.height < 1) return;
            GUI.BeginGroup(box);
            var color = GUI.color;
            try
            {
                float unit = Mathf.Clamp(box.height / 85f, 3f, 12f);
                float x = box.width * 0.74f, y = box.height * 0.80f;
                bool marker = mode.Item == ViewItem.Marker;
                GUI.color = marker ? new Color(0.30f, 0.91f, 0.95f) :
                    mode.Item == ViewItem.Shot ? new Color(.98f, .67f, .55f) : new Color(1f, 0.76f, 0.36f);
                Bar(x, y, unit * 5f, unit);
                Bar(x, y + unit, unit, unit * (marker ? 3f : 5f));
                if (marker) Bar(x + unit * 4f, y + unit, unit, unit * 3f);
                else Bar(x, y + unit * 3f, unit * 3f, unit);
            }
            finally { GUI.color = color; GUI.EndGroup(); }
        }

        private static void Bar(float x, float y, float w, float h) =>
            GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
    }
}
