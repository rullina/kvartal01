using System;
using System.Collections;
using System.IO;
using Kvartal.Core.State;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Kvartal.Vehicles.Pilot.Tests
{
    public sealed class CourtyardPauseTests
    {
        const string SceneKey = "Kvartal.PauseTests.ScenePath";
        Scene fixture;
        CursorLockMode originalLock;
        bool originalVisible;
        string profile, originalProfile;
        float originalTimeScale, originalVolume;
#if ENABLE_INPUT_SYSTEM
        UnityEngine.InputSystem.Keyboard testKeyboard;
#endif
        bool originalAudioPause;
#if !ENABLE_INPUT_SYSTEM
        float mouseX;

        float ReadMouseAxis(string axis)
        {
            if (axis != "Mouse X") return 0f;
            float pending = mouseX;
            mouseX = 0f;
            return pending;
        }
#endif

        [UnityTest]
        public IEnumerator PauseSettingsAndResumeOnFootAndInTheCabin()
        {
            bool reload = !EditorSettings.enterPlayModeOptionsEnabled ||
                (EditorSettings.enterPlayModeOptions & EnterPlayModeOptions.DisableDomainReload) == 0;
            yield return new EnterPlayMode(reload);

            SetUpProfile();
            fixture = SceneManager.CreateScene("Pause fixture");

            var pilot = CreatePilot();
            var camera = pilot.View;
            var vehicle = pilot.Car.gameObject;
            var body = vehicle.GetComponent<Rigidbody>();
            // GameCI runs without a focused desktop. The pilot still samples its normal input path.
            pilot.CheckControlContext = () => (Time.frameCount, true, true);
#if ENABLE_INPUT_SYSTEM
            // A batch editor without a desktop keyboard otherwise rejects walking input and cancels zoom.
            if (UnityEngine.InputSystem.Keyboard.current == null)
                testKeyboard = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>();
#else
            pilot.CheckLegacyMouseAxis = ReadMouseAxis;
#endif
            yield return null;
            yield return null;
            Assert.IsNotNull(pilot.PauseMenu);
            Assert.AreEqual(fixture.handle, pilot.PauseMenu.Root.scene.handle);
            Assert.IsNull(pilot.PauseMenu.Root.transform.parent);
            Assert.AreEqual(1f, AudioListener.volume);
            Assert.IsFalse(Directory.Exists(profile));
#if !ENABLE_INPUT_SYSTEM
            float startYaw = camera.transform.eulerAngles.y;
            mouseX = 1f;
            yield return null;
            yield return null;
            float baseTurn = Mathf.DeltaAngle(startYaw, camera.transform.eulerAngles.y);
            Assert.AreEqual(3.3f, baseTurn, .02f);
#endif
            var feet = pilot.PlayerPosition;
            var pose = camera.transform.rotation;
            pilot.PauseMenu.Escape();
            Assert.AreEqual(0f, Time.timeScale);
            Assert.IsTrue(AudioListener.pause);

            var font = Resources.Load<Font>(CourtyardPauseMenu.FontResource);
            Assert.IsNotNull(font);
            Assert.IsTrue(font.HasCharacter('Ч') && font.HasCharacter('×'));
            var sliders = pilot.PauseMenu.Root.GetComponentsInChildren<Slider>();
            Assert.AreEqual(3, sliders.Length);
            Assert.AreEqual(94f, sliders[2].value);
            Assert.AreEqual(CursorLockMode.None, Cursor.lockState);
            Assert.IsTrue(Cursor.visible);
            Canvas.ForceUpdateCanvases();
            ClickSlider(sliders[0], 2.5f);
            ClickSlider(sliders[1], 25f);
            ClickSlider(sliders[2], 103f);
            Assert.AreEqual(.25f, AudioListener.volume, .0001f);
            yield return null;
            yield return null;
            Assert.AreEqual(feet, pilot.PlayerPosition);
            Assert.AreEqual(pose, camera.transform.rotation);
            Assert.IsFalse(pilot.CanUseWeapon);
            ClickContinue(pilot);
            Assert.IsTrue(pilot.Walking);
            Assert.IsTrue(pilot.PauseMenu.BlocksInput(Time.frameCount));
            Assert.AreEqual(1f, Time.timeScale);
            Assert.AreEqual(originalAudioPause, AudioListener.pause);

            var loaded = new Settings();
            loaded.Load(Path.Combine(profile, Settings.DefaultFile));
            Assert.AreEqual(2.5, loaded.Sensitivity);
            Assert.AreEqual(25.0, loaded.Volume("Master"));
            Assert.AreEqual(103, loaded.Fov);
            AssertCaptured();
            yield return null;
            yield return null;
            AssertFov(pilot, 103);
#if !ENABLE_INPUT_SYSTEM
            mouseX = 1f;
            yield return null;
            yield return null;
            Assert.AreEqual(baseTurn * 2.5f, Mathf.DeltaAngle(pose.eulerAngles.y, camera.transform.eulerAngles.y), .02f);
#endif
            // A weapon applies its own zoom after the pilot. The next walking frame must keep it.
            float aimed = pilot.BaseFieldOfView - 10f;
            camera.fieldOfView = aimed;
            yield return null;
            yield return null;
            Assert.AreEqual(aimed, camera.fieldOfView, .001f);
            // Inject one entry and camera switch into the pilot, independently of Windows key delivery.
            pilot.DrivingCheck = true;
            pilot.CheckInput = new NivaPilot.PilotInput(Vector2.zero, Vector2.zero, false, true, true);
            yield return null;
            yield return null;
            Assert.IsTrue(pilot.Seated && pilot.CabinView);
            AssertFov(pilot, 103);
            camera.aspect = 21f / 9f;
            yield return null;
            yield return null;
            AssertFov(pilot, 103);
            body.constraints = RigidbodyConstraints.None;
            body.linearVelocity = Vector3.forward * 3f;
            var carPosition = vehicle.transform.position;
            Time.timeScale = .5f;

            pilot.PauseMenu.Escape();
            pilot.CheckInput = new NivaPilot.PilotInput(Vector2.one, Vector2.one, false, true, true);
            yield return null;
            yield return null;
            Assert.AreEqual(0f, Time.timeScale);
            Assert.AreEqual(carPosition, vehicle.transform.position);
            Assert.IsTrue(pilot.Seated && pilot.CabinView);
            pilot.CheckInput = default;
            // The unsaved fixture has no scene path. A failed restart must leave Resume usable.
            ClickButton(pilot.PauseMenu.Root.GetComponentsInChildren<Button>()[1]);
            Assert.IsTrue(pilot.MenuPaused);
            Assert.AreEqual(0f, Time.timeScale);
            ClickContinue(pilot);
            Assert.AreEqual(.5f, Time.timeScale);
            AssertCaptured();
            Assert.AreEqual(3f, pilot.VehicleSpeed, .01f);
            Assert.IsTrue(pilot.Seated && pilot.CabinView);
        }

        void SetUpProfile()
        {
            originalLock = Cursor.lockState;
            originalVisible = Cursor.visible;
            originalProfile = Environment.GetEnvironmentVariable(CourtyardPauseMenu.ProfileVariable);
            originalTimeScale = Time.timeScale;
            originalVolume = AudioListener.volume;
            originalAudioPause = AudioListener.pause;
            Time.timeScale = 1f;
            profile = Path.Combine(Application.temporaryCachePath, "i24-" + Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable(CourtyardPauseMenu.ProfileVariable, profile);
        }

        NivaPilot CreatePilot()
        {
            var floor = NewRoot("floor").AddComponent<BoxCollider>();
            floor.center = Vector3.down * .5f;
            floor.size = new Vector3(40f, 1f, 40f);
            var vehicle = NewRoot("car");
            vehicle.SetActive(false);
            var car = vehicle.AddComponent<NivaPilotCar>();
            var model = new GameObject("model").transform;
            model.SetParent(vehicle.transform, false);
            foreach (string part in new[] { "WheelFL", "WheelFR", "WheelRL", "WheelRR",
                         "SteeringWheel", "GaugeNeedle1", "GaugeNeedle2" })
                new GameObject(part).transform.SetParent(model, false);
            car.SetModel(model);
            var body = vehicle.GetComponent<Rigidbody>();
            body.useGravity = false;
            body.constraints = RigidbodyConstraints.FreezeAll;
            vehicle.SetActive(true);

            var walker = NewRoot("walker").AddComponent<CharacterController>();
            walker.transform.position = new Vector3(-1.6f, .035f, .05f);
            walker.center = Vector3.up;
            walker.radius = .3f;
            var camera = NewRoot("camera").AddComponent<Camera>();
            var pilot = NewRoot("session").AddComponent<NivaPilot>();
            pilot.Configure(car, walker, camera, true, "pause-test");
            return pilot;
        }

        [UnityTest]
        public IEnumerator RestartRestoresPlayerAndCarFromFootAndCabin()
        {
            // The generated courtyard is outside Editor Build Settings. Exercise its reload path
            // with a saved pilot fixture, without changing the project's scene list.
            if (!EditorApplication.isPlaying)
            {
                // Unity forbids additive creation beside an untitled scene. Replace only the
                // disposable batch scene or an empty, unchanged desktop scene.
                var current = SceneManager.GetActiveScene();
                bool untitled = string.IsNullOrEmpty(current.path);
                if (untitled && !Application.isBatchMode &&
                    (current.isDirty || current.rootCount != 0 || SceneManager.sceneCount != 1))
                    Assert.Ignore("Save the untitled scene before running the restart test.");
                var path = AssetDatabase.GenerateUniqueAssetPath("Assets/PauseRestartFixture.unity");
                SessionState.SetString(SceneKey, path);
                fixture = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,
                    untitled ? NewSceneMode.Single : NewSceneMode.Additive);
                try
                {
                    CreatePilot();
                    Assert.IsTrue(EditorSceneManager.SaveScene(fixture, path));
                }
                finally
                {
                    if (untitled) EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                    else EditorSceneManager.CloseScene(fixture, true);
                    fixture = default;
                }
            }
            bool reload = !EditorSettings.enterPlayModeOptionsEnabled ||
                (EditorSettings.enterPlayModeOptions & EnterPlayModeOptions.DisableDomainReload) == 0;
            yield return new EnterPlayMode(reload);
            SetUpProfile();
            var scenePath = SessionState.GetString(SceneKey, "");
            var load = EditorSceneManager.LoadSceneAsyncInPlayMode(scenePath,
                new LoadSceneParameters(LoadSceneMode.Single));
            while (!load.isDone) yield return null;
            yield return null;
            yield return null;
            var pilot = GameObject.Find("session").GetComponent<NivaPilot>();
            var spawn = pilot.PlayerPosition;
            var parked = pilot.Car.transform.position;
            foreach (bool driving in new[] { false, true })
            {
                pilot.CheckControlContext = () => (Time.frameCount, true, true);
                pilot.DrivingCheck = true;
                if (driving)
                {
                    pilot.CheckInput = new NivaPilot.PilotInput(Vector2.zero, Vector2.zero, false, true, true);
                    yield return null;
                    yield return null;
                    Assert.IsTrue(pilot.Seated && pilot.CabinView);
                    AssertFov(pilot, 100);
                    var body = pilot.Car.GetComponent<Rigidbody>();
                    body.constraints = RigidbodyConstraints.None;
                    body.position += Vector3.forward * 4f;
                    body.linearVelocity = Vector3.forward * 5f;
                }
                else
                {
                    pilot.AudioWalker.Move(Vector3.back * 3f);
                    Assert.Greater(Vector3.Distance(spawn, pilot.PlayerPosition), 2f);
                }

                Time.timeScale = .25f;
                pilot.PauseMenu.Escape();
                var root = pilot.PauseMenu.Root;
                var sliders = root.GetComponentsInChildren<Slider>();
                sliders[0].value = driving ? 1.75f : 2f;
                sliders[1].value = driving ? 0f : 35f;
                sliders[2].value = driving ? 80f : 100f;
                var restart = root.GetComponentsInChildren<Button>()[1];
                ClickButton(restart);
                ClickButton(restart);
                pilot.PauseMenu.Escape();
                Assert.IsTrue(pilot.MenuPaused);
                Assert.AreEqual(0f, Time.timeScale);
                Assert.IsTrue(AudioListener.pause);

                float deadline = Time.realtimeSinceStartup + 15f;
                while (pilot && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.IsTrue(pilot == null && root == null, "Previous scene was not unloaded");
                yield return null;
                yield return null;
                Assert.AreEqual(scenePath, SceneManager.GetActiveScene().path);
                pilot = GameObject.Find("session").GetComponent<NivaPilot>();
                Assert.IsTrue(pilot.Walking && !pilot.Seated && !pilot.CabinView);
                Assert.Less(Vector3.Distance(spawn, pilot.PlayerPosition), .1f);
                Assert.AreEqual(parked, pilot.Car.transform.position);
                Assert.AreEqual(0f, pilot.VehicleSpeed);
                Assert.IsFalse(pilot.MenuPaused);
                Assert.AreEqual(1f, Time.timeScale);
                Assert.AreEqual(originalAudioPause, AudioListener.pause);
                AssertCaptured();
                Assert.AreEqual(driving ? 1.75 : 2.0, pilot.PauseMenu.MouseFactor.X);
                Assert.AreEqual(driving ? 0f : .35f, AudioListener.volume, .0001f);
                AssertFov(pilot, driving ? 80 : 100);
            }
        }

        static void AssertCaptured()
        {
            Assert.IsFalse(Cursor.visible);
            // A headless editor has no focused window to lock.
            if (!Application.isBatchMode && Application.isFocused)
                Assert.AreEqual(CursorLockMode.Locked, Cursor.lockState);
        }

        static void AssertFov(NivaPilot pilot, int horizontal)
        {
            float expected = Camera.HorizontalToVerticalFieldOfView(horizontal, pilot.View.aspect);
            Assert.AreEqual(expected, pilot.BaseFieldOfView, .001f);
            Assert.AreEqual(expected, pilot.View.fieldOfView, .001f);
        }

        static void ClickContinue(NivaPilot pilot)
        {
            var button = pilot.PauseMenu.Root.GetComponentInChildren<Button>();
            ClickButton(button);
            Assert.IsFalse(pilot.PauseMenu.Paused);
            Assert.IsFalse(button.gameObject.activeInHierarchy);
        }

        static void ClickButton(Button button)
        {
            var click = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            Assert.IsTrue(ExecuteEvents.Execute(button.gameObject, click, ExecuteEvents.pointerClickHandler));
        }

        static void ClickSlider(Slider slider, float value)
        {
            var track = (RectTransform)slider.handleRect.parent;
            var bounds = track.rect;
            float fraction = Mathf.InverseLerp(slider.minValue, slider.maxValue, value);
            var point = new Vector2(Mathf.Lerp(bounds.xMin, bounds.xMax, fraction), bounds.yMax - 2f);
            var screenPoint = RectTransformUtility.WorldToScreenPoint(null, track.TransformPoint(point));
            var area = slider.GetComponent<Image>();
            Assert.IsTrue(area.raycastTarget, slider.name);
            Assert.IsTrue(RectTransformUtility.RectangleContainsScreenPoint(area.rectTransform, screenPoint), slider.name);
            // The batch editor tests the handler without displaying the Canvas.
            var hit = new RaycastResult
            {
                gameObject = slider.gameObject,
                module = slider.GetComponentInParent<GraphicRaycaster>(),
                screenPosition = screenPoint
            };
            var click = new PointerEventData(EventSystem.current)
            {
                button = PointerEventData.InputButton.Left,
                position = screenPoint,
                pressPosition = screenPoint,
                pointerCurrentRaycast = hit,
                pointerPressRaycast = hit
            };
            Assert.IsTrue(ExecuteEvents.Execute(slider.gameObject, click, ExecuteEvents.pointerDownHandler), slider.name);
            ExecuteEvents.Execute(slider.gameObject, click, ExecuteEvents.pointerUpHandler);
            Assert.AreEqual(value, slider.value, .001f, slider.name);
        }

        GameObject NewRoot(string name)
        {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, fixture);
            return go;
        }

        [UnityTearDown]
        public IEnumerator CleanUp()
        {
#if ENABLE_INPUT_SYSTEM
            if (testKeyboard != null && testKeyboard.added)
                UnityEngine.InputSystem.InputSystem.RemoveDevice(testKeyboard);
            testKeyboard = null;
#endif
            if (fixture.IsValid() && fixture.isLoaded) yield return SceneManager.UnloadSceneAsync(fixture);
            if (profile != null)
            {
                Environment.SetEnvironmentVariable(CourtyardPauseMenu.ProfileVariable, originalProfile);
                if (Directory.Exists(profile)) Directory.Delete(profile, true);
                Cursor.lockState = originalLock;
                Cursor.visible = originalVisible;
                Time.timeScale = originalTimeScale;
                AudioListener.pause = originalAudioPause;
                AudioListener.volume = originalVolume;
            }
            if (EditorApplication.isPlaying) yield return new ExitPlayMode();
            string path = SessionState.GetString(SceneKey, "");
            if (path.Length > 0)
            {
                AssetDatabase.DeleteAsset(path);
                SessionState.EraseString(SceneKey);
            }
        }
    }
}
