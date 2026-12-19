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
        string feedback = "Контрольная точка не восстановлена. Сначала выберите станцию.";

        void Start() => MoveTo(CheckpointPreviewSlot.Start, "Старт: станция А");

        internal void GoToStationB() => MoveTo(CheckpointPreviewSlot.Second, "Станция Б");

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
                ? "Пробная точка записана: положение и направление взгляда."
                : "Пробная точка не сохранена: " + result;
            return result;
        }

        internal PreviewReadResult Restore(string root)
        {
            var result = CheckpointPreviewSlot.Read(root, out var view);
            if (result == PreviewReadResult.Ok)
                MoveTo(view, "Пробная точка восстановлена из файла.");
            else if (result == PreviewReadResult.Missing)
                feedback = "Пробной точки ещё нет. Положение камеры не изменилось.";
            else
                feedback = "Пробная точка повреждена или недоступна. Камера не перемещена.";
            return result;
        }

        void OnGUI()
        {
            float width = Mathf.Min(Screen.width - 20, 460);
            if (width <= 0) return;
            GUILayout.BeginArea(new Rect(10, 10, width, 180), GUI.skin.box);
            GUILayout.Label("Контрольная точка · пробная сцена");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Станция А")) MoveTo(CheckpointPreviewSlot.Start, "Станция А");
            if (GUILayout.Button("Станция Б")) GoToStationB();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Сохранить")) Save(Application.persistentDataPath);
            if (GUILayout.Button("Восстановить")) Restore(Application.persistentDataPath);
            GUILayout.EndHorizontal();
            GUILayout.Label(feedback);
            var e = transform.eulerAngles;
            GUILayout.Label($"Позиция {transform.position:F2}: поворот {Mathf.DeltaAngle(0, e.y):F1}°, наклон {Mathf.DeltaAngle(0, e.x):F1}°");
            GUILayout.EndArea();
        }
    }
}
#endif
