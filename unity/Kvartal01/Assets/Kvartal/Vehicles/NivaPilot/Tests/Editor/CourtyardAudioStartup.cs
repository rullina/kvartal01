using System.Collections;
using Kvartal.DemoAudio;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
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
            var listener = cameraObject.AddComponent<AudioListener>();
            listener.enabled = false;
            cameraObject.SetActive(true);
            var session = NewRoot("fixture session");
            var pilot = session.AddComponent<NivaPilot>();
            pilot.Configure(car, feet, camera, true, "audio-test");
            pilot.DrivingCheck = true;

            var stock = Resources.Load<DemoAudioProfile>(DemoAudioProfile.PreviewResourceKey);
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(
                "Assets/Kvartal/DemoAudio/Presets/DemoAudio.mixer");
            Assert.IsNotNull(stock);
            Assert.IsNotNull(mixer, "The test must use the imported 05-E mixer, not mock group names.");
            AssertStockGroup(stock.ambienceGroup, mixer, "Ambience");
            AssertStockGroup(stock.footstepsGroup, mixer, "Footsteps");
            AssertStockGroup(stock.vehicleGroup, mixer, "Vehicle");

            var selected = DemoAudioProfile.LoadCourtyard();
            Assert.IsNotNull(selected);
            var bridge = CourtyardNivaAudio.Bind(fixture);
            Assert.IsNotNull(bridge);
            var rig = session.GetComponent<DemoAudioRig>();
            Assert.IsNotNull(rig);
            // The fixture listener stays off to avoid affecting open scenes. Execute both resets
            // before yielding, while the rig is still enabled and its rebuilding code can run.
            Assert.IsTrue(rig.isActiveAndEnabled);
            var original = AssertWiring(session, listener, selected, "initial bind");
            Assert.AreEqual(0f, original[0].spatialBlend, "Ambience remains 2D.");
            Assert.AreEqual(1f, original[1].spatialBlend, "Footsteps are spatial.");
            var sole = new Vector3(2f, 0f, 3f);
            rig.SampleWalker(sole, true, false, Footing.Hard);
            rig.SampleWalker(sole, true, false, Footing.Hard);
            Assert.IsNull(original[1].clip, "Standing in place must not start a step.");

            var axle = new Vector3(4f, .8f, 3f);
            rig.SampleVehicle(axle, true, 9f, 2, 0f, true, false, RoadBed.Paved);
            for (int i = 2; i < original.Length; i++)
            {
                Assert.AreEqual(axle, original[i].transform.position, "Exterior source position.");
                Assert.AreEqual(1f, original[i].spatialBlend, "Exterior source is spatial.");
            }
            rig.SampleVehicle(axle, true, 9f, 2, 0f, true, true, RoadBed.Paved);
            Assert.Less(original[2].spatialBlend, 1f, "Cabin mix is less spatial.");
            Assert.AreEqual(axle, original[2].transform.position, "Cabin still tracks the car.");

            for (int i = 1; i <= 2; i++)
            {
                Assert.AreSame(bridge, CourtyardNivaAudio.Bind(fixture), $"Bind {i}");
                Assert.AreSame(rig, DemoAudioRig.Install(session, stock), $"Install {i}");
                Assert.IsTrue(rig.isActiveAndEnabled, $"Install {i}: reset must exercise the enabled rig.");
                CollectionAssert.AreEqual(original, AssertWiring(session, listener, stock, $"install {i}"),
                    $"Install {i} must reuse the actual sources, not replace them.");

                rig.ResetPlayback();
                CollectionAssert.AreEqual(original, AssertWiring(session, listener, stock, $"reset {i}"),
                    $"Reset {i} must reuse the actual sources, not replace them.");
            }

            var unload = SceneManager.UnloadSceneAsync(fixture);
            Assert.IsNotNull(unload);
            while (!unload.isDone) yield return null;
            fixture = default;
            Assert.IsFalse(bridge);
            foreach (var source in original) Assert.IsFalse(source, "The scene owns every audio source.");
            yield return new ExitPlayMode();
        }

        static void AssertStockGroup(AudioMixerGroup group, AudioMixer mixer, string name)
        {
            Assert.IsNotNull(group, name);
            Assert.AreEqual(name, group.name);
            Assert.AreSame(mixer, group.audioMixer);
        }

        AudioSource[] AssertWiring(GameObject session, AudioListener listener, DemoAudioProfile profile, string step)
        {
            Assert.AreEqual(1, session.GetComponents<DemoAudioRig>().Length, step);
            Assert.AreEqual(1, session.GetComponents<CourtyardNivaAudio>().Length, step);
            int listenerCount = 0, sourceCount = 0;
            foreach (var root in fixture.GetRootGameObjects())
            {
                sourceCount += root.GetComponentsInChildren<AudioSource>(true).Length;
                foreach (var found in root.GetComponentsInChildren<AudioListener>(true))
                {
                    listenerCount++;
                    Assert.AreSame(listener, found, step + ": retain the fixture listener.");
                }
            }
            Assert.AreEqual(1, listenerCount, step + ": one listener.");
            Assert.AreEqual(5, sourceCount, step + ": exactly five sources in the fixture scene.");

            var emitters = session.transform.Find("05E Emitters");
            Assert.IsNotNull(emitters, step + ": scene-owned emitter root.");
            Assert.AreEqual(5, emitters.childCount, step + ": no duplicate emitter children.");
            var roles = new[] { "Ambience", "Footsteps", "Engine", "Road", "Brake" };
            var groups = new[] { profile.ambienceGroup, profile.footstepsGroup, profile.vehicleGroup,
                profile.vehicleGroup, profile.vehicleGroup };
            var sources = new AudioSource[roles.Length];
            for (int i = 0; i < roles.Length; i++)
            {
                string label = step + ": " + roles[i];
                var emitter = emitters.Find(roles[i]);
                Assert.IsNotNull(emitter, label);
                var attached = emitter.GetComponents<AudioSource>();
                Assert.AreEqual(1, attached.Length, label + " owns exactly one source.");
                sources[i] = attached[0];
                Assert.AreSame(groups[i], sources[i].outputAudioMixerGroup, label + " is routed to the selected group.");
            }
            return sources;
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
