#if ENABLE_INPUT_SYSTEM
using System;
using System.Reflection;
using Kvartal.Vehicles.Pilot;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

namespace Kvartal.DemoVehicle.Tests
{
    public sealed class NivaPilotReadControlsTests
    {
        const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic;

        [Test]
        public void OrdinaryMouseLookAndViewReadinessFollowWindowCapture()
        {
            float previousScale = Time.timeScale;
            CursorLockMode previousCursor = Cursor.lockState;
            Keyboard previousKeyboard = Keyboard.current;
            Mouse previousMouse = Mouse.current;
            Pointer previousPointer = Pointer.current;
            GameObject fixture = null;
            Keyboard keyboard = null;
            Mouse mouse = null;
            try
            {
                Time.timeScale = 1f;
                keyboard = InputSystem.AddDevice<Keyboard>();
                mouse = InputSystem.AddDevice<Mouse>();
                keyboard.MakeCurrent();
                mouse.MakeCurrent();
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

                // Write only the virtual device state; do not pump the Editor's real input queue.
                // DrivingCheck remains off so the pilot reads Keyboard.current and Mouse.current.
                void Step(Vector2 delta, bool expectedReady, float expectedYaw)
                {
                    ++frame;
                    InputState.Change(mouse.delta, delta, InputState.currentUpdateType);
                    int before = notifications;
                    update.Invoke(pilot, null);
                    lateUpdate.Invoke(pilot, null);
                    Assert.That(notifications, Is.EqualTo(before + 1));
                    Assert.That(ready, Is.EqualTo(expectedReady));
                    Assert.That(yawAtEvent, Is.EqualTo(expectedYaw).Within(.01f));
                }

                Vector2 lookRight = new Vector2(100f, 0f);
                Step(lookRight, false, 0f); // Unlocked: ignore mouse motion.
                locked = true;
                Step(Vector2.zero, false, 0f); // The capture transition is not ready yet.
                Step(lookRight, true, 12f); // The listener sees the new pose after accepted input.
                focused = false;
                Step(lookRight, false, 12f); // Loss of focus rejects motion even if still locked.
            }
            finally
            {
                if (fixture != null) Object.DestroyImmediate(fixture);
                if (mouse?.added == true) InputSystem.RemoveDevice(mouse);
                if (keyboard?.added == true) InputSystem.RemoveDevice(keyboard);
                if (previousMouse?.added == true) previousMouse.MakeCurrent();
                if (previousPointer?.added == true) previousPointer.MakeCurrent();
                if (previousKeyboard?.added == true) previousKeyboard.MakeCurrent();
                Time.timeScale = previousScale;
                Cursor.lockState = previousCursor;
            }
        }
    }
}
#endif
