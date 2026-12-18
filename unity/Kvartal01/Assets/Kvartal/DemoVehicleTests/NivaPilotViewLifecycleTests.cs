using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Kvartal.Contracts;
using Kvartal.Vehicles.Pilot;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Kvartal.DemoVehicle.Tests
{
    public sealed class NivaPilotViewLifecycleTests
    {
        static readonly Vector3 Origin = new Vector3(5000f, 50f, 5000f);
        const BindingFlags Internal = BindingFlags.Instance | BindingFlags.NonPublic;
        readonly List<Sample> samples = new List<Sample>();
        GameObject fixture;
        int? previousCaptureFramerate;

        [UnitySetUp]
        public IEnumerator EnterRuntime()
        {
            yield return new EnterPlayMode();
        }

        [UnityTearDown]
        public IEnumerator LeaveRuntime()
        {
            if (previousCaptureFramerate.HasValue)
                Time.captureFramerate = previousCaptureFramerate.Value;
            if (fixture != null) Object.DestroyImmediate(fixture);
            samples.Clear();
            if (Application.isPlaying) yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator LateUpdateReachesTheWalkingEyeAfterExitOnRealPlayerFrames()
        {
            Assert.That(Application.isPlaying, Is.True);
            previousCaptureFramerate = Time.captureFramerate;
            Time.captureFramerate = 30; // Real frame steps, without a batch runner's variable frame duration.
            NivaPilot pilot = BuildFixture();
            var input = typeof(NivaPilot).GetProperty("CheckInput", Internal);

            double deadline = Time.realtimeSinceStartupAsDouble + 8.0;
            while ((samples.Count == 0 || !samples[samples.Count - 1].Ready) && Before(deadline)) yield return null;
            Assert.That(samples.Exists(s => !s.Driving && s.Ready), Is.True, "initial walking frame");
            Sample walking = samples[samples.Count - 1];
            Vector3 eyeOffset = walking.Eye - walking.Player;
            Assert.That(eyeOffset.y, Is.GreaterThan(1.5f));

            PressInteract(pilot, input);
            deadline = Time.realtimeSinceStartupAsDouble + 8.0;
            while (!samples[samples.Count - 1].Driving && Before(deadline)) yield return null;
            Sample driving = samples[samples.Count - 1];
            Assert.That(driving.Driving, Is.True, "E was processed by Update");
            Assert.That(driving.Ready, Is.False);
            Assert.That(driving.Frame, Is.GreaterThan(walking.Frame));

            int afterDriving = samples.Count;
            PressInteract(pilot, input);
            deadline = Time.realtimeSinceStartupAsDouble + 8.0;
            int settled = -1;
            while (settled < 0 && Before(deadline))
            {
                yield return null;
                settled = samples.FindIndex(afterDriving, s => !s.Driving && s.Ready &&
                    Vector3.Distance(s.Eye, s.Player + eyeOffset) < .01f);
            }
            int exited = samples.FindIndex(afterDriving, s => !s.Driving);
            Assert.That(exited, Is.GreaterThanOrEqualTo(afterDriving), "the real Update must leave the car");
            Assert.That(samples[exited].Frame, Is.GreaterThan(driving.Frame));
            Assert.That(samples[exited].Ready, Is.False, "exit frame is not ready");
            Assert.That(Vector3.Distance(samples[exited].Eye, driving.Eye), Is.LessThan(.01f), "no first-frame snap");
            Assert.That(settled, Is.GreaterThan(exited + 1), "LateUpdate must advance the blend using engine delta time");
            Assert.That(samples[settled].Frame, Is.GreaterThan(samples[exited].Frame));
            Assert.That(samples.GetRange(exited + 1, settled - exited - 1).Exists(s => !s.Ready &&
                Vector3.Distance(s.Eye, driving.Eye) > .02f &&
                Vector3.Distance(s.Eye, s.Player + eyeOffset) > .02f), Is.True, "an intermediate camera pose was reported before readiness");
        }

        static bool Before(double deadline) => Time.realtimeSinceStartupAsDouble < deadline;

        static void PressInteract(NivaPilot pilot, PropertyInfo input) =>
            input.SetValue(pilot, Activator.CreateInstance(input.PropertyType,
                new object[] { Vector2.zero, Vector2.zero, false, true, false }));

        NivaPilot BuildFixture()
        {
            // Created only after entering Play Mode, so the Editor scene is neither replaced nor saved.
            fixture = new GameObject("Niva exit camera test");
            fixture.transform.position = Origin;
            fixture.SetActive(false);
            var ground = Create("Ground", fixture.transform, new Vector3(0f, -.5f, 0f));
            ground.layer = CollisionLayers.ToUnityLayer(CollisionLayers.World);
            ground.AddComponent<BoxCollider>().size = new Vector3(24f, 1f, 24f);

            var vehicle = Create("Vehicle", fixture.transform, Vector3.zero);
            var body = vehicle.AddComponent<Rigidbody>();
            body.useGravity = false;
            body.constraints = RigidbodyConstraints.FreezeAll; // Isolate the exit pose from suspension settling.
            var model = Create("Model", vehicle.transform, Vector3.zero);
            foreach (string part in new[] { "WheelFL", "WheelRL", "WheelFR", "WheelRR", "SteeringWheel", "GaugeNeedle1", "GaugeNeedle2" })
                Create(part, model.transform, Vector3.zero);
            var car = vehicle.AddComponent<NivaPilotCar>();
            car.SetModel(model.transform);

            var player = Create("Player", fixture.transform, new Vector3(-1.6f, .035f, 0f));
            player.layer = CollisionLayers.ToUnityLayer(CollisionLayers.Player);
            var walker = player.AddComponent<CharacterController>();
            walker.height = 1.8f;
            walker.radius = .3f;
            walker.center = new Vector3(0f, .9f, 0f);
            var view = Create("View", fixture.transform, Vector3.zero).AddComponent<Camera>();
            var pilot = Create("Pilot", fixture.transform, Vector3.zero).AddComponent<NivaPilot>();
            pilot.Configure(car, walker, view);
            typeof(NivaPilot).GetProperty("DrivingCheck", Internal).SetValue(pilot, true);
            // Supply window state only: the frame number, callbacks, physics and frame delta are the real ones.
            typeof(NivaPilot).GetProperty("CheckControlContext", Internal).SetValue(pilot,
                new Func<(int, bool, bool)>(() => (Time.frameCount, true, true)));
            pilot.ViewReady += ready => samples.Add(new Sample(Time.frameCount, pilot.IsDriving, ready,
                view.transform.position, pilot.PlayerPosition));
            fixture.SetActive(true);
            Physics.SyncTransforms();
            return pilot;
        }

        static GameObject Create(string name, Transform parent, Vector3 localPosition)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = localPosition;
            return obj;
        }

        readonly struct Sample
        {
            public readonly int Frame;
            public readonly bool Driving, Ready;
            public readonly Vector3 Eye, Player;

            public Sample(int frame, bool driving, bool ready, Vector3 eye, Vector3 player)
            {
                Frame = frame;
                Driving = driving;
                Ready = ready;
                Eye = eye;
                Player = player;
            }
        }
    }
}
