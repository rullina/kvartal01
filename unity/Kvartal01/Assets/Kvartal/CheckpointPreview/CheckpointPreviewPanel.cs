#if UNITY_5_3_OR_NEWER
using System.Runtime.CompilerServices;
using Kvartal.Core.State;
using Kvartal.Core.State.UnityAdapters;
using UnityEngine;

[assembly: InternalsVisibleTo("Kvartal.CheckpointPreview.Tests")]

namespace Kvartal.CheckpointPreview
{
    [RequireComponent(typeof(Camera))]
    public sealed class CheckpointPreviewPanel : MonoBehaviour
    {
        string feedback = "Checkpoint not restored. Select a station first.";

        void Start() => MoveTo(CheckpointPreviewSlot.Start, "Start at Station A");

        internal void GoToStationB() => MoveTo(CheckpointPreviewSlot.Second, "Station B");

        void MoveTo(PreviewView view, string label)
        {
            transform.SetPositionAndRotation(CoreStateAxes.ToUnity(view.Position),
                Quaternion.Euler((float)(-view.Pitch * Mathf.Rad2Deg), (float)(-view.Yaw * Mathf.Rad2Deg), 0f));
            feedback = label;
        }

        PreviewView CurrentView()
        {
            var angles = transform.eulerAngles;
            return new PreviewView(CoreStateAxes.ToCore(transform.position),
                -Mathf.DeltaAngle(0f, angles.y) * Mathf.Deg2Rad,
                -Mathf.DeltaAngle(0f, angles.x) * Mathf.Deg2Rad);
        }

        internal StoreResult Save(string root)
        {
            var result = CheckpointPreviewSlot.Save(root, CurrentView());
            feedback = result == StoreResult.Ok
                ? "Saved test checkpoint with position and view direction."
                : "Could not save test checkpoint. " + result;
            return result;
        }

        internal PreviewReadResult Restore(string root)
        {
            var result = CheckpointPreviewSlot.Read(root, out var view);
            if (result == PreviewReadResult.Ok)
                MoveTo(view, "Loaded test checkpoint from file.");
            else if (result == PreviewReadResult.Missing)
                feedback = "No test checkpoint yet. Camera unchanged.";
            else
                feedback = "Test checkpoint corrupt or unavailable. Camera unchanged.";
            return result;
        }

        void OnGUI()
        {
            float width = Mathf.Min(Screen.width - 20, 460);
            if (width <= 0) return;
            GUILayout.BeginArea(new Rect(10, 10, width, 180), GUI.skin.box);
            GUILayout.Label("Checkpoint · test scene");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Station A")) MoveTo(CheckpointPreviewSlot.Start, "Station A");
            if (GUILayout.Button("Station B")) GoToStationB();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Save")) Save(Application.persistentDataPath);
            if (GUILayout.Button("Restore")) Restore(Application.persistentDataPath);
            GUILayout.EndHorizontal();
            GUILayout.Label(feedback);
            var e = transform.eulerAngles;
            GUILayout.Label($"Position {transform.position:F2}   Yaw {Mathf.DeltaAngle(0, e.y):F1}°   Pitch {Mathf.DeltaAngle(0, e.x):F1}°");
            GUILayout.EndArea();
        }
    }
}
#endif
