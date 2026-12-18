#if UNITY_5_3_OR_NEWER
using Kvartal.Contracts;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Kvartal.Weapons.Sandbox
{
    // Isolated range: fixed firing position, free mouse look, no story or global bootstrap.
    [DefaultExecutionOrder(-100)]
    public sealed class SandboxShootingRange : MonoBehaviour
    {
        Camera view;
        Material material;

        void Awake()
        {
            var cameraObject = new GameObject("Range camera");
            cameraObject.transform.SetParent(transform, false);
            cameraObject.transform.position = new Vector3(0, 1.59f, 0);
            view = cameraObject.AddComponent<Camera>();
            view.fieldOfView = 62;
            view.nearClipPlane = 0.03f;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color(0.24f, 0.32f, 0.40f);
            cameraObject.AddComponent<AudioListener>();

            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            material = new Material(shader);
            MakeBox("Floor", new Vector3(0, -0.15f, 6), new Vector3(12, 0.3f, 18));
            MakeBox("Backstop", new Vector3(0, 2, 12), new Vector3(12, 4, 0.4f));
            var target = new GameObject("Inert target (IBulletTarget)");
            target.transform.SetParent(transform, false);
            var panel = MakeBox("Target collider", new Vector3(0, 1.59f, 6), new Vector3(1.6f, 1.6f, 0.12f), target.transform);
            var receiver = target.AddComponent<SandboxInertTarget>();
            receiver.panel = panel.GetComponent<Renderer>();
            var props = new MaterialPropertyBlock();
            props.SetColor("_BaseColor", new Color(0.18f, 0.48f, 0.85f));
            props.SetColor("_Color", new Color(0.18f, 0.48f, 0.85f));
            receiver.panel.SetPropertyBlock(props);

            var lamp = new GameObject("Range light");
            lamp.transform.SetParent(transform, false);
            lamp.transform.rotation = Quaternion.Euler(40, -30, 0);
            var light = lamp.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.5f;

            // Component is shared with the prefab. Its default root is overridden
            // because the range geometry is also under the scene bootstrap root.
            cameraObject.SetActive(false);
            var shooting = cameraObject.AddComponent<SandboxShooting>();
            shooting.aimCamera = view;
            shooting.playerRoot = cameraObject.transform;
            cameraObject.SetActive(true);
            Capture(true);
        }

        GameObject MakeBox(string name, Vector3 position, Vector3 scale, Transform parent = null)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent != null ? parent : transform, false);
            box.transform.position = position;
            box.transform.localScale = scale;
            box.layer = CollisionLayers.ToUnityLayer(CollisionLayers.World);
            box.GetComponent<Renderer>().sharedMaterial = material;
            return box;
        }

        void Update()
        {
            bool escape = false, click = false;
            Vector2 delta = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
            var mouse = Mouse.current;
            escape = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
            if (mouse != null)
            {
                click = mouse.leftButton.wasPressedThisFrame;
                delta = mouse.delta.ReadValue() * 0.12f;
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            escape = Input.GetKeyDown(KeyCode.Escape);
            click = Input.GetMouseButtonDown(0);
            delta = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 2f;
#endif
            if (escape) { Capture(false); return; }
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                if (click) Capture(true);
                return;
            }
            Vector3 angles = view.transform.localEulerAngles;
            angles.x = Mathf.Clamp(Mathf.DeltaAngle(0, angles.x) - delta.y, -80, 80);
            angles.y += delta.x;
            view.transform.localEulerAngles = angles;
        }

        static void Capture(bool capture)
        {
            Cursor.lockState = capture ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !capture;
        }

        void OnDestroy()
        {
            Capture(false);
            if (material != null) Destroy(material);
        }

        void OnGUI()
        {
            GUI.Box(new Rect(12, Screen.height - 44, 350, 32), "ЛКМ — выстрел | R — перезарядка | Esc — курсор");
        }
    }
}
#endif
