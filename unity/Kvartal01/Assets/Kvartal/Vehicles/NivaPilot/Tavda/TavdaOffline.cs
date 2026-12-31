using UnityEngine;
using UnityEngine.InputSystem;

namespace Kvartal.Vehicles.Pilot
{
    public sealed class TavdaOffline : MonoBehaviour
    {
        readonly CourtyardHudLabel text = new();
        void Awake()
        {
            Time.timeScale = 0;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (Application.isBatchMode) Application.Quit(2);
        }
        void Update()
        {
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) Application.Quit(2);
        }
        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            GUI.depth = -500;
            GUI.color = new Color(.04f,.09f,.12f);
            GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);
            GUI.color = Color.white;
            var layout = CourtyardHudLayout.Current;
            text.Draw(new Rect((layout.Width - 640) * .5f, 220, 640, 160),
                "Не удалось загрузить Тавду\nПроверьте папку Tavda рядом с игрой и перезапустите её.\nEsc   Выйти",20,TextAnchor.MiddleCenter);
        }
    }
}
