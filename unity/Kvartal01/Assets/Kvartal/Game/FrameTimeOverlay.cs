using System.IO;
using UnityEngine;

namespace Kvartal.Game
{
    [DefaultExecutionOrder(10000)]
    internal sealed class FrameTimeOverlay : MonoBehaviour
    {
        FrameTimeCapture capture;
        GUIStyle style;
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
            enabled = true;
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
            capture?.Dispose();
            capture = null;
        }

        void OnGUI()
        {
            if (capture == null || Event.current.type != EventType.Repaint || !Playing) return;
            style ??= new GUIStyle(GUI.skin.box) { wordWrap = true, alignment = TextAnchor.MiddleRight };
            style.fontSize = Mathf.Clamp(Screen.height / 60, 13, 24);
            float width = Mathf.Min(Screen.width - 24, style.fontSize * 48);
            GUI.Box(new Rect(Screen.width - width - 12, 12, width, style.fontSize * 4),
                capture.Display, style);
        }
    }
}
