using System.IO;
using Kvartal.Vehicles.Pilot;
using UnityEngine;

namespace Kvartal.Game
{
    [DefaultExecutionOrder(10000)]
    internal sealed class FrameTimeOverlay : MonoBehaviour
    {
        FrameTimeCapture capture;
        DriveTraceCapture drive;
        GUIStyle style;
        readonly GUIContent label = new GUIContent();
        Rect bounds;
        int screenWidth, screenHeight;
        bool suspended;
        bool Playing => !suspended && Application.isFocused && Time.timeScale > 0f;

        internal void Toggle(string revision)
        {
            if (capture != null)
            {
                enabled = false;
                return;
            }

            useGUILayout = false;
            suspended = false;
            capture = new FrameTimeCapture(Path.Combine(Application.persistentDataPath, "FrameTimes"),
                revision, Debug.LogWarning);
            Debug.Log("KV-FRAMES " + capture.PathLabel);
            drive = new DriveTraceCapture(capture.PathLabel, revision, Debug.LogWarning);
            if (drive.PathLabel != null)
            {
                Debug.Log("KV-DRIVE " + drive.PathLabel);
                NivaPilot.DriveTraced += RecordDrive;
            }
            enabled = true;
        }

        void RecordDrive(NivaPilot pilot, string kind, int sampleFrame, Vector2 move, bool brake, bool accepted)
        {
            if (pilot.gameObject.scene != gameObject.scene) return;
            double now = Time.realtimeSinceStartupAsDouble;
            NivaPilotCar car = pilot.ActiveCar;
            if (car == null) return;
            Vector3 position = car.transform.position;
            drive.Record(kind, Time.frameCount, sampleFrame, now * 1000d,
                Time.fixedTimeAsDouble * 1000d, Time.unscaledDeltaTime * 1000d,
                Application.isFocused, Cursor.lockState == CursorLockMode.Locked, pilot.MenuPaused,
                suspended || Time.timeScale <= 0f, pilot.IsDriving, accepted,
                move.x, move.y, brake, pilot.VehicleSpeed, position.x, position.y, position.z, car.GetInstanceID());
            if (drive.PathLabel == null) NivaPilot.DriveTraced -= RecordDrive;
        }

        void OnApplicationPause(bool paused)
        {
            suspended = paused;
            capture?.Interrupt();
        }

        void OnApplicationFocus(bool focused) => capture?.Interrupt();

        void LateUpdate() => capture?.Sample(Time.unscaledDeltaTime, Playing);

        void OnDisable()
        {
            NivaPilot.DriveTraced -= RecordDrive;
            drive?.Dispose();
            drive = null;
            capture?.Dispose();
            capture = null;
        }

        // Leave the top row for the Niva speed and the companion commands.
        internal static Rect Bounds(int width, int height, int fontSize)
        {
            float scale = Mathf.Clamp(height / 720f, .7f, 3f);
            float left = 20f * scale;
            return new Rect(left, Mathf.Max(104f, 96f * scale),
                Mathf.Min(width - 2f * left, fontSize * 48f), fontSize * 4f);
        }

        void OnGUI()
        {
            if (capture == null || Event.current.type != EventType.Repaint || !Playing) return;
            style ??= new GUIStyle(GUI.skin.box) { wordWrap = true, alignment = TextAnchor.MiddleLeft };
            if (label.text != capture.Display || screenWidth != Screen.width || screenHeight != Screen.height)
            {
                screenWidth = Screen.width;
                screenHeight = Screen.height;
                style.fontSize = Mathf.Clamp(screenHeight / 60, 13, 24);
                label.text = capture.Display;
                bounds = Bounds(screenWidth, screenHeight, style.fontSize);
                bounds.height = Mathf.Max(bounds.height, style.CalcHeight(label, bounds.width));
            }
            GUI.Box(bounds, label, style);
        }
    }
}
