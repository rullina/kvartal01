using System.Collections.Generic;
using System.Reflection;
using Kvartal.Contracts;
using Kvartal.Vehicles.Pilot;
using NUnit.Framework;
using UnityEngine;

namespace Kvartal.DemoVehicle.Tests
{
    public sealed class NivaPilotTransitionTests
    {
        static readonly Vector3 Origin = new Vector3(5000f, 50f, 5000f);
        readonly List<GameObject> objects = new List<GameObject>();
        NivaPilot pilot;
        NivaPilotCar car;
        CharacterController walker;
        Camera view;
        CursorLockMode cursor;

        [SetUp]
        public void SetUp()
        {
            cursor = Cursor.lockState;
            // The test runner can have an untitled, unsaved scene. Keep a temporary
            // fixture outside the playable area rather than replacing or saving it.
            Block("Ground", new Vector3(0f, -.5f, 0f), new Vector3(24f, 1f, 24f));
            var vehicle = Create("Car", Vector3.zero);
            var body = vehicle.AddComponent<Rigidbody>();
            body.isKinematic = true;
            var model = Create("Model", Vector3.zero);
            model.transform.SetParent(vehicle.transform);
            foreach (string part in new[] {
                "WheelFL", "WheelRL", "WheelFR", "WheelRR",
                "SteeringWheel", "GaugeNeedle1", "GaugeNeedle2"
            })
                Create(part, Vector3.zero).transform.SetParent(model.transform);
            car = vehicle.AddComponent<NivaPilotCar>();
            car.SetModel(model.transform);
            Call(car, "Awake");

            var player = Create("Player", new Vector3(-6f, .035f, 0f));
            player.layer = CollisionLayers.ToUnityLayer(CollisionLayers.Player);
            walker = player.AddComponent<CharacterController>();
            walker.height = 1.8f;
            walker.radius = .3f;
            walker.center = new Vector3(0f, .9f, 0f);
            view = Create("View", Vector3.zero).AddComponent<Camera>();
            pilot = Create("Pilot", Vector3.zero).AddComponent<NivaPilot>();
            pilot.Configure(car, walker, view);
            var drivingCheck = typeof(NivaPilot).GetProperty("DrivingCheck", BindingFlags.Instance | BindingFlags.NonPublic);
            drivingCheck.SetValue(pilot, true); // Do not change the Editor cursor in Start.
            Call(pilot, "Start");
            drivingCheck.SetValue(pilot, false);
            Physics.SyncTransforms();
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = objects.Count - 1; i >= 0; --i)
                if (objects[i] != null) Object.DestroyImmediate(objects[i]);
            objects.Clear();
            Cursor.lockState = cursor;
        }

        [Test]
        public void DriverDoorRejectsDistanceAndExitUsesAnOpenSide()
        {
            Call(pilot, "Interact");
            Assert.That(pilot.IsDriving, Is.False, "too far from door");
            Enter();
            Assert.That(pilot.CanUseWeapon, Is.False, "driver is blocked irrespective of Editor focus");

            // Offset from the floor probe: the capsule intersects but cannot stand on the blockers.
            BoxCollider left = Block("Left blocker", new Vector3(-1.84f, .8f, 0f), new Vector3(.4f, 1.6f, .65f));
            BoxCollider right = Block("Right blocker", new Vector3(1.84f, .8f, 0f), new Vector3(.4f, 1.6f, .65f));
            Physics.SyncTransforms();
            Call(pilot, "Interact");
            Assert.That(pilot.IsDriving, Is.True, "neither side is clear");

            right.enabled = false;
            Physics.SyncTransforms();
            Call(pilot, "Interact");
            Assert.That(pilot.IsDriving, Is.False);
            Assert.That(pilot.PlayerPosition.x - Origin.x, Is.GreaterThan(1f), "passenger side fallback");
            Assert.That(walker.enabled, Is.True);

            left.enabled = false;
            Enter();
            Call(pilot, "Interact");
            Assert.That(pilot.IsDriving, Is.False);
            Assert.That(pilot.PlayerPosition.x - Origin.x, Is.LessThan(-1f), "driver side preferred");
            Physics.SyncTransforms();
            Call(pilot, "Interact");
            Assert.That(pilot.IsDriving, Is.True, "reenter from the actual exit position");
        }

        [Test]
        public void ViewReadyRunsOnceAfterPoseInAllModesWithTheSameCamera()
        {
            var states = new List<bool>();
            var positions = new List<Vector3>();
            pilot.ViewReady += allowed =>
            {
                states.Add(allowed);
                positions.Add(view.transform.position);
                Debug.Log($"frame={Time.frameCount} sample={states.Count} driver={pilot.IsDriving} allow={allowed} eye={view.transform.position}");
            };

            Call(pilot, "LateUpdate");
            Assert.That(positions, Has.Count.EqualTo(1));
            Assert.That(Vector3.Distance(positions[0], pilot.PlayerPosition + Vector3.up * 1.59f), Is.LessThan(.001f));
            Enter();
            Call(pilot, "LateUpdate");
            Assert.That(states, Has.Count.EqualTo(2));
            Assert.That(states[1], Is.False);
            Assert.That(Vector3.Distance(positions[1], car.transform.position), Is.GreaterThan(2f));

            var cabin = typeof(NivaPilot).GetProperty("CabinView", BindingFlags.Instance | BindingFlags.NonPublic);
            cabin.SetValue(pilot, true); // Input C and restoring exterior are covered by the player smoke.
            Call(pilot, "LateUpdate");
            Assert.That(states, Has.Count.EqualTo(3));
            Assert.That(states[2], Is.False);
            Assert.That(Vector3.Distance(positions[2], car.transform.position), Is.LessThan(1.5f));
            Call(pilot, "Interact");
            Call(pilot, "LateUpdate");
            Assert.That(states, Has.Count.EqualTo(4));
            Assert.That(states[3], Is.False, "same-frame transition blocks the listener");
            Assert.That(Vector3.Distance(positions[2], positions[3]), Is.LessThan(.001f), "no first-frame exit snap");
            Vector3 foot = pilot.PlayerPosition + Vector3.up * 1.59f;
            Call(pilot, "UpdateViewPose", .11f, Time.frameCount + 1);
            Assert.That(Vector3.Distance(view.transform.position, Vector3.Lerp(positions[3], foot, .5f)), Is.LessThan(.002f));
            Assert.That(Allows(true, true, 1f, Time.frameCount + 1), Is.False, "eye still in transit");
            Call(pilot, "UpdateViewPose", .12f, Time.frameCount + 2);
            Assert.That(Allows(true, true, 1f, Time.frameCount + 2), Is.True, "settled eye");
            Call(pilot, "LateUpdate");
            Assert.That(states, Has.Count.EqualTo(5));
            Assert.That(Vector3.Distance(positions[4], pilot.PlayerPosition + Vector3.up * 1.59f), Is.LessThan(.001f));
        }

        [TestCase(0f)]      // Overlap at the start; a cast alone misses it.
        [TestCase(.25f)]    // Both sampled poses are clear; only the sweep hits.
        [TestCase(.5f)]     // The interpolated eye itself would enter the obstacle.
        public void ExitViewCutsToClearFootEyeWhenWorldBlocksPath(float obstacleAt)
        {
            Enter();
            Call(pilot, "LateUpdate");
            Vector3 from = view.transform.position;
            int frame = Time.frameCount;
            Call(pilot, "Interact");
            Assert.That(pilot.IsDriving, Is.False);
            Vector3 foot = pilot.PlayerPosition + Vector3.up * 1.59f;
            Vector3 obstacle = Vector3.Lerp(from, foot, obstacleAt);
            Block("Eye path obstacle", obstacle - Origin, Vector3.one * .25f);
            Physics.SyncTransforms();

            Call(pilot, "UpdateViewPose", 0f, frame);
            Vector3 first = obstacleAt == 0f ? foot : from;
            Assert.That(Vector3.Distance(view.transform.position, first), Is.LessThan(.001f));
            Assert.That(Allows(true, true, 1f, frame), Is.False, "exit frame is blocked even when a cut is needed");
            Call(pilot, "UpdateViewPose", .11f, frame + 1);
            Assert.That(Vector3.Distance(view.transform.position, foot), Is.LessThan(.001f), "use the clear endpoint, not the obstructed interpolation");
            Assert.That(Allows(true, true, 1f, frame + 1), Is.True, "the cut settles the view without getting stuck");
        }

        [Test]
        public void ExitViewWaitsForClearFootEyeAndFollowsTheMovingWalker()
        {
            Enter();
            Call(pilot, "LateUpdate");
            Vector3 from = view.transform.position;
            int frame = Time.frameCount;
            Call(pilot, "Interact");
            Assert.That(pilot.IsDriving, Is.False);
            Vector3 foot = pilot.PlayerPosition + Vector3.up * 1.59f;
            Block("Moved into the destination", foot - Origin, Vector3.one * .25f);
            Physics.SyncTransforms();

            Call(pilot, "UpdateViewPose", .3f, frame + 1);
            Assert.That(Vector3.Distance(view.transform.position, from), Is.LessThan(.001f));
            Assert.That(Allows(true, true, 1f, frame + 1), Is.False, "elapsed time does not validate an occupied foot eye");

            walker.transform.position += Vector3.forward * 1.25f;
            Physics.SyncTransforms();
            Vector3 newFoot = pilot.PlayerPosition + Vector3.up * 1.59f;
            Call(pilot, "UpdateViewPose", .11f, frame + 2);
            Assert.That(Vector3.Distance(view.transform.position, Vector3.Lerp(from, newFoot, .5f)), Is.LessThan(.002f));
            Assert.That(Allows(true, true, 1f, frame + 2), Is.False);
            Call(pilot, "UpdateViewPose", .12f, frame + 3);
            Assert.That(Vector3.Distance(view.transform.position, newFoot), Is.LessThan(.001f));
            Assert.That(Allows(true, true, 1f, frame + 3), Is.True);
        }

        [Test]
        public void PublicViewGateRequiresAnUpdateThatAcceptedInputAfterPause()
        {
            int frame = Time.frameCount + 1;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(NivaPilot).GetProperty("DrivingCheck", flags).SetValue(pilot, true);
            typeof(NivaPilot).GetProperty("CheckControlContext", flags).SetValue(pilot,
                new System.Func<(int, bool, bool)>(() => (frame, true, true)));
            Call(pilot, "ObserveControlState", true, true);
            var events = new List<bool>();
            pilot.ViewReady += events.Add;

            float previousScale = Time.timeScale;
            try
            {
                ++frame;
                Time.timeScale = 0f;
                Call(pilot, "Update");
                Assert.That(pilot.CanUseWeapon, Is.False);
                Time.timeScale = 1f; // Resume after the only Update for this frame.
                Call(pilot, "LateUpdate");
                Assert.That(pilot.CanUseWeapon, Is.False);
                Assert.That(events, Is.EqualTo(new[] { false }));

                ++frame;
                Call(pilot, "Update"); // Resumed before Update: do not skip a valid frame.
                Call(pilot, "LateUpdate");
                Assert.That(pilot.CanUseWeapon, Is.True);
                Assert.That(events, Is.EqualTo(new[] { false, true }));

                ++frame;
                Call(pilot, "Update");
                Time.timeScale = 0f; // Pause after accepting input: the live gate closes too.
                Call(pilot, "LateUpdate");
                Assert.That(pilot.CanUseWeapon, Is.False);
                Assert.That(events, Is.EqualTo(new[] { false, true, false }));
            }
            finally
            {
                Time.timeScale = previousScale;
            }
        }

        [TestCase(-1f)]
        [TestCase(1f)]
        public void DrivingUpdateForwardsBothSteeringDirectionsAndReportsSpeed(float steer)
        {
            Enter();
            // Same test-input seam as NivaPilotSmoke. Exercise Update -> car.FixedUpdate,
            // not a second implementation of key mapping or chassis dynamics.
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(NivaPilot).GetProperty("DrivingCheck", flags).SetValue(pilot, true);
            var input = typeof(NivaPilot).GetProperty("CheckInput", flags);
            input.SetValue(pilot, System.Activator.CreateInstance(input.PropertyType,
                new object[] { new Vector2(steer, 1f), Vector2.zero, false, false, false }));
            Call(pilot, "Update");
            Call(car, "FixedUpdate");
            var chassis = typeof(NivaPilotCar).GetField("chassis", flags).GetValue(car);
            double angle = (double)chassis.GetType().GetField("Steer").GetValue(chassis);
            Assert.That(angle * steer, Is.LessThan(0.0), "rack responds in chassis coordinates");
            Assert.That(pilot.VehicleGear, Is.EqualTo(car.Gear));
            Assert.That(pilot.GroundDisplacement, Is.EqualTo(Vector3.zero));
            car.GetComponent<Rigidbody>().linearVelocity = 3f * Vector3.forward;
            Assert.That(pilot.VehicleSpeed, Is.EqualTo(3f).Within(.001f));
            Call(pilot, "Interact");
            Assert.That(pilot.IsDriving, Is.True, "exit denied while moving");
        }

        [Test]
        public void FreeLookReturnsOnlyWhileMoving()
        {
            Enter();
            var yaw = typeof(NivaPilot).GetField("yaw", BindingFlags.Instance | BindingFlags.NonPublic);
            yaw.SetValue(pilot, 90f);
            Call(pilot, "ReturnFreeLook", Vector2.zero, 2f);
            Assert.That((float)yaw.GetValue(pilot), Is.EqualTo(90f), "a parked car keeps the look");
            car.GetComponent<Rigidbody>().linearVelocity = 3f * Vector3.forward;
            Call(pilot, "ReturnFreeLook", Vector2.zero, .5f);
            Assert.That((float)yaw.GetValue(pilot), Is.EqualTo(30f).Within(.01f));
        }

        [Test]
        public void GateRequiresActiveWalkingFocusLockAndNoPause()
        {
            int frame = Time.frameCount;
            Call(pilot, "ObserveControlState", false, false);
            Assert.That(Allows(false, false, 1f, frame), Is.False);
            Call(pilot, "ObserveControlState", true, true);
            Assert.That(Allows(true, true, 1f, frame), Is.False, "focus recovery frame");
            Assert.That(Allows(true, true, 1f, frame + 1), Is.True);
            Assert.That(Allows(true, true, 0f, frame + 1), Is.False);
            Assert.That(Allows(true, false, 1f, frame + 1), Is.False);

            Call(pilot, "ObserveControlState", true, false);
            Call(pilot, "ObserveControlState", true, true);
            Assert.That(Allows(true, true, 1f, frame), Is.False, "capture click is consumed");
            walker.enabled = false;
            Assert.That(Allows(true, true, 1f, frame + 1), Is.False);
            walker.enabled = true;
            Enter();
            Assert.That(Allows(true, true, 1f, frame + 1), Is.False);
            Call(pilot, "Interact");
            Assert.That(Allows(true, true, 1f, frame), Is.False, "same-frame exit is blocked");
        }

        bool Allows(bool focused, bool locked, float scale, int frame) =>
            (bool)Call(pilot, "AllowsFootAction", focused, locked, scale, frame);

        void Enter()
        {
            walker.transform.position = Origin + new Vector3(-1.6f, .035f, 0f);
            Physics.SyncTransforms();
            Call(pilot, "Interact");
            Assert.That(pilot.IsDriving, Is.True);
        }

        GameObject Create(string name, Vector3 relative)
        {
            var obj = new GameObject(name) { hideFlags = HideFlags.DontSaveInEditor };
            objects.Add(obj);
            obj.transform.position = Origin + relative;
            return obj;
        }

        BoxCollider Block(string name, Vector3 relative, Vector3 size)
        {
            var obj = Create(name, relative);
            obj.layer = CollisionLayers.ToUnityLayer(CollisionLayers.World);
            var box = obj.AddComponent<BoxCollider>();
            box.size = size;
            return box;
        }

        static object Call(object target, string name, params object[] args) =>
            target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, args);
    }
}
