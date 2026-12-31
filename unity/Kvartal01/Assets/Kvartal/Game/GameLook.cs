using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kvartal.Game
{
    // Installed after CourtyardRange.Start. The pause menu is the only input owner.
    [DisallowMultipleComponent]
    public sealed class GameLook : MonoBehaviour
    {
        const string Preference = "Kvartal.Game.Evening";
        Camera view;
        Transform yard;
        CourtyardLighting lighting;
        CourtyardSurfaces surfaces;
        bool evening;

        public void Install(Camera camera, Transform demoYard)
        {
            if (!camera) throw new ArgumentNullException(nameof(camera));
            if (!demoYard) throw new ArgumentNullException(nameof(demoYard));
            if (yard || lighting != null) throw new InvalidOperationException("GameLook already installed.");
            if (demoYard.gameObject.scene != gameObject.scene || camera.gameObject.scene != gameObject.scene)
                throw new ArgumentException("GameLook needs the game root, view and yard in one scene.");

            view = camera;
            yard = demoYard;
            if (isActiveAndEnabled) Activate();
        }

        void OnEnable()
        {
            if (yard && view) Activate();
        }

        void Activate()
        {
            try
            {
                var sun = RenderSettings.sun;
                if (!sun || !yard.parent || sun.transform.parent != yard.parent)
                    throw new InvalidOperationException("The active courtyard needs its generated sun.");
                lighting = new CourtyardLighting(view, sun);
                surfaces = new CourtyardSurfaces(yard);
                if (surfaces.FinishCount == 0)
                    throw new InvalidOperationException("No generated courtyard finishes found.");
                Apply(PlayerPrefs.GetInt(Preference, 0) == 1);
            }
            catch
            {
                Shutdown();
                throw;
            }
        }

        public bool IsEvening() => evening;

        public void SetEvening(bool value)
        {
            if (lighting == null || value == evening || !view || !yard ||
                gameObject.scene != SceneManager.GetActiveScene()) return;

            Apply(value);
            PlayerPrefs.SetInt(Preference, value ? 1 : 0);
            PlayerPrefs.Save();
        }

        void Apply(bool value)
        {
            lighting.Apply(value);
            surfaces.Apply(value);
            evening = value;
        }

        void OnDisable() => Release();

        void Release()
        {
            surfaces?.Dispose();
            surfaces = null;
            lighting?.Dispose();
            lighting = null;
        }

        public void Shutdown()
        {
            Release();
            yard = null;
            view = null;
        }
    }
}
