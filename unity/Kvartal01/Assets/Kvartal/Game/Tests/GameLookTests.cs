using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kvartal.Game.Tests
{
    public sealed class GameLookTests
    {
        const string Preference = "Kvartal.Game.Evening";
        Scene previous, scene;
        GameLook look;
        Transform yard;
        Camera view;
        Light sun;
        MeshRenderer road;
        Material asphalt;
        bool hadPreference;
        int original;

        [SetUp]
        public void SetUp()
        {
            hadPreference = PlayerPrefs.HasKey(Preference);
            original = PlayerPrefs.GetInt(Preference);
            previous = SceneManager.GetActiveScene();
            scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            // NewScene may already have made the fixture active. Assert the resulting scene.
            if (SceneManager.GetActiveScene()!=scene) SceneManager.SetActiveScene(scene);
            Assert.AreEqual(scene.handle, SceneManager.GetActiveScene().handle);
            var course = new GameObject("Course").transform;
            yard = new GameObject("DemoYard").transform;
            yard.SetParent(course);
            sun = new GameObject("Sun").AddComponent<Light>();
            sun.transform.SetParent(course);
            sun.type = LightType.Directional;
            RenderSettings.sun = sun;
            view = new GameObject("View").AddComponent<Camera>();
            road = new GameObject("Courtyard").AddComponent<MeshRenderer>();
            road.transform.SetParent(course);
            asphalt = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "asphalt" };
            road.sharedMaterial = asphalt;
            look = new GameObject("Game").AddComponent<GameLook>();
        }

        [TearDown]
        public void TearDown()
        {
            if (hadPreference) PlayerPrefs.SetInt(Preference, original);
            else PlayerPrefs.DeleteKey(Preference);
            PlayerPrefs.Save();
            if (look) look.Shutdown();
            SceneManager.SetActiveScene(previous);
            if (scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
            Object.DestroyImmediate(asphalt);
        }

        [Test]
        public void MenuSelectionDrivesBothLayersAndSurvivesReinstall()
        {
            PlayerPrefs.DeleteKey(Preference);
            float initial = sun.intensity;
            look.Install(view, yard);
            System.Func<bool> read = look.IsEvening;
            System.Action<bool> write = look.SetEvening;
            Assert.IsFalse(read());
            float day = sun.intensity;
            var surface = road.sharedMaterial;
            var color = surface.GetColor("_BaseColor");
            Assert.AreNotSame(asphalt, surface);
            write(false);
            Assert.IsFalse(PlayerPrefs.HasKey(Preference));
            write(true);
            Assert.IsTrue(read());
            Assert.Less(sun.intensity, day);
            Assert.AreSame(surface, road.sharedMaterial);
            Assert.AreNotEqual(color, surface.GetColor("_BaseColor"));
            look.Shutdown();
            Assert.AreEqual(initial, sun.intensity);
            Assert.AreSame(asphalt, road.sharedMaterial);
            write(false);
            Assert.AreEqual(1, PlayerPrefs.GetInt(Preference));
            look.Install(view, yard);
            Assert.IsTrue(read());
            write(false);
            Assert.AreEqual(day, sun.intensity);
            Assert.AreEqual(color, road.sharedMaterial.GetColor("_BaseColor"));
            Assert.AreEqual(0, PlayerPrefs.GetInt(Preference));
        }

        [Test]
        public void WrongSunFailsBeforeBindingAndDuplicateInstallIsRejected()
        {
            sun.transform.SetParent(null);
            Assert.Throws<System.InvalidOperationException>(() => look.Install(view, yard));
            Assert.AreSame(asphalt, road.sharedMaterial);
            sun.transform.SetParent(yard.parent);
            PlayerPrefs.SetInt(Preference, -1);
            look.Install(view, yard);
            Assert.IsFalse(look.IsEvening());
            Assert.Throws<System.InvalidOperationException>(() => look.Install(view, yard));
            look.Shutdown();
            look.Shutdown();
            Assert.AreSame(asphalt, road.sharedMaterial);
        }
    }
}
