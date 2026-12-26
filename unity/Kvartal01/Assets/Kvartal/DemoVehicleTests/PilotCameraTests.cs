using System.Collections.Generic;
using Kvartal.Contracts;
using Kvartal.Vehicles.Pilot;
using NUnit.Framework;
using UnityEngine;

namespace Kvartal.DemoVehicle.Tests
{
    /// <summary>P1.6: the chase camera over a scripted drive, with a fixed delta.</summary>
    public sealed class PilotCameraTests
    {
        const float Delta = 1f / 60f;
        static readonly Vector3 Origin = new Vector3(8000f, 50f, 8000f);
        readonly List<GameObject> objects = new List<GameObject>();
        Transform car, view;
        PilotCamera camera;

        [SetUp]
        public void SetUp()
        {
            car = Create("Car").transform;
            var eye = Create("View").AddComponent<Camera>();
            view = eye.transform;
            camera = new PilotCamera(eye, eye.gameObject.scene.GetPhysicsScene());
            car.position = Origin;
            camera.Chase(car, 0f, 0f, Delta);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject item in objects) Object.DestroyImmediate(item);
            objects.Clear();
        }

        [Test]
        public void StartsCentredBehindTheCar()
        {
            Vector3 offset = view.position - car.position;
            Assert.That(offset.x, Is.EqualTo(0f).Within(.001f));
            Assert.That(offset.z, Is.LessThan(-4f));
        }

        [Test]
        public void ScriptedLapStaysBehindWithoutJumps()
        {
            const float radius = 10f, speed = 10f;
            float angle = 0f;
            for (int frame = 0; frame < 400; ++frame) // Over one full lap, crossing 360 degrees.
            {
                angle += speed / radius * Delta;
                car.position = Origin + new Vector3(radius - radius * Mathf.Cos(angle), 0f, radius * Mathf.Sin(angle));
                car.rotation = Quaternion.Euler(0f, angle * Mathf.Rad2Deg, 0f);
                Vector3 before = view.position;
                camera.Chase(car, 0f, 0f, Delta);
                Assert.That(Vector3.Distance(before, view.position), Is.LessThan(.35f), "frame " + frame);
                if (frame > 60) Assert.That(Behind(), Is.LessThan(20f), "frame " + frame);
            }
        }

        [Test]
        public void SpinningCarDoesNotSnapTheCamera()
        {
            car.rotation = Quaternion.Euler(0f, 90f, 0f);
            for (int frame = 0; frame < 90; ++frame)
            {
                Vector3 before = view.position;
                camera.Chase(car, 0f, 0f, Delta);
                Assert.That(Vector3.Distance(before, view.position), Is.LessThan(1f), "frame " + frame);
            }
            Assert.That(Behind(), Is.LessThan(1f));
        }

        [Test]
        public void WallPullsTheCameraInAndItEasesBackOut()
        {
            float open = Vector3.Distance(view.position, car.position);
            var wall = Create("Wall");
            wall.layer = CollisionLayers.ToUnityLayer(CollisionLayers.World);
            wall.transform.position = Origin + new Vector3(0f, 1.5f, -3f);
            wall.AddComponent<BoxCollider>().size = new Vector3(6f, 6f, .2f);
            Physics.SyncTransforms();
            camera.Chase(car, 0f, 0f, Delta);
            Assert.That(view.position.z - Origin.z, Is.GreaterThan(-2.9f), "camera stays in front of the wall");

            Object.DestroyImmediate(wall);
            Physics.SyncTransforms();
            float near = Vector3.Distance(view.position, car.position);
            camera.Chase(car, 0f, 0f, Delta);
            Assert.That(Vector3.Distance(view.position, car.position) - near, Is.LessThan(.4f), "no jump back");
            for (int frame = 0; frame < 180; ++frame) camera.Chase(car, 0f, 0f, Delta);
            Assert.That(Vector3.Distance(view.position, car.position), Is.EqualTo(open).Within(.05f));
        }

        float Behind() => Vector3.Angle(Vector3.ProjectOnPlane(car.position - view.position, Vector3.up), car.forward);

        GameObject Create(string name)
        {
            var item = new GameObject(name) { hideFlags = HideFlags.DontSaveInEditor };
            objects.Add(item);
            return item;
        }
    }
}
