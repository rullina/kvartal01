using System;
using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Kvartal.Vehicles.Pilot
{
    public sealed class NivaPilotSceneSwitch : MonoBehaviour
    {
        public const string SandboxScenePath = "Assets/Kvartal/Scenes/PlayableSandbox.unity";
        public const string PilotScenePath = "Assets/Kvartal/Vehicles/NivaPilot/Generated/NivaPilot.unity";

        AsyncOperation load;
        string destination;
        bool checking;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (SceneUtility.GetBuildIndexByScenePath(SandboxScenePath) < 0 ||
                SceneUtility.GetBuildIndexByScenePath(PilotScenePath) < 0) return;

            string[] args = Environment.GetCommandLineArgs();
            bool nivaCheck = Array.IndexOf(args, "-nivaCheck") >= 0;
            bool sandboxCheck = Array.IndexOf(args, "-kvSandboxCheck") >= 0;
            Scene active = SceneManager.GetActiveScene();
            var sceneSwitch = new GameObject("Переход на полигон Нивы").AddComponent<NivaPilotSceneSwitch>();
            DontDestroyOnLoad(sceneSwitch.gameObject);
            sceneSwitch.checking = nivaCheck || sandboxCheck;
            SceneManager.activeSceneChanged += sceneSwitch.TrackScene;
            sceneSwitch.TrackScene(default, active);

            if (!sandboxCheck && active.path == SandboxScenePath &&
                (nivaCheck || Array.IndexOf(args, "-nivaPilot") >= 0))
                sceneSwitch.Load(PilotScenePath);
        }

        void OnDestroy() => SceneManager.activeSceneChanged -= TrackScene;

        void TrackScene(Scene previous, Scene current)
        {
            destination = current.path == SandboxScenePath ? PilotScenePath :
                current.path == PilotScenePath ? SandboxScenePath : null;
            if (destination != null) Debug.Log($"KV-NIVA ROUTE active={current.name}");
        }

        void Load(string path) => load = SceneManager.LoadSceneAsync(
            SceneUtility.GetBuildIndexByScenePath(path), LoadSceneMode.Single);

        void Update()
        {
            if (checking || destination == null || !Application.isFocused || (load != null && !load.isDone)) return;
#if ENABLE_INPUT_SYSTEM
            bool pressed = Keyboard.current?.f9Key.wasPressedThisFrame == true;
#else
            bool pressed = Input.GetKeyDown(KeyCode.F9);
#endif
            if (pressed) Load(destination);
        }

        void OnGUI()
        {
            if (checking || destination == null || Event.current.type != EventType.Repaint) return;
            string hint = destination == PilotScenePath ? "F9 · полигон Нивы" : "F9 · во двор";
            float scale = Mathf.Clamp(Screen.height / 720f, .7f, 3f);
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            GUI.Box(new Rect(Screen.width / scale - 156f, 16f, 140f, 24f), hint);
            GUI.matrix = previous;
        }
    }
}
