using System.Collections;
using Kvartal.DemoAudio;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Kvartal.Vehicles.Pilot.Tests
{
    public sealed class CourtyardAudioStartup
    {
        Scene fixture;

        [UnityTest]
        public IEnumerator RuntimeBindingWiresTheScopedPreset()
        {
            // Do not save, close, or add Editor scenes. CI may have an unsaved Untitled scene.
            bool reload = !EditorSettings.enterPlayModeOptionsEnabled ||
                (EditorSettings.enterPlayModeOptions & EnterPlayModeOptions.DisableDomainReload) == 0;
            yield return new EnterPlayMode(reload);

            // Explicitly test the real binder in Play Mode, not the sceneLoaded event or audio output.
            // The generated-scene PlayMode test separately exercises the automatic load callback.
            fixture = SceneManager.CreateScene(CourtyardNivaAudio.SceneName,
                new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            GameObject NewRoot(string name)
            {
                var root = new GameObject(name);
                SceneManager.MoveGameObjectToScene(root, fixture);
                return root;
            }
            var vehicle = NewRoot("fixture vehicle");
            vehicle.SetActive(false);
            var car = vehicle.AddComponent<NivaPilotCar>();
            var model = new GameObject("model").transform;
            model.SetParent(vehicle.transform, false);
            foreach (string n in new[] { "WheelFL", "WheelRL", "WheelFR", "WheelRR",
                                       "SteeringWheel", "GaugeNeedle1", "GaugeNeedle2" })
                new GameObject(n).transform.SetParent(model, false);
            car.SetModel(model);
            vehicle.SetActive(true);
            var feet = NewRoot("fixture walker").AddComponent<CharacterController>();
            var cameraObject = NewRoot("fixture camera");
            cameraObject.SetActive(false);
            var camera = cameraObject.AddComponent<Camera>();
            camera.enabled = false;
            cameraObject.AddComponent<AudioListener>().enabled = false;
            cameraObject.SetActive(true);
            var session = NewRoot("fixture session");
            var pilot = session.AddComponent<NivaPilot>();
            pilot.Configure(car, feet, camera, true, "audio-test");
            pilot.DrivingCheck = true;

            var bridge = CourtyardNivaAudio.Bind(fixture);
            Assert.IsNotNull(bridge);
            Assert.AreSame(bridge, CourtyardNivaAudio.Bind(fixture));
            var rig = session.GetComponent<DemoAudioRig>();
            Assert.IsNotNull(rig);
            Assert.AreEqual(1, session.GetComponents<DemoAudioRig>().Length);
            Assert.AreEqual(5, session.GetComponentsInChildren<AudioSource>(true).Length);
            int listeners = 0;
            foreach (var root in fixture.GetRootGameObjects())
                listeners += root.GetComponentsInChildren<AudioListener>(true).Length;
            Assert.AreEqual(1, listeners, "Binding must reuse the fixture listener.");
            var bed = session.transform.Find("05E Emitters/Ambience").GetComponent<AudioSource>();
            Assert.AreEqual("Ambience", bed.outputAudioMixerGroup.name);
            rig.ResetPlayback();
            rig.ResetPlayback();
            Assert.AreEqual(5, session.GetComponentsInChildren<AudioSource>(true).Length);

            var unload = SceneManager.UnloadSceneAsync(fixture);
            Assert.IsNotNull(unload);
            while (!unload.isDone) yield return null;
            fixture = default;
            Assert.IsFalse(bridge);
            yield return new ExitPlayMode();
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (!EditorApplication.isPlaying) yield break;
            if (fixture.IsValid() && fixture.isLoaded)
            {
                var unload = SceneManager.UnloadSceneAsync(fixture);
                while (unload != null && !unload.isDone) yield return null;
            }
            fixture = default;
            yield return new ExitPlayMode();
        }
    }
}
