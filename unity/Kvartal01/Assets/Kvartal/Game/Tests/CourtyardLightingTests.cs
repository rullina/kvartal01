using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Kvartal.Game.Tests
{
    public sealed class CourtyardLightingTests
    {
        Scene previous, scene;
        Camera view;
        Light sun, room, corridor;
        Material sky;

        [SetUp]
        public void SetUp()
        {
            previous = SceneManager.GetActiveScene();
            scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            // NewScene may already have made the fixture active. Assert the resulting scene.
            if (SceneManager.GetActiveScene()!=scene) SceneManager.SetActiveScene(scene);
            Assert.AreEqual(scene.handle, SceneManager.GetActiveScene().handle);
            var course = new GameObject("Course").transform;
            sun = Child(course, "Sun").gameObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.localRotation = Quaternion.Euler(47f, 36.5f, 0f);
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;
            var school = Child(Child(course, "DemoYard"), "School");
            room = Child(school, "Classroom light").gameObject.AddComponent<Light>();
            corridor = Child(school, "Corridor light").gameObject.AddComponent<Light>();
            room.type = corridor.type = LightType.Point;
            room.intensity = 5f;
            corridor.intensity = 3f;
            view = new GameObject("Player camera").AddComponent<Camera>();
            view.clearFlags = CameraClearFlags.Skybox;
            view.fieldOfView = 64f;
            sky = new Material(Shader.Find("Kvartal/DemoYard/DaylightSky"));
            RenderSettings.skybox = sky;
        }

        [TearDown]
        public void TearDown()
        {
            SceneManager.SetActiveScene(previous);
            if (scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
            if (sky) Object.DestroyImmediate(sky);
        }

        static Transform Child(Transform parent, string name)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        [Test]
        public void RepeatedSwitchesReuseSkyAndSeparateSchoolLightsFromExterior()
        {
            float exposure = sky.GetFloat("_Exposure");
            float range = corridor.range;
            using var lighting = new CourtyardLighting(view, sun);
            lighting.Apply(false);
            float daySun = sun.intensity;
            float dayRoom = room.intensity;
            float dayCorridor = corridor.intensity;
            float dayReflection = RenderSettings.reflectionIntensity;
            Color dayHorizon = RenderSettings.ambientEquatorColor;
            var direction = sun.transform.forward;
            lighting.Apply(true);
            Material dusk = RenderSettings.skybox;
            Assert.AreNotSame(sky, dusk);
            Assert.Less(dusk.GetFloat("_Exposure"), exposure);
            Assert.AreEqual(exposure, sky.GetFloat("_Exposure"));
            Assert.Less(sun.intensity, daySun);
            Assert.Greater(sun.color.r, sun.color.b);
            Assert.Greater(sun.transform.forward.y, direction.y);
            Assert.Less(sun.transform.forward.y, 0);
            Assert.Greater(room.intensity, dayRoom);
            Assert.Greater(corridor.intensity, dayCorridor);
            Assert.Greater(room.color.r, room.color.b);
            Assert.Greater(corridor.color.b, corridor.color.r);
            Assert.Less(RenderSettings.ambientEquatorColor.grayscale, dayHorizon.grayscale);
            Assert.Less(RenderSettings.reflectionIntensity, dayReflection);
            for (int i = 0; i < 12; i++)
            {
                lighting.Apply(false);
                Assert.AreEqual(dayHorizon, RenderSettings.ambientEquatorColor);
                Assert.Less(Vector3.Distance(direction, sun.transform.forward), 1e-5f);
                Assert.AreSame(sky, RenderSettings.skybox);
                lighting.Apply(true);
                Assert.AreSame(dusk, RenderSettings.skybox);
            }
            Assert.AreEqual(range, corridor.range);
            Assert.AreEqual(LightShadows.Soft, sun.shadows);
            Assert.AreEqual(64f, view.fieldOfView, .001f);
            Assert.AreEqual(CameraClearFlags.Skybox, view.clearFlags);
            lighting.Dispose();
            Assert.IsTrue(dusk == null);
            Assert.AreSame(sky, RenderSettings.skybox);
        }

        [Test]
        public void DisposalRestoresSceneAndSurvivingObjectsOnce()
        {
            view.clearFlags = CameraClearFlags.SolidColor;
            var background = view.backgroundColor;
            var direction = sun.transform.forward;
            var color = sun.color;
            float power = sun.intensity;
            RenderSettings.ambientMode = AmbientMode.Flat;
            var fill = RenderSettings.ambientSkyColor;
            var horizon = RenderSettings.ambientEquatorColor;
            var ground = RenderSettings.ambientGroundColor;
            float reflection = RenderSettings.reflectionIntensity;
            using var lighting = new CourtyardLighting(view, sun);
            lighting.Apply(true);
            Assert.AreNotEqual(background, view.backgroundColor);
            Object.DestroyImmediate(room.gameObject);
            lighting.Dispose();
            Assert.AreEqual(background, view.backgroundColor);
            Assert.AreEqual(color, sun.color);
            Assert.AreEqual(power, sun.intensity);
            Assert.Less(Vector3.Distance(direction, sun.transform.forward), 1e-5f);
            Assert.AreEqual(3f, corridor.intensity);
            Assert.AreEqual(AmbientMode.Flat, RenderSettings.ambientMode);
            Assert.AreEqual(fill, RenderSettings.ambientSkyColor);
            Assert.AreEqual(horizon, RenderSettings.ambientEquatorColor);
            Assert.AreEqual(ground, RenderSettings.ambientGroundColor);
            Assert.AreEqual(reflection, RenderSettings.reflectionIntensity);
            sun.intensity = 2.1f;
            lighting.Apply(false);
            lighting.Dispose();
            Assert.AreEqual(2.1f, sun.intensity);
        }

        [Test]
        public void UnloadingCourtyardCannotOverwriteNewActiveScene()
        {
            using var lighting = new CourtyardLighting(view, sun);
            lighting.Apply(true);
            Object.DestroyImmediate(view.gameObject);
            Object.DestroyImmediate(sun.gameObject);
            SceneManager.SetActiveScene(previous);
            Assert.AreEqual(previous.handle, SceneManager.GetActiveScene().handle);
            var otherSky = RenderSettings.skybox;
            var fill = RenderSettings.ambientSkyColor;
            float reflection = RenderSettings.reflectionIntensity;
            lighting.Apply(false);
            lighting.Dispose();
            Assert.AreSame(otherSky, RenderSettings.skybox);
            Assert.AreEqual(fill, RenderSettings.ambientSkyColor);
            Assert.AreEqual(reflection, RenderSettings.reflectionIntensity);
        }
    }
}
