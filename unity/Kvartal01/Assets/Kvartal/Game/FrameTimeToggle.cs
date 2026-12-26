using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kvartal.Game
{
    internal sealed class FrameTimeToggle : MonoBehaviour
    {
        KvartalGame game;
        FrameTimeOverlay overlay;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            SceneManager.sceneLoaded -= Install;
            SceneManager.sceneLoaded += Install;
        }

        internal static void Install(Scene scene, LoadSceneMode mode)
        {
            KvartalGame game = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.TryGetComponent<FrameTimeToggle>(out _)) return;
                if (root.TryGetComponent<KvartalGame>(out var marker)) game = marker;
            }
            if (!game) return;

            var host = new GameObject("Frame timing");
            if (host.scene != scene) SceneManager.MoveGameObjectToScene(host, scene);
            host.AddComponent<FrameTimeToggle>().game = game;
        }

        void Update()
        {
            if (!Input.GetKeyDown(KeyCode.F7) || !Application.isFocused) return;
            if (!overlay) overlay = gameObject.AddComponent<FrameTimeOverlay>();
            overlay.Toggle(game.Revision);
        }
    }
}
