using System.Collections;
using Kvartal.DemoAudio;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Kvartal.Vehicles.Pilot.Tests
{
    public sealed class CourtyardNivaAudioPlayMode
    {
        Scene scratch, previous;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            if (scratch.IsValid() && scratch.isLoaded) yield return SceneManager.UnloadSceneAsync(scratch);
        }

        NivaPilot Fixture(string name, bool courtyard)
        {
            previous = SceneManager.GetActiveScene();
            scratch = SceneManager.CreateScene(name);
            // Real Unity types; a minimal neutral mesh-free fixture does not require the import of the Niva GLB.
            var carObject = PutIn("Audio fixture car");
            carObject.SetActive(false);
            var car = carObject.AddComponent<NivaPilotCar>();
            var model = new GameObject("model").transform;
            model.SetParent(car.transform, false);
            foreach (string n in new[] { "WheelFL", "WheelRL", "WheelFR", "WheelRR",
                                       "SteeringWheel", "GaugeNeedle1", "GaugeNeedle2" })
                new GameObject(n).transform.SetParent(model, false);
            car.SetModel(model);
            carObject.SetActive(true);
            var player = PutIn("Audio fixture walker").AddComponent<CharacterController>();
            var cameraObject = PutIn("Audio fixture view");
            var camera = cameraObject.AddComponent<Camera>();
            cameraObject.AddComponent<AudioListener>();
            var p = PutIn("Audio fixture session").AddComponent<NivaPilot>();
            p.Configure(car, player, camera, courtyard, "audio-test");
            p.DrivingCheck = true;
            return p;
        }

        GameObject PutIn(string name)
        {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, scratch);
            return go;
        }

        [UnityTest]
        public IEnumerator BindingIsScopedIdempotentAndOwnedByTheScene()
        {
            var firstPilot = Fixture("NeutralTestRoad", true);
            Assert.IsNull(CourtyardNivaAudio.Bind(scratch));
            Assert.IsFalse(firstPilot.GetComponent<DemoAudioRig>());
            yield return SceneManager.UnloadSceneAsync(scratch);

            var p = Fixture(CourtyardNivaAudio.SceneName, false);
            Assert.IsNull(CourtyardNivaAudio.Bind(scratch), "Scene name alone is not a scope marker.");
            yield return SceneManager.UnloadSceneAsync(scratch);

            p = Fixture(CourtyardNivaAudio.SceneName, true);
            var a = CourtyardNivaAudio.Bind(scratch);
            Assert.IsNotNull(a);
            Assert.AreSame(a, CourtyardNivaAudio.Bind(scratch));
            var rig = p.GetComponent<DemoAudioRig>();
            Assert.IsNotNull(rig);
            Assert.AreEqual(1, p.GetComponents<CourtyardNivaAudio>().Length);
            Assert.AreEqual(1, p.GetComponents<DemoAudioRig>().Length);
            Assert.AreEqual(5, p.GetComponentsInChildren<AudioSource>(true).Length);
            Assert.AreEqual("Ambience", p.transform.Find("05E Emitters/Ambience")
                .GetComponent<AudioSource>().outputAudioMixerGroup.name);
            Assert.AreEqual(0, p.GetComponentsInChildren<AudioListener>(true).Length);
            Assert.AreEqual(1, p.View.GetComponents<AudioListener>().Length);
            rig.ResetPlayback(); rig.ResetPlayback();
            Assert.AreEqual(5, p.GetComponentsInChildren<AudioSource>(true).Length);
            Assert.AreSame(a, CourtyardNivaAudio.Bind(scratch));
            yield return SceneManager.UnloadSceneAsync(scratch);
            Assert.IsFalse(a); Assert.IsFalse(rig);

            p = Fixture(CourtyardNivaAudio.SceneName, true);
            Assert.IsNotNull(CourtyardNivaAudio.Bind(scratch));
            Assert.AreEqual(5, p.GetComponentsInChildren<AudioSource>(true).Length);
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator GeneratedCourtyardLoadsThroughTheRealSceneHookWhenPresent()
        {
            const string path = "Assets/Kvartal/Vehicles/NivaPilot/Generated/CourtyardNiva.unity";
            if (!UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.SceneAsset>(path))
                Assert.Ignore("Generate CourtyardNiva with the existing Niva menu before the production-entry smoke test.");

            previous = SceneManager.GetActiveScene();
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                path, new LoadSceneParameters(LoadSceneMode.Additive));
            scratch = SceneManager.GetSceneByPath(path);
            Assert.IsTrue(scratch.IsValid() && scratch.isLoaded);
            int listeners = 0, voices = 0, rigs = 0;
            foreach (var root in scratch.GetRootGameObjects())
            {
                listeners += root.GetComponentsInChildren<AudioListener>(true).Length;
                voices += root.GetComponentsInChildren<AudioSource>(true).Length;
                rigs += root.GetComponentsInChildren<DemoAudioRig>(true).Length;
            }
            Assert.AreEqual(1, listeners);
            Assert.AreEqual(1, rigs);
            Assert.AreEqual(5, voices);
        }
#endif
    }
}
