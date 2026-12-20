using System;
using NUnit.Framework;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
#endif
using BindingFlags = System.Reflection.BindingFlags;
using Object = UnityEngine.Object;

namespace Kvartal.Vehicles.Pilot.Tests
{
    public sealed class NivaPilotMouseLookTests
    {
        const BindingFlags Lifecycle = BindingFlags.Instance | BindingFlags.NonPublic;
#if ENABLE_INPUT_SYSTEM
        const float DegreesPerUnit = .18f;
#else
        const float DegreesPerUnit = 3.3f;
#endif

        [TestCase(false, true, TestName = "MouseLook_OnFoot_AfterFocusReturn")]
        [TestCase(false, false, TestName = "MouseLook_OnFoot_AfterCursorCapture")]
        [TestCase(true, true, TestName = "MouseLook_InCabin_AfterFocusReturn")]
        [TestCase(true, false, TestName = "MouseLook_InCabin_AfterCursorCapture")]
        public void MouseLookSkipsOnlyTheControlTransition(bool driving, bool focusReturn)
        {
            float previousTimeScale = Time.timeScale;
            CursorLockMode previousCursor = Cursor.lockState;
            GameObject fixture = null;
#if ENABLE_INPUT_SYSTEM
            Keyboard previousKeyboard = Keyboard.current;
            Mouse previousMouse = Mouse.current;
            Pointer previousPointer = Pointer.current;
            Keyboard keyboard = null;
            Mouse mouse = null;
#else
            Vector2 legacyDelta = Vector2.zero;
#endif
            try
            {
                Time.timeScale = 1f;
#if ENABLE_INPUT_SYSTEM
                keyboard = InputSystem.AddDevice<Keyboard>();
                mouse = InputSystem.AddDevice<Mouse>();
                keyboard.MakeCurrent();
                mouse.MakeCurrent();
#endif
                fixture = new GameObject("Niva mouse look fixture") { hideFlags = HideFlags.DontSaveInEditor };
                fixture.transform.position = new Vector3(6000f, 50f, 6000f);
                var car = CreateStationaryCar(fixture.transform);
                var walker = Child(fixture.transform, "Walker").AddComponent<CharacterController>();
                walker.transform.localPosition = new Vector3(-1.6f, .035f, .05f);
                var view = Child(fixture.transform, "View").AddComponent<Camera>();
                var pilot = fixture.AddComponent<NivaPilot>();
                pilot.Configure(car, walker, view);

                int frame = Time.frameCount;
                bool focused = true, locked = true, captureDuringRead = false;
                pilot.CheckControlContext = () =>
                {
                    var state = (frame, focused, locked);
                    if (captureDuringRead)
                    {
                        // The first sample is before ReadControls; its later sample sees the capture.
                        locked = true;
                        captureDuringRead = false;
                    }
                    return state;
                };
#if !ENABLE_INPUT_SYSTEM
                pilot.CheckLegacyMouseAxis = axis => axis == "Mouse X" ? legacyDelta.x : legacyDelta.y;
#endif
                var update = typeof(NivaPilot).GetMethod("Update", Lifecycle);
                var lateUpdate = typeof(NivaPilot).GetMethod("LateUpdate", Lifecycle);
                pilot.DrivingCheck = true;
                typeof(NivaPilot).GetMethod("Start", Lifecycle).Invoke(pilot, null);
                if (driving)
                {
                    pilot.CheckInput = new NivaPilot.PilotInput(Vector2.zero, Vector2.zero, false, true, true);
                    update.Invoke(pilot, null);
                }
                Assert.That(pilot.Seated && pilot.CabinView, Is.EqualTo(driving));
                pilot.DrivingCheck = false;

                Vector2 Step(Vector2 mouseDelta)
                {
                    ++frame;
#if ENABLE_INPUT_SYSTEM
                    InputState.Change(mouse.delta, mouseDelta, InputState.currentUpdateType);
#else
                    legacyDelta = mouseDelta;
#endif
                    update.Invoke(pilot, null);
                    lateUpdate.Invoke(pilot, null);
                    Vector3 euler = view.transform.eulerAngles;
                    return new Vector2(euler.y, euler.x);
                }

                Vector2 stale = new Vector2(8f, -5f);
                Vector2 fresh = new Vector2(5f, -2f);
                Vector2 normalTurn = new Vector2(fresh.x, -fresh.y) * DegreesPerUnit;
                Step(Vector2.zero);
                Vector2 before = Step(fresh);
                for (int cycle = 1; cycle <= 2; ++cycle)
                {
                    focused = !focusReturn;
                    locked = focusReturn;
                    Vector2 inactive = Step(stale);

                    focused = true;
                    captureDuringRead = !focusReturn;
                    Vector2 transition = Step(stale);
                    Vector2 next = Step(fresh);
                    Vector2 idle = Step(Vector2.zero);

                    TestContext.WriteLine($"Cycle {cycle} (yaw, pitch): before={Angles(before)}, " +
                        $"inactive={Angles(inactive)}, transition={Angles(transition)}, next={Angles(next)}, idle={Angles(idle)}");
                    AssertTurn(before, inactive, Vector2.zero, "inactive");
                    AssertTurn(inactive, transition, Vector2.zero, "transition");
                    AssertTurn(transition, next, normalTurn, "next");
                    AssertTurn(next, idle, Vector2.zero, "idle");
                    before = idle;
                }
            }
            finally
            {
                if (fixture != null) Object.DestroyImmediate(fixture);
#if ENABLE_INPUT_SYSTEM
                if (mouse?.added == true) InputSystem.RemoveDevice(mouse);
                if (keyboard?.added == true) InputSystem.RemoveDevice(keyboard);
                if (previousMouse?.added == true) previousMouse.MakeCurrent();
                if (previousPointer?.added == true) previousPointer.MakeCurrent();
                if (previousKeyboard?.added == true) previousKeyboard.MakeCurrent();
#endif
                Time.timeScale = previousTimeScale;
                Cursor.lockState = previousCursor;
            }
        }

        static NivaPilotCar CreateStationaryCar(Transform parent)
        {
            var vehicle = Child(parent, "Niva");
            var car = vehicle.AddComponent<NivaPilotCar>();
            vehicle.GetComponent<Rigidbody>().constraints = RigidbodyConstraints.FreezeAll;
            var model = Child(vehicle.transform, "Model").transform;
            foreach (string part in new[] { "WheelFL", "WheelFR", "WheelRL", "WheelRR",
                         "SteeringWheel", "GaugeNeedle1", "GaugeNeedle2" })
                Child(model, part);
            car.SetModel(model);
            typeof(NivaPilotCar).GetMethod("Awake", Lifecycle).Invoke(car, null);
            return car;
        }

        static GameObject Child(Transform parent, string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            return child;
        }

        static string Angles(Vector2 yawPitch) => FormattableString.Invariant($"({yawPitch.x:F3}, {yawPitch.y:F3})");

        static void AssertTurn(Vector2 from, Vector2 to, Vector2 expected, string phase)
        {
            Assert.That(Mathf.DeltaAngle(from.x, to.x), Is.EqualTo(expected.x).Within(.01f), $"yaw, {phase}");
            Assert.That(Mathf.DeltaAngle(from.y, to.y), Is.EqualTo(expected.y).Within(.01f), $"pitch, {phase}");
        }
    }
}
