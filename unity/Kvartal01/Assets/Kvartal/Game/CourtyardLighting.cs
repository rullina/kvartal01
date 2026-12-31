using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Kvartal.Game
{
    // Owns the active courtyard's render settings until the game root disables the look.
    public sealed class CourtyardLighting : IDisposable
    {
        readonly Scene scene;
        readonly Camera view;
        readonly Color background;
        readonly Light sun;
        readonly Quaternion rotation;
        readonly Lamp key, classroom, corridor;
        readonly AmbientMode mode;
        readonly Color sky, horizon, ground;
        readonly float reflection;
        readonly Material daylight, dusk;
        Color? appliedBackground;
        bool applied, disposed;

        public CourtyardLighting(Camera view, Light sun)
        {
            if (!view) throw new ArgumentNullException(nameof(view));
            if (!sun) throw new ArgumentNullException(nameof(sun));
            if (sun.type != LightType.Directional) throw new ArgumentException("Expected the courtyard sun.", nameof(sun));
            scene = SceneManager.GetActiveScene();
            if (view.gameObject.scene != scene || sun.gameObject.scene != scene)
                throw new ArgumentException("The view and sun must belong to the active courtyard.");

            this.view = view;
            background = view.backgroundColor;
            this.sun = sun;
            rotation = sun.transform.localRotation;
            key = new Lamp(sun);
            var course = sun.transform.parent;
            var school = course ? course.Find("DemoYard/School") : null;
            classroom = SchoolLamp(school, "Classroom light");
            corridor = SchoolLamp(school, "Corridor light");

            mode = RenderSettings.ambientMode;
            sky = RenderSettings.ambientSkyColor;
            horizon = RenderSettings.ambientEquatorColor;
            ground = RenderSettings.ambientGroundColor;
            reflection = RenderSettings.reflectionIntensity;
            daylight = RenderSettings.skybox;
            // Share YardArt's HDR cubemap. Only the private sky material needs lower exposure.
            if (daylight && daylight.shader.name == "Kvartal/DemoYard/DaylightSky")
            {
                dusk = new Material(daylight) { hideFlags = HideFlags.DontSave };
                dusk.SetFloat("_Exposure", daylight.GetFloat("_Exposure") * .24f);
            }
        }

        public void Apply(bool evening)
        {
            if (disposed || scene != SceneManager.GetActiveScene()) return;
            applied = true;
            if (dusk && (RenderSettings.skybox == daylight || RenderSettings.skybox == dusk))
                RenderSettings.skybox = evening ? dusk : daylight;
            if (view && (view.clearFlags == CameraClearFlags.SolidColor ||
                         (view.clearFlags == CameraClearFlags.Skybox && !RenderSettings.skybox)))
            {
                view.backgroundColor = evening ? new Color(.29f, .37f, .54f, background.a)
                                               : new Color(.64f, .76f, .88f, background.a);
                appliedBackground = view.backgroundColor;
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = evening ? new Color(.42f, .51f, .69f) : new Color(.65f, .75f, .86f);
            RenderSettings.ambientEquatorColor = evening ? new Color(.40f, .39f, .49f) : new Color(.53f, .56f, .60f);
            RenderSettings.ambientGroundColor = evening ? new Color(.29f, .25f, .27f) : new Color(.40f, .36f, .32f);
            RenderSettings.reflectionIntensity = evening ? .17f : .34f;

            // The low evening sun reaches the east-facing entrance. Keep cool fill on the
            // plaque and warm light beyond it, without changing ranges or shadow passes.
            if (sun) sun.transform.localRotation = evening ? Quaternion.Euler(17f, -62f, 0f) : rotation;
            key.Set(evening ? new Color(1f, .66f, .42f) : new Color(1f, .95f, .87f), evening ? .96f : 1.57f);
            corridor.Set(evening ? new Color(.89f, .92f, 1f) : new Color(.87f, .94f, 1f), evening ? 4f : 3.35f);
            classroom.Set(evening ? new Color(1f, .85f, .68f) : new Color(1f, .95f, .87f), evening ? 5.6f : 5f);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (applied)
            {
                if (sun) sun.transform.localRotation = rotation;
                key.Restore();
                corridor.Restore();
                classroom.Restore();
                if (view && appliedBackground.HasValue && view.backgroundColor == appliedBackground.Value)
                    view.backgroundColor = background;
                if (scene == SceneManager.GetActiveScene())
                {
                    if (dusk && RenderSettings.skybox == dusk) RenderSettings.skybox = daylight;
                    RenderSettings.ambientSkyColor = sky;
                    RenderSettings.ambientEquatorColor = horizon;
                    RenderSettings.ambientGroundColor = ground;
                    RenderSettings.ambientMode = mode;
                    RenderSettings.reflectionIntensity = reflection;
                }
            }
            if (!dusk) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(dusk);
            else UnityEngine.Object.DestroyImmediate(dusk);
        }

        static Lamp SchoolLamp(Transform school, string name)
        {
            var fixture = school ? school.Find(name) : null;
            return fixture && fixture.TryGetComponent<Light>(out var light) && light.type == LightType.Point
                ? new Lamp(light) : default;
        }

        readonly struct Lamp
        {
            readonly Light light;
            readonly float intensity;
            readonly Color color;

            public Lamp(Light light)
            {
                this.light = light;
                intensity = light.intensity;
                color = light.color;
            }

            public void Set(Color tint, float power)
            {
                if (!light) return;
                light.color = tint;
                light.intensity = power;
            }

            public void Restore() => Set(color, intensity);
        }
    }
}
