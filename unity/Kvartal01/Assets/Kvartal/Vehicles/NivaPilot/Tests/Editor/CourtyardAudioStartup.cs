using System.Collections;
using Kvartal.DemoAudio;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Kvartal.Vehicles.Pilot.Tests
{
    public sealed class CourtyardAudioStartup
    {
        const string FolderKey = "Kvartal/05E/CourtyardAudioStartupFixture";
        const string SessionName = "05E test session";

        [UnityTest]
        public IEnumerator StandardPlayInstallsTheScopedPreset()
        {
            // Minimal saved fixture for real scene startup; no dependency on the generated scene or imported car art.
            var previous = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            Assert.IsTrue(SceneManager.SetActiveScene(scene));
            var folderGuid = AssetDatabase.CreateFolder("Assets", "__Kvartal05EStartupFixture");
            var folder = AssetDatabase.GUIDToAssetPath(folderGuid);
            Assert.IsTrue(AssetDatabase.IsValidFolder(folder));
            SessionState.SetString(FolderKey, folder);
            var vehicle = new GameObject("fixture vehicle");
            var car = vehicle.AddComponent<NivaPilotCar>();
            var model = new GameObject("model").transform;
            model.SetParent(car.transform, false);
            foreach (string n in new[] { "WheelFL", "WheelRL", "WheelFR", "WheelRR",
                                       "SteeringWheel", "GaugeNeedle1", "GaugeNeedle2" })
                new GameObject(n).transform.SetParent(model, false);
            car.SetModel(model);
            var feet = new GameObject("fixture walker").AddComponent<CharacterController>();
            var camera = new GameObject("fixture camera").AddComponent<Camera>();
            camera.enabled = false;
            // Verify assembly and routing, not audibility. Other loaded scenes keep their listeners.
            camera.gameObject.AddComponent<AudioListener>().enabled = false;
            var p = new GameObject(SessionName).AddComponent<NivaPilot>();
            p.Configure(car, feet, camera, true, "audio-test");
            Assert.IsTrue(EditorSceneManager.SaveScene(scene, folder + "/CourtyardNiva.unity"));
            if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);

            bool reload = !EditorSettings.enterPlayModeOptionsEnabled ||
                (EditorSettings.enterPlayModeOptions & EnterPlayModeOptions.DisableDomainReload) == 0;
            yield return new EnterPlayMode(reload);
            var saved = SceneManager.GetSceneByPath(SessionState.GetString(FolderKey, "") + "/CourtyardNiva.unity");
            Assert.IsTrue(saved.IsValid() && saved.isLoaded);
            var roots = saved.GetRootGameObjects();
            int listeners = 0;
            foreach (var root in roots) listeners += root.GetComponentsInChildren<AudioListener>(true).Length;
            Assert.AreEqual(1, listeners, "Binding must reuse the fixture listener.");
            GameObject session = System.Array.Find(roots, o => o.name == SessionName);
            Assert.IsNotNull(session);
            Assert.IsNotNull(session.GetComponent<CourtyardNivaAudio>());
            Assert.AreEqual(1, session.GetComponents<DemoAudioRig>().Length);
            Assert.AreEqual(5, session.GetComponentsInChildren<AudioSource>(true).Length);
            var bed = session.transform.Find("05E Emitters/Ambience").GetComponent<AudioSource>();
            Assert.AreEqual("Ambience", bed.outputAudioMixerGroup.name);
            var rig = session.GetComponent<DemoAudioRig>();
            rig.ResetPlayback(); rig.ResetPlayback();
            Assert.AreEqual(5, session.GetComponentsInChildren<AudioSource>(true).Length);
            yield return new ExitPlayMode();
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (EditorApplication.isPlaying)
                yield return new ExitPlayMode();
            string folder = SessionState.GetString(FolderKey, "");
            if (string.IsNullOrEmpty(folder)) yield break;
            var scene = SceneManager.GetSceneByPath(folder + "/CourtyardNiva.unity");
            if (scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
            AssetDatabase.DeleteAsset(folder);
            SessionState.EraseString(FolderKey);
        }
    }
}
