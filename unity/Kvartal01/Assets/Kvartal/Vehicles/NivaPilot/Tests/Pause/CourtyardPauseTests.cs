using System;
using System.Collections;
using System.IO;
using Kvartal.Core.State;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Kvartal.Vehicles.Pilot.Tests
{
    public sealed class CourtyardPauseTests
    {
        Scene fixture;
        string profile, originalProfile;
        float originalTimeScale, originalVolume;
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

            originalProfile = Environment.GetEnvironmentVariable(CourtyardPauseMenu.ProfileVariable);
            originalTimeScale = Time.timeScale;
            originalVolume = AudioListener.volume;
            originalAudioPause = AudioListener.pause;
            Time.timeScale = 1f;
            profile = Path.Combine(Application.temporaryCachePath, "i24-" + Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable(CourtyardPauseMenu.ProfileVariable, profile);
            fixture = SceneManager.CreateScene("Pause fixture");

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
            // GameCI runs without a focused desktop. The pilot still samples its normal input path.
            pilot.CheckControlContext = () => (Time.frameCount, true, true);
#if !ENABLE_INPUT_SYSTEM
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
            Assert.AreEqual(2.2f, baseTurn, .02f);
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
            Assert.AreEqual(2, sliders.Length);
            Canvas.ForceUpdateCanvases();
            ClickSlider(sliders[0], 2.5f);
            ClickSlider(sliders[1], 25f);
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
#if !ENABLE_INPUT_SYSTEM
            mouseX = 1f;
            yield return null;
            yield return null;
            Assert.AreEqual(baseTurn * 2.5f, Mathf.DeltaAngle(pose.eulerAngles.y, camera.transform.eulerAngles.y), .02f);
#endif
            // Inject one entry and camera switch into the pilot, independently of Windows key delivery.
            pilot.DrivingCheck = true;
            pilot.CheckInput = new NivaPilot.PilotInput(Vector2.zero, Vector2.zero, false, true, true);
            yield return null;
            yield return null;
            Assert.IsTrue(pilot.Seated && pilot.CabinView);
            body.constraints = RigidbodyConstraints.None;
            body.linearVelocity = Vector3.forward * 3f;
            var carPosition = vehicle.transform.position;

            pilot.PauseMenu.Escape();
            pilot.CheckInput = new NivaPilot.PilotInput(Vector2.one, Vector2.one, false, true, true);
            yield return null;
            yield return null;
            Assert.AreEqual(0f, Time.timeScale);
            Assert.AreEqual(carPosition, vehicle.transform.position);
            Assert.IsTrue(pilot.Seated && pilot.CabinView);
            pilot.CheckInput = default;
            ClickContinue(pilot);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.AreEqual(3f, car.Speed, .01f);
            Assert.IsTrue(pilot.Seated && pilot.CabinView);
        }

        static void ClickContinue(NivaPilot pilot)
        {
            var button = pilot.PauseMenu.Root.GetComponentInChildren<Button>();
            var click = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            Assert.IsTrue(ExecuteEvents.Execute(button.gameObject, click, ExecuteEvents.pointerClickHandler));
            Assert.IsFalse(pilot.PauseMenu.Paused);
            Assert.IsFalse(button.gameObject.activeInHierarchy);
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
            // Пакетный редактор тестирует обработчик без вывода Canvas на экран.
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
            if (fixture.IsValid() && fixture.isLoaded) yield return SceneManager.UnloadSceneAsync(fixture);
            if (profile != null)
            {
                Environment.SetEnvironmentVariable(CourtyardPauseMenu.ProfileVariable, originalProfile);
                if (Directory.Exists(profile)) Directory.Delete(profile, true);
                Time.timeScale = originalTimeScale;
                AudioListener.pause = originalAudioPause;
                AudioListener.volume = originalVolume;
            }
            if (EditorApplication.isPlaying) yield return new ExitPlayMode();
        }
    }
}
