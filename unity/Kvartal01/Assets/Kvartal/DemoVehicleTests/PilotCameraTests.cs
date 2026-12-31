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
        Camera eye;
        PilotCamera camera;

        [SetUp]
        public void SetUp()
        {
            car = Create("Car").transform;
            eye = Create("View").AddComponent<Camera>();
            eye.nearClipPlane = .035f;
            eye.fieldOfView = 62f;
            eye.aspect = 16f / 9f;
            view = eye.transform;
            camera = new PilotCamera(eye, eye.gameObject.scene.GetPhysicsScene());
            car.position = Origin;
            camera.Chase(car, 0f, 0f, Delta);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject item in objects)
                if (item != null) Object.DestroyImmediate(item);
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

        [Test]
        public void VeryCloseWallDoesNotForceTheEyeThroughIt()
        {
            Barrier("Wall", .31f); // Front at .21 m, just outside the initial sphere.
            Physics.SyncTransforms();
            camera.Chase(car, 0f, 0f, Delta);
            Assert.That(view.position.z - Origin.z, Is.GreaterThan(-.21f));
        }

        [Test]
        public void OverlappingCornerOnEntryDoesNotKeepTheOldViewBehindTheWall()
        {
            Barrier("Rear", .2f);
            var side = Barrier("Side", 0f);
            side.transform.position = Origin + new Vector3(.2f, 1.5f, 0f);
            side.size = new Vector3(.2f, 6f, 6f);
            Physics.SyncTransforms();
            camera.ResetChase();
            camera.Chase(car, 0f, 0f, Delta);
            Vector3 offset = view.position - Origin;
            Assert.That(offset.z, Is.GreaterThan(.1f));
            Assert.That(offset.x, Is.LessThan(-.1f));
            Assert.That(offset.y, Is.GreaterThan(2.02f));
        }

        [Test]
        public void PulledInEyeClearsPatrolRoofWithoutPassingThroughCeiling()
        {
            Barrier("Wall", 2.2f);
            var ceiling = Barrier("Ceiling", 0f);
            ceiling.transform.position = Origin + Vector3.up * 2.5f;
            ceiling.size = new Vector3(6f, .2f, 6f);
            Physics.SyncTransforms();
            camera.Chase(car, 0f, -21f, Delta);
            Vector3 offset = view.position - Origin;
            Assert.That(offset.z, Is.InRange(-1.89f, -1.5f));
            Assert.That(offset.y, Is.InRange(2.1f, 2.2f)); // Patrol is 2.02 m tall. Ceiling starts at 2.4 m.
        }

        [Test]
        public void ShortArmKeepsRearLookFacingBackwardsAtPitchLimit()
        {
            Barrier("Front", -.2f);
            Physics.SyncTransforms();
            camera.Chase(car, 180f, 28f, Delta);
            Assert.That(view.position.z - Origin.z, Is.LessThan(-.1f));
            Assert.That(Vector3.Dot(view.forward, car.forward), Is.LessThan(-.05f));
        }

        [Test]
        public void RearLookCanRecoverOnTheClearSideOfAnOverlappingRearWall()
        {
            Barrier("Rear", .2f);
            Physics.SyncTransforms();
            camera.ResetChase();
            camera.Chase(car, 180f, 0f, Delta);
            Assert.That(view.position.z - Origin.z, Is.GreaterThan(.1f));
            Assert.That(Vector3.Dot(view.forward, car.forward), Is.LessThan(0f));
        }

        [Test]
        public void NearerVehicleBlocksTheViewBeforeTheWall()
        {
            Barrier("Wall", 4f);
            Barrier("Patrol", 2.5f, CollisionLayers.Vehicle);
            Physics.SyncTransforms();
            camera.Chase(car, 0f, 0f, Delta);
            Assert.That(view.position.z - Origin.z, Is.InRange(-2.4f, -1.8f));
        }

        [Test]
        public void OwnBodyChildAndTriggerDoNotHideTheWall()
        {
            car.gameObject.layer = CollisionLayers.ToUnityLayer(CollisionLayers.Vehicle);
            var body = car.gameObject.AddComponent<BoxCollider>();
            body.center = Vector3.up;
            body.size = new Vector3(2f, 2f, 2f);
            Barrier("Bumper", 1.5f, CollisionLayers.Vehicle).transform.SetParent(car);
            Barrier("Trigger", 2.5f).isTrigger = true;
            Barrier("Wall", 4f);
            Physics.SyncTransforms();
            camera.Chase(car, 0f, 0f, Delta);
            Assert.That(view.position.z - Origin.z, Is.InRange(-3.9f, -3.3f));
        }

        [Test]
        public void CrowdedQueriesStillFindTheNearestExternalObstacle()
        {
            for (int i = 0; i < 8; ++i)
                Barrier("Own body", 0f, CollisionLayers.Vehicle).transform.SetParent(car);
            for (int i = 0; i < 16; ++i)
                Barrier("Fence", 3f + i * .1f);
            Barrier("Front panel", 2f);
            Physics.SyncTransforms();
            camera.Chase(car, 0f, 0f, Delta);
            Assert.That(view.position.z - Origin.z, Is.InRange(-1.9f, -1.3f));
        }

        [Test]
        public void NewObstaclePullsInImmediatelyDuringRecovery()
        {
            var wall = Barrier("Wall", 3f);
            Physics.SyncTransforms();
            camera.Chase(car, 0f, 0f, Delta);
            wall.enabled = false;
            Physics.SyncTransforms();
            for (int frame = 0; frame < 8; ++frame) camera.Chase(car, 0f, 0f, Delta);
            Assert.That(view.position.z - Origin.z, Is.InRange(-5.3f, -3f));
            Barrier("Post", 2f);
            Physics.SyncTransforms();
            camera.Chase(car, 0f, 0f, Delta);
            Assert.That(view.position.z - Origin.z, Is.InRange(-1.9f, -1.3f));
        }

        [Test]
        public void CabinAndResetDiscardTheObstructedChasePose()
        {
            Vector3 open = view.position;
            var wall = Barrier("Wall", 2f);
            Physics.SyncTransforms();
            camera.Chase(car, 0f, 0f, Delta);
            camera.ResetChase();
            var seat = new Vector3(-.3f, 1.2f, .2f);
            eye.fieldOfView = 40f;
            camera.Cabin(car, seat, 15f, -5f);
            Assert.That(Vector3.Distance(view.position, car.TransformPoint(seat)), Is.LessThan(.001f));
            Assert.That(Quaternion.Angle(view.rotation, Quaternion.Euler(7f, 15f, 0f)), Is.LessThan(.1f));
            wall.enabled = false;
            Physics.SyncTransforms();
            camera.Chase(car, 0f, 0f, Delta);
            Assert.That(Vector3.Distance(view.position, open), Is.LessThan(.001f));
            Assert.That(eye.fieldOfView, Is.EqualTo(40f));
        }

        [Test]
        public void ExitHoldsTheBlockedFrameThenRestoresFootAimAndZoom()
        {
            Barrier("Wall", 2f);
            Physics.SyncTransforms();
            camera.Chase(car, 0f, 0f, Delta);
            Vector3 from = view.position;
            var feetEye = Origin + new Vector3(-2f, 1.59f, 0f);
            var aim = Quaternion.Euler(7f, 23f, 0f);
            camera.BeginExit();
            camera.ResetChase();
            camera.Foot(feetEye, aim, Delta, true);
            Assert.That(Vector3.Distance(view.position, from), Is.LessThan(.001f));
            camera.Foot(feetEye, aim, .25f, false);
            eye.fieldOfView = 40f;
            camera.Foot(feetEye, aim, Delta, false);
            Assert.That(Vector3.Distance(view.position, feetEye), Is.LessThan(.001f));
            Assert.That(Quaternion.Angle(view.rotation, aim), Is.LessThan(.1f));
            Assert.That(eye.fieldOfView, Is.EqualTo(40f));
        }

        [Test]
        public void WideNearPlaneClearsAnOffAxisPost()
        {
            eye.nearClipPlane = .3f;
            eye.fieldOfView = 60f;
            eye.aspect = 2f;
            Vector3 corner = eye.ViewportToWorldPoint(new Vector3(1f, 1f, eye.nearClipPlane));
            var post = Create("Post");
            post.layer = CollisionLayers.ToUnityLayer(CollisionLayers.World);
            post.transform.position = corner;
            post.AddComponent<BoxCollider>().size = new Vector3(.08f, 2f, .08f);
            Physics.SyncTransforms();
            camera.Chase(car, 0f, 0f, Delta);
            Assert.That(view.position.z, Is.GreaterThan(corner.z + .04f));
        }

        BoxCollider Barrier(string name, float distance, int layer = CollisionLayers.World)
        {
            var item = Create(name);
            item.layer = CollisionLayers.ToUnityLayer(layer);
            item.transform.position = Origin + new Vector3(0f, 1.5f, -distance);
            var collider = item.AddComponent<BoxCollider>();
            collider.size = new Vector3(6f, 6f, .2f);
            return collider;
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
