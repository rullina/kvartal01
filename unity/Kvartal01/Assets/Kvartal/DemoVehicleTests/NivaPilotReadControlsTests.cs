using System;
using System.Reflection;
using Kvartal.Vehicles.Pilot;
using NUnit.Framework;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
#endif
using Object = UnityEngine.Object;

namespace Kvartal.DemoVehicle.Tests
{
    public sealed class NivaPilotReadControlsTests
    {
        const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic;

        [Test]
#if ENABLE_INPUT_SYSTEM
        public void OrdinaryMouseLookAndViewReadinessFollowWindowCapture()
#else
        public void OrdinaryLegacyMouseLookAndViewReadinessFollowWindowCapture()
#endif
        {
            float previousScale = Time.timeScale;
            CursorLockMode previousCursor = Cursor.lockState;
            GameObject fixture = null;
#if ENABLE_INPUT_SYSTEM
            Keyboard previousKeyboard = Keyboard.current;
            Mouse previousMouse = Mouse.current;
            UnityEngine.InputSystem.Pointer previousPointer = UnityEngine.InputSystem.Pointer.current;
            Keyboard keyboard = null;
            Mouse mouse = null;
            const float expectedYawAfterLook = .9f;
#else
            Vector2 legacyMouseDelta = Vector2.zero;
            const float expectedYawAfterLook = 16.5f;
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
                fixture = new GameObject("Niva input fixture") { hideFlags = HideFlags.DontSaveInEditor };
                fixture.transform.position = new Vector3(6000f, 50f, 6000f);
                var walker = fixture.AddComponent<CharacterController>();
                var view = new GameObject("View").AddComponent<Camera>();
                view.transform.SetParent(fixture.transform, false);
                var pilot = fixture.AddComponent<NivaPilot>();
                // No driver, door, or route tracing is needed for the ordinary walking update.
                pilot.Configure(null, walker, view);

                int frame = Time.frameCount + 1;
                bool focused = true, locked = false;
                var type = typeof(NivaPilot);
                type.GetProperty("CheckControlContext", Instance).SetValue(pilot,
                    new Func<(int, bool, bool)>(() => (frame, focused, locked)));
#if !ENABLE_INPUT_SYSTEM
                type.GetProperty("CheckLegacyMouseAxis", Instance).SetValue(pilot,
                    new Func<string, float>(axis => axis switch
                    {
                        "Mouse X" => legacyMouseDelta.x,
                        "Mouse Y" => legacyMouseDelta.y,
                        _ => throw new ArgumentOutOfRangeException(nameof(axis))
                    }));
#endif
                var update = type.GetMethod("Update", Instance);
                var lateUpdate = type.GetMethod("LateUpdate", Instance);
                int notifications = 0;
                bool ready = false;
                float yawAtEvent = 0f;
                pilot.ViewReady += allowed =>
                {
                    ++notifications;
                    ready = allowed;
                    yawAtEvent = Mathf.DeltaAngle(0f, view.transform.eulerAngles.y);
                };

                // DrivingCheck remains off; both variants go through the ordinary input branch.
                void Step(Vector2 delta, bool expectedReady, float expectedYaw)
                {
                    ++frame;
#if ENABLE_INPUT_SYSTEM
                    // Write only the virtual device; do not pump the Editor's real input queue.
                    InputState.Change(mouse.delta, delta, InputState.currentUpdateType);
#else
                    legacyMouseDelta = delta;
#endif
                    int before = notifications;
                    update.Invoke(pilot, null);
                    lateUpdate.Invoke(pilot, null);
                    Assert.That(notifications, Is.EqualTo(before + 1));
                    Assert.That(ready, Is.EqualTo(expectedReady));
                    Assert.That(yawAtEvent, Is.EqualTo(expectedYaw).Within(.01f));
                }

                Vector2 lookRight = new Vector2(5f, 0f);
                Step(lookRight, false, 0f); // Unlocked: ignore mouse motion.
                locked = true;
                Step(Vector2.zero, false, 0f); // The capture transition is not ready yet.
                Step(lookRight, true, expectedYawAfterLook); // The event observes the applied look.
                focused = false;
                Step(lookRight, false, expectedYawAfterLook); // Focus loss rejects motion while locked.
                focused = true;
                Step(Vector2.zero, false, expectedYawAfterLook); // The focus transition is not ready yet.
                Step(lookRight, true, 2f * expectedYawAfterLook);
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
                Time.timeScale = previousScale;
                Cursor.lockState = previousCursor;
            }
        }
    }
}
