using System;
using System.Collections.Generic;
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
        static readonly Vector3 StartPosition = new Vector3(0, 1.38f, 2.95f);
        static readonly Quaternion StartRotation = Quaternion.Euler(9, 180, 0);
        const string Preset = "Flat / Default";
        [SerializeField] Shader roomShader = null;
        [SerializeField] Material concrete = null;
        public const float ArenaHalf = 30f;
        // Kvartal.World: what the car's wheels may stand on.
        const int WorldLayer = 8;
        readonly List<BoxCollider> surfaces = new List<BoxCollider>(6);
        readonly List<GameObject> roomTiles = new List<GameObject>(6), arenaTiles = new List<GameObject>(5);
        Material arenaSurface;
        HostSelection selection;
        Func<BackendChoice, ulong, Transform, RoomLease> provider;
        Material surface;
        Light lamp;
        Camera roomCamera;
        public Camera Camera => roomCamera;
        public bool MenuVisible { get; set; } = true;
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
                Debug.LogError("DemoCompare: Scene missing from build. Use Kvartal/DemoCompare/Build Standalone Win64.");
                return false;
            }
            SceneManager.LoadScene(index, LoadSceneMode.Single);
            return true;
        }

        void Awake()
        {
            // The serialized scene owns this component; no bootstrap GameObject in other modes.
            if (!roomShader) throw new InvalidOperationException("Assign the test room shader.");
            surface = concrete ? new Material(concrete) : new Material(roomShader);
            surface.color = new Color(.46f, .48f, .49f);
            Surface("Floor", new Vector3(0, -.1f, 0), new Vector3(8, .2f, 8));
            Surface("Back", new Vector3(0, 1.5f, -4), new Vector3(8, 3, .1f));
            Surface("Left", new Vector3(-4, 1.5f, 0), new Vector3(.1f, 3, 8));
            Surface("Right", new Vector3(4, 1.5f, 0), new Vector3(.1f, 3, 8));
            Surface("Front", new Vector3(0, 1.5f, 4), new Vector3(8, 3, .1f));
            Surface("Ceiling", new Vector3(0, 3.05f, 0), new Vector3(8, .1f, 8));
            lamp = Child("Room light").gameObject.AddComponent<Light>();
            lamp.type = LightType.Directional;
            lamp.intensity = 1.55f;
            lamp.shadows = LightShadows.Soft;
            lamp.transform.localRotation = Quaternion.Euler(45, 155, 0);
            var fill = Child("Range fill").gameObject.AddComponent<Light>();
            fill.type = LightType.Point;
            fill.transform.localPosition = new Vector3(-2.1f, 2.4f, 1.7f);
            fill.color = new Color(.68f, .80f, 1f);
            fill.intensity = 1.65f;
            fill.range = 7f;
            var camera = roomCamera = Child("Room camera").gameObject.AddComponent<Camera>();
            camera.transform.SetLocalPositionAndRotation(StartPosition, StartRotation);
            camera.fieldOfView = VerticalFov;
            camera.nearClipPlane = .05f;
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

        public void SetDynamicShadows(bool enabled)
        {
            var mode = enabled ? LightShadows.Soft : LightShadows.None;
            if (lamp.shadows != mode) lamp.shadows = mode;
        }

        // The closed two-fighter room, or the open arena with low walls.
        public void UseArena(bool arena)
        {
            if (!arena) SetDynamicShadows(true);
            if (arena && arenaTiles.Count == 0)
            {
                float side = ArenaHalf * 2f;
                arenaSurface = new Material(surface) { mainTextureScale = new Vector2(8f, 8f) };
                var room = surface;
                surface = arenaSurface;
                Surface("Floor", new Vector3(0, -.1f, 0), new Vector3(side, .2f, side), arenaTiles);
                Surface("Back", new Vector3(0, 1f, -ArenaHalf), new Vector3(side, 2, .2f), arenaTiles);
                Surface("Left", new Vector3(-ArenaHalf, 1f, 0), new Vector3(.2f, 2, side), arenaTiles);
                Surface("Right", new Vector3(ArenaHalf, 1f, 0), new Vector3(.2f, 2, side), arenaTiles);
                Surface("Front", new Vector3(0, 1f, ArenaHalf), new Vector3(side, 2, .2f), arenaTiles);
                surface = room;
            }
            foreach (var tile in roomTiles) tile.SetActive(!arena);
            foreach (var tile in arenaTiles) tile.SetActive(arena);
        }

        void Surface(string label, Vector3 position, Vector3 scale, List<GameObject> set = null)
        {
            var tile = GameObject.CreatePrimitive(PrimitiveType.Cube);
            // Room geometry receives projectile traces. Both character solvers still own their floors.
            surfaces.Add(tile.GetComponent<BoxCollider>());
            (set ?? roomTiles).Add(tile);
            tile.layer = WorldLayer;
            tile.name = label;
            tile.transform.SetParent(transform, false);
            tile.transform.localPosition = position;
            tile.transform.localScale = scale;
            var mesh = tile.GetComponent<MeshRenderer>();
            mesh.sharedMaterial = surface;
            mesh.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        public bool RaycastSurface(Ray ray, float limit, out RaycastHit nearest)
        {
            nearest = default;
            bool found = false;
            foreach (var shape in surfaces)
            {
                if (!shape.gameObject.activeSelf || !shape.Raycast(ray, out var hit, limit)) continue;
                limit = hit.distance;
                nearest = hit;
                found = true;
            }
            return found;
        }

        void ResetViews()
        {
            MenuVisible = true;
            // Hide synchronously: Unity destroys objects only at the end of the frame.
            if (roomCamera)
            {
                var cameraTransform = roomCamera.transform;
                cameraTransform.SetLocalPositionAndRotation(StartPosition, StartRotation);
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
            throw new NotSupportedException(dependency + ": No adapter is connected. The SDK was not loaded.");
        }

        static Font uiFont;

        // The built-in font takes its glyphs from the system; this one ships with the player.
        // It lacks the middle dot and dashes, so UI strings here stay with ASCII punctuation.
        public static void UseUiFont()
        {
            if (!uiFont) uiFont = Resources.Load<Font>("KvartalPauseFont");
            if (!uiFont) return;
            GUI.skin.font = uiFont;
            GUI.skin.label.fontSize = GUI.skin.button.fontSize = GUI.skin.box.fontSize = GUI.skin.toggle.fontSize = 13;
        }

        void OnGUI()
        {
            if (selection == null || !MenuVisible) return;
            UseUiFont();
            GUILayout.BeginArea(new Rect(16, 16, Mathf.Min(390, Screen.width - 32), 236), GUI.skin.box);
            GUILayout.Label("DemoCompare - Test room");
            GUILayout.Label("Backend: " + (selection.Selected == BackendChoice.Arsa ? "ARSA"
                : selection.Selected == BackendChoice.Open ? "Open Delirium++" : "Arena: ARSA + Open Delirium++"));
            GUILayout.Label("SDK SHA: " + (selection.SdkSha ?? "unverified"));
            GUILayout.Label("Preset: " + Preset);
            GUILayout.Label("Controls: " + (selection.Capabilities ?? "unavailable"));
            if (!selection.Available) GUILayout.Label("Error: " + selection.Reason);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Arena")) selection.Select(BackendChoice.Arena);
            if (GUILayout.Button("ARSA")) selection.Select(BackendChoice.Arsa);
            if (GUILayout.Button("Open Delirium++")) selection.Select(BackendChoice.Open);
            if (GUILayout.Button("Reset")) selection.Restart();
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        void OnDestroy()
        {
            selection?.Dispose();
            if (surface) Destroy(surface);
            if (arenaSurface) Destroy(arenaSurface);
        }
    }
}
