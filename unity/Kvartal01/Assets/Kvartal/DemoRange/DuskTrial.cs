using Kvartal.Vehicles.Pilot;
using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Kvartal.DemoRange
{
    internal sealed class DuskTrial : MonoBehaviour
    {
        public string Hint { get; private set; }

        NivaPilot pilot;
        Scene scene;
        Light sun, entrance, parking;
        Material daySky, duskSky;
        Color sunlight, sky, horizon, ground, haze;
        float intensity, shadows, reflections, density;
        Quaternion rotation;
        FogMode fogMode;
        bool fog, dusk, blocked;

        public void Begin(NivaPilot pilot)
        {
            this.pilot = pilot;
            scene = pilot.gameObject.scene;
            sun = RenderSettings.sun;
            if (scene != SceneManager.GetActiveScene() || !sun || sun.gameObject.scene != scene)
            {
                Hint = "Dusk unavailable in this scene";
                return;
            }

            sunlight = sun.color;
            intensity = sun.intensity;
            shadows = sun.shadowStrength;
            rotation = sun.transform.localRotation;
            sky = RenderSettings.ambientSkyColor;
            horizon = RenderSettings.ambientEquatorColor;
            ground = RenderSettings.ambientGroundColor;
            reflections = RenderSettings.reflectionIntensity;
            fog = RenderSettings.fog;
            fogMode = RenderSettings.fogMode;
            haze = RenderSettings.fogColor;
            density = RenderSettings.fogDensity;

            daySky = RenderSettings.skybox;
            if (daySky && daySky.HasProperty("_Exposure"))
            {
                duskSky = new Material(daySky);
                duskSky.SetFloat("_Exposure", daySky.GetFloat("_Exposure") * .22f);
            }

            // Fixed pools at the school lintel and the driver's side of the starting bay.
            entrance = Lamp("School entrance", new Vector3(-8.9f, 2.55f, -5f),
                new Color(1f, .69f, .39f), 4.5f, 5.2f);
            parking = Lamp("Parking light", new Vector3(-1.85f, 3.55f, -9.75f),
                new Color(1f, .79f, .54f), 8.5f, 7.5f);
            SetDusk(true);
        }

        Light Lamp(string label, Vector3 position, Color color, float power, float range)
        {
            var lamp = new GameObject(label).AddComponent<Light>();
            lamp.transform.SetParent(transform, false);
            lamp.transform.position = position;
            lamp.type = LightType.Point;
            lamp.color = color;
            lamp.intensity = power;
            lamp.range = range;
            lamp.shadows = LightShadows.None;
            return lamp;
        }

        void LateUpdate()
        {
            if (!entrance || !parking || !pilot || !sun || scene != SceneManager.GetActiveScene()) return;
            bool wasBlocked = blocked;
            blocked = !pilot.isActiveAndEnabled || pilot.MenuPaused || pilot.ComparisonOpen ||
                Time.timeScale <= 0f || !Application.isFocused;
            if (blocked || wasBlocked) return;

#if ENABLE_INPUT_SYSTEM
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f8Key.wasPressedThisFrame) SetDusk(!dusk);
#else
            if (Input.GetKeyDown(KeyCode.F8)) SetDusk(!dusk);
#endif
        }

        void SetDusk(bool evening)
        {
            dusk = evening;
            Hint = evening ? "Blue hour | F8 for daylight" : "Daylight | F8 for blue hour";
            if (entrance) entrance.enabled = evening;
            if (parking) parking.enabled = evening;
            if (sun)
            {
                sun.color = evening ? new Color(.67f, .78f, 1f) : sunlight;
                sun.intensity = evening ? intensity * .36f : intensity;
                sun.shadowStrength = evening ? .68f : shadows;
                sun.transform.localRotation = evening ? Quaternion.Euler(24f, rotation.eulerAngles.y, 0f) : rotation;
            }

            if (duskSky) RenderSettings.skybox = evening ? duskSky : daySky;
            RenderSettings.reflectionIntensity = evening ? reflections * .45f : reflections;
            RenderSettings.ambientSkyColor = evening ? new Color(.38f, .49f, .70f) : sky;
            RenderSettings.ambientEquatorColor = evening ? new Color(.29f, .35f, .49f) : horizon;
            RenderSettings.ambientGroundColor = evening ? new Color(.23f, .22f, .26f) : ground;
            RenderSettings.fogColor = evening ? new Color(.36f, .44f, .58f) : haze;
            RenderSettings.fogMode = evening ? FogMode.ExponentialSquared : fogMode;
            RenderSettings.fogDensity = evening ? .014f : density;
            RenderSettings.fog = evening || fog;
        }

        void OnDisable()
        {
            if (dusk && scene == SceneManager.GetActiveScene()) SetDusk(false);
            if (entrance) Destroy(entrance.gameObject);
            if (parking) Destroy(parking.gameObject);
            if (duskSky) Destroy(duskSky);
        }
    }
}
