using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kvartal.DemoCompare.Host
{
    [DisallowMultipleComponent]
    public sealed class DemoCompareRoom : MonoBehaviour
    {
        public const string ScenePath = "Assets/Kvartal/DemoCompare/Host/DemoCompareRoom.unity";
        // A1/C1 reference, held identical across both selections (including a reset).
        const float VerticalFov = 55f;
        const string Preset = "Flat / базовый";
        [SerializeField] Shader roomShader = null;
        HostSelection selection;
        Func<BackendChoice, ulong, Transform, RoomLease> provider;
        Material surface;
        Camera roomCamera;
        public Camera Camera => roomCamera;
        Transform viewRoot;
        public HostSelection Selection => selection;
        public Transform SessionViews => viewRoot;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch() => LaunchIfRequested(Environment.GetCommandLineArgs());

        public static bool LaunchIfRequested(string[] args)
        {
            if (!RoomLaunch.Requested(args)) return false;
            if (SceneManager.GetActiveScene().path == ScenePath) return true;
            int index = SceneUtility.GetBuildIndexByScenePath(ScenePath);
            if (index < 0 || !Application.CanStreamedLevelBeLoaded(index))
            {
                Debug.LogError("DemoCompare: сцена не включена. Соберите отдельный Win64 через меню Kvartal/DemoCompare.");
                return false;
            }
            SceneManager.LoadScene(index, LoadSceneMode.Single);
            return true;
        }

        void Awake()
        {
            // The serialized scene owns this component; no bootstrap GameObject in other modes.
            if (!roomShader) throw new InvalidOperationException("Не назначен шейдер тестовой комнаты.");
            surface = new Material(roomShader) { color = new Color(.33f, .36f, .40f) };
            Surface("Floor", new Vector3(0, -.1f, 0), new Vector3(8, .2f, 8));
            Surface("Back", new Vector3(0, 1.5f, 4), new Vector3(8, 3, .1f));
            Surface("Left", new Vector3(-4, 1.5f, 0), new Vector3(.1f, 3, 8));
            Surface("Right", new Vector3(4, 1.5f, 0), new Vector3(.1f, 3, 8));
            var lamp = Child("Room light").gameObject.AddComponent<Light>();
            lamp.type = LightType.Directional;
            lamp.intensity = 1.3f;
            lamp.transform.localRotation = Quaternion.Euler(45, -25, 0);
            var camera = roomCamera = Child("Room camera").gameObject.AddComponent<Camera>();
            camera.transform.localPosition = new Vector3(0, 1.6f, -3.2f);
            camera.fieldOfView = VerticalFov;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.09f, .11f, .14f);
            camera.gameObject.AddComponent<AudioListener>();
            selection = new HostSelection(OpenSelected, ResetViews);
            selection.Select(BackendChoice.Arsa);
        }

        Transform Child(string label)
        {
            var node = new GameObject(label).transform;
            node.SetParent(transform, false);
            return node;
        }

        void Surface(string label, Vector3 position, Vector3 scale)
        {
            // Stationary presentation geometry only: no colliders, rigidbodies or pose solver.
            var tile = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var collider = tile.GetComponent<BoxCollider>();
            collider.enabled = false;
            Destroy(collider);
            tile.name = label;
            tile.transform.SetParent(transform, false);
            tile.transform.localPosition = position;
            tile.transform.localScale = scale;
            tile.GetComponent<MeshRenderer>().sharedMaterial = surface;
        }

        void ResetViews()
        {
            // Hide synchronously: Unity destroys objects only at the end of the frame.
            if (roomCamera)
            {
                var cameraTransform = roomCamera.transform;
                cameraTransform.localPosition = new Vector3(0, 1.6f, -3.2f);
                cameraTransform.localRotation = Quaternion.identity;
                roomCamera.fieldOfView = VerticalFov;
            }
            if (!viewRoot) return;
            viewRoot.gameObject.SetActive(false);
            Destroy(viewRoot.gameObject);
            viewRoot = null;
        }

        // Bind only from the composition root, after real adapters and their shared views exist.
        // One factory for both choices; the host verifies the identity on every returned lease.
        public void Bind(Func<BackendChoice, ulong, Transform, RoomLease> factory)
        {
            provider = factory ?? throw new ArgumentNullException(nameof(factory));
            selection.Restart();
        }

        RoomLease OpenSelected(BackendChoice backend, ulong session)
        {
            // Deliberately no fallback, including in the editor. Never report a reference
            // SHA as the runtime version of a module that was not loaded and initialized.
            if (provider != null)
            {
                viewRoot = Child("Session views");
                return provider(backend, session, viewRoot);
            }
            var dependency = backend == BackendChoice.Arsa ? "ARSA (#316)" : "Open Delirium++ (#317)";
            throw new NotSupportedException(dependency + ": адаптер ещё не подключён; SDK не загружен.");
        }

        void OnGUI()
        {
            if (selection == null) return;
            GUILayout.BeginArea(new Rect(16, 16, Mathf.Min(510, Screen.width - 32), 310), GUI.skin.box);
            GUILayout.Label("DemoCompare • тестовая комната");
            GUILayout.Label("Backend: " + (selection.Selected == BackendChoice.Arsa ? "ARSA" : "Open Delirium++"));
            GUILayout.Label("SDK SHA: " + (selection.SdkSha ?? "не подтверждён"));
            GUILayout.Label("Пресет: " + Preset);
            GUILayout.Label("Возможности: " + (selection.Capabilities ?? "недоступны"));
            if (!selection.Available) GUILayout.Label("Отказ: " + selection.Reason);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("ARSA")) selection.Select(BackendChoice.Arsa);
            if (GUILayout.Button("Open Delirium++")) selection.Select(BackendChoice.Open);
            if (GUILayout.Button("Сброс")) selection.Restart();
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        void OnDestroy()
        {
            selection?.Dispose();
            if (surface) Destroy(surface);
        }
    }
}
