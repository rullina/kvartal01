using System.Collections.Generic;
using System.Reflection;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.Vehicles.Pilot;
using NUnit.Framework;
using UnityEngine;

namespace Kvartal.DemoVehicle.Tests
{
    public sealed class PatrolVehicleTests
    {
        static readonly Vector3 Origin = new Vector3(4000, 50, 4000);
        readonly List<GameObject> objects = new List<GameObject>();
        NivaPilot pilot;
        NivaPilotCar niva, patrol;
        CharacterController walker;
        Rigidbody body;
        Camera view;
        CursorLockMode cursor;
        SimulationMode previous;

        [SetUp]
        public void SetUp()
        {
            previous = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            cursor = Cursor.lockState;
            Block(Vector3.down * .5f, new Vector3(80, 1, 80));
            var vehicle = Create("Niva", Vector3.up * .01f);
            vehicle.layer = CollisionLayers.ToUnityLayer(CollisionLayers.Vehicle);
            var box = vehicle.AddComponent<BoxCollider>();
            box.size = NivaPilotCar.ColliderSize;
            box.center = NivaPilotCar.ColliderCenter;
            var model = new GameObject("Model").transform;
            model.SetParent(vehicle.transform, false);
            foreach (string part in new[] { "WheelFL", "WheelRL", "WheelFR", "WheelRR",
                         "SteeringWheel", "GaugeNeedle1", "GaugeNeedle2" })
                new GameObject(part).transform.SetParent(model, false);
            niva = vehicle.AddComponent<NivaPilotCar>();
            niva.SetModel(model);
            Call(niva, "Awake");

            walker = Create("Player", new Vector3(-5.6f, .035f, 0)).AddComponent<CharacterController>();
            walker.gameObject.layer = CollisionLayers.ToUnityLayer(CollisionLayers.Player);
            view = Create("Camera", Vector3.zero).AddComponent<Camera>();
            pilot = Create("Pilot", Vector3.zero).AddComponent<NivaPilot>();
            pilot.Configure(niva, walker, view);
            pilot.DrivingCheck = true;
            Call(pilot, "Start");
            Physics.SyncTransforms();
            patrol = PatrolVehicle.Install(pilot);
            objects.Add(patrol.gameObject);
            // EditMode invokes no automatic MonoBehaviour Awake.
            Call(patrol, "Awake");
            body = patrol.GetComponent<Rigidbody>();
            Physics.SyncTransforms();
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = objects.Count - 1; i >= 0; i--)
                if (objects[i]) Object.DestroyImmediate(objects[i]);
            objects.Clear();
            Cursor.lockState = cursor;
            Physics.simulationMode = previous;
        }

        GameObject Create(string name, Vector3 offset)
        {
            var item = new GameObject(name);
            objects.Add(item);
            item.transform.position = Origin + offset;
            return item;
        }

        Collider Block(Vector3 offset, Vector3 size)
        {
            var item = Create("World", offset);
            item.layer = CollisionLayers.ToUnityLayer(CollisionLayers.World);
            var box = item.AddComponent<BoxCollider>();
            box.size = size;
            return box;
        }

        static void Call(MonoBehaviour target, string method) =>
            target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);

        void Board(float x = 3.8f)
        {
            walker.transform.position = Origin + new Vector3(x, .035f, 0);
            Physics.SyncTransforms();
            Call(pilot, "Interact");
            Assert.That(pilot.IsDriving, Is.True);
            Assert.That(walker.enabled, Is.False);
        }

        [Test]
        public void PatrolHasOwnBodyAndDoesNotStealTheOriginalRoute()
        {
            Assert.That(body.mass, Is.EqualTo(1845f));
            Assert.That(niva.GetComponent<Rigidbody>().mass, Is.EqualTo(1210f));
            Assert.That(patrol.GetComponent<BulletSurface>().vehicle, Is.True);
            Assert.That(patrol.WheelPivot(0).localPosition.z, Is.EqualTo(1.19f).Within(.002f));
            Assert.That(patrol.WheelPivot(3).localPosition.z, Is.EqualTo(-1.19f).Within(.002f));
            Assert.That(pilot.AtDriverDoor(), Is.False);
            Assert.That(pilot.AtDriverDoor(Origin + new Vector3(1.1f, .035f, 0)), Is.False);
            Assert.That(pilot.AtDriverDoor(Origin + new Vector3(6.6f, .035f, 0)), Is.False);
            Assert.That(pilot.AtDriverDoor(Origin + new Vector3(3.8f, .035f, 0)), Is.True);
            Assert.That(pilot.Car, Is.SameAs(niva));
            Assert.Throws<System.InvalidOperationException>(() => PatrolVehicle.Install(pilot));
            Board(-2);
            Assert.That(pilot.ActiveCar, Is.SameAs(niva));
        }

        [Test]
        public void OccupiedParkingCannotOverlapOrRebindThePilot()
        {
            var other = Create("Other", Vector3.zero).AddComponent<NivaPilot>();
            other.Configure(niva, walker, view);
            Assert.Throws<System.InvalidOperationException>(() => PatrolVehicle.Install(other));
            Assert.That(other.SeatAt, Is.Null);
            Assert.That(other.SeatEye, Is.Null);
            Board();
            Assert.That(pilot.ActiveCar, Is.SameAs(patrol));
        }

        [TestCase(0f, 0f)]
        [TestCase(-.7225f, 1.19f)]
        public void RaisedPropAtCentreOrWheelCannotBecomeTheParkingSurface(float x, float z)
        {
            patrol.gameObject.SetActive(false);
            var other = Create("Other", Vector3.zero).AddComponent<NivaPilot>();
            other.Configure(niva, walker, view);
            Block(new Vector3(5.25f + x, .18f, z), new Vector3(.45f, .36f, .45f));
            Physics.SyncTransforms();
            var error = Assert.Throws<System.InvalidOperationException>(() => PatrolVehicle.Install(other));
            StringAssert.Contains("support", error.Message);
            Assert.That(other.SeatAt, Is.Null);
        }

        [Test]
        public void ParkingRejectsThePlayerButEntryIgnoresThePlayersOwnCapsule()
        {
            patrol.gameObject.SetActive(false);
            var other = Create("Other", Vector3.zero).AddComponent<NivaPilot>();
            other.Configure(niva, walker, view);
            walker.transform.position = Origin + new Vector3(5.25f, .035f, 0);
            Physics.SyncTransforms();
            Assert.Throws<System.InvalidOperationException>(() => PatrolVehicle.Install(other));
            Assert.That(other.SeatAt, Is.Null);
            patrol.gameObject.SetActive(true);
            Board();
            Assert.That(pilot.ActiveCar, Is.SameAs(patrol));
        }

        [Test]
        public void NearestAccessibleDoorWinsAndMovingOrObstructedCarsAreSkipped()
        {
            // Face both driver doors into the same gap.
            niva.transform.rotation = Quaternion.Euler(0, 180, 0);
            patrol.transform.position = Origin + new Vector3(4, .01f, 0);
            Physics.SyncTransforms();
            var feet = Origin + new Vector3(2.4f, .035f, 0);
            Assert.That(pilot.SeatAt(feet), Is.SameAs(patrol));
            body.linearVelocity = Vector3.forward;
            Assert.That(pilot.SeatAt(feet), Is.SameAs(niva));
            body.linearVelocity = Vector3.zero;
            var barrier = Block(new Vector3(2.84f, 1, 0), new Vector3(.1f, 2, 1));
            Physics.SyncTransforms();
            Assert.That(pilot.SeatAt(feet), Is.SameAs(niva));
            barrier.enabled = false;
            patrol.enabled = false;
            Assert.That(pilot.SeatAt(feet), Is.SameAs(niva));
        }

        [Test]
        public void CameraFollowsTheSelectedCarAndBothExitsRespectClearance()
        {
            Board();
            Assert.That(pilot.ActiveCar, Is.SameAs(patrol));
            Call(pilot, "LateUpdate");
            Assert.That(patrol.transform.InverseTransformPoint(view.transform.position).z, Is.LessThan(-3));
            pilot.CheckInput = new NivaPilot.PilotInput(Vector2.zero, Vector2.zero, false, false, true);
            Call(pilot, "Update");
            Call(pilot, "LateUpdate");
            var eye = patrol.transform.InverseTransformPoint(view.transform.position);
            Assert.That(Vector3.Distance(eye, new Vector3(-.415f, 1.525f, -.095f)), Is.LessThan(.002f));
            Assert.That(view.transform.position, Is.EqualTo(pilot.PlayerPosition));
            body.linearVelocity = Vector3.forward;
            Call(pilot, "Interact");
            Assert.That(pilot.IsDriving, Is.True);
            body.linearVelocity = Vector3.zero;
            var size = new Vector3(.4f, 1.6f, .65f);
            Block(new Vector3(5.25f - 1.84f, .8f, 0), size);
            var right = Block(new Vector3(5.25f + 1.84f, .8f, 0), size);
            Physics.SyncTransforms();
            Call(pilot, "Interact");
            Assert.That(pilot.IsDriving, Is.True);
            right.enabled = false;
            Physics.SyncTransforms();
            Call(pilot, "Interact");
            Assert.That(pilot.IsDriving, Is.False);
            Assert.That(walker.enabled, Is.True);
            Assert.That(walker.transform.position.x, Is.GreaterThan(body.position.x + 1));
            Board(-1.5f);
            Assert.That(pilot.ActiveCar, Is.SameAs(niva));
            Assert.That(pilot.CabinView, Is.False);
            pilot.CheckInput = new NivaPilot.PilotInput(Vector2.zero, Vector2.zero, false, false, true);
            Call(pilot, "Update");
            Call(pilot, "LateUpdate");
            var homeEye = niva.transform.InverseTransformPoint(view.transform.position);
            Assert.That(Vector3.Distance(homeEye, new Vector3(-.411f, 1.28f, -.065f)), Is.LessThan(.002f));
            Assert.That(view.transform.position, Is.EqualTo(pilot.PlayerPosition));
            Call(pilot, "Interact");
            Assert.That(walker.transform.position.x, Is.LessThan(Origin.x - 1));
        }

        [Test]
        public void PatrolShotsAffectOnlyItsOwnLensesTyresAndEngineUntilRepair()
        {
            var world = new UnityBulletWorld { mask = CollisionLayers.ToUnityMask(LayerMasks.WorldAndVehicle) };
            var simulation = new BulletSimulator();
            BulletHitInfo hit = null;
            string material = null;
            simulation.HitLanded += info => hit = info;
            simulation.SurfaceImpact += (_, surface) => material = surface;
            var car = patrol.transform;
            body.rotation = car.rotation = Quaternion.Euler(0, 90, 0);
            Physics.SyncTransforms();
            void Shoot(Vector3 local, Vector3 direction)
            {
                hit = null;
                material = null;
                simulation.Fire(UnityAxes.ToCore(car.TransformPoint(local)),
                    UnityAxes.ToCore(car.TransformDirection(direction) * 32), 0, 0, 25, "rifle");
                simulation.Step(.25, world);
                Assert.That(simulation.Shots.Count, Is.Zero);
                Assert.That(hit, Is.Not.Null);
                Assert.That(hit.Collider.Target, Is.SameAs(patrol));
                Assert.That(hit.IsTarget || hit.Killed, Is.False);
                Assert.That(material, Is.EqualTo(SurfaceKinds.Metal));
            }

            Shoot(new Vector3(-3, .37f, 1.19f), Vector3.right);
            Assert.That(patrol.FlatMask, Is.EqualTo(1));
            Assert.That(patrol.Pull, Is.LessThan(0));
            var names = new[] { "HeadlampL", "TailLampL", "HeadlampR", "TailLampR" };
            var lenses = System.Array.ConvertAll(names, name => car.Find("Patrol/" + name).GetComponent<Renderer>());
            for (int i = 0; i < lenses.Length; i++)
            {
                // Shoot through the visible centre, starting outside the solid body.
                var origin = lenses[i].transform.localPosition;
                origin.z = (i & 1) == 0 ? 3 : -3;
                Shoot(origin, origin.z > 0 ? Vector3.back : Vector3.forward);
                Call(pilot, "LateUpdate");
                Assert.That(patrol.BrokenLampMask, Is.EqualTo((1 << (i + 1)) - 1));
                for (int j = 0; j < lenses.Length; j++)
                    Assert.That(lenses[j].enabled, Is.EqualTo(j > i), names[j]);
            }
            for (int i = 0; i < 4; i++) Shoot(new Vector3(0, .79f, 3), Vector3.back);
            Assert.That(patrol.EngineLoss, Is.EqualTo(1));
            Assert.That(patrol.ShotCount, Is.EqualTo(9));
            Assert.That(niva.ShotCount | niva.BrokenLampMask | niva.FlatMask, Is.Zero);
            Assert.That(niva.EngineLoss, Is.Zero);

            walker.transform.position = car.TransformPoint(new Vector3(-1.5f, .025f, 0));
            Physics.SyncTransforms();
            Call(pilot, "Interact");
            Assert.That(pilot.ActiveCar, Is.SameAs(patrol));
            Run(Vector2.up, false, 75);
            Assert.That(patrol.Speed, Is.LessThan(.2f));
            patrol.Recover();
            Call(pilot, "LateUpdate");
            Assert.That(patrol.FlatMask | patrol.ShotCount | patrol.BrokenLampMask, Is.Zero);
            Assert.That(patrol.EngineLoss, Is.Zero);
            Assert.That(patrol.Pull, Is.Zero);
            foreach (var lens in lenses) Assert.That(lens.enabled, Is.True);
            Run(Vector2.up, false, 75);
            Assert.That(patrol.Speed, Is.GreaterThan(1f));
        }

        [Test]
        public void SharedPedalsDriveBrakeAndRecoverOnlyTheSelectedCar()
        {
            Board();
            var start = body.position;
            Run(Vector2.up, false, 100);
            Assert.That(body.position.z - start.z, Is.GreaterThan(1));
            Assert.That(patrol.Speed, Is.GreaterThan(2));
            Run(Vector2.up, true, 250);
            Assert.That(patrol.Speed, Is.LessThan(.15f));
            body.rotation = Quaternion.Euler(0, 15, 175);
            body.linearVelocity = Vector3.right * 2;
            body.angularVelocity = Vector3.up;
            patrol.Recover();
            Assert.That(patrol.Speed, Is.Zero);
            Assert.That(body.angularVelocity, Is.EqualTo(Vector3.zero));
            Assert.That(body.transform.up.y, Is.GreaterThan(.999f));
            Assert.That(patrol.PedalInput, Is.Zero);
            Assert.That(patrol.HandbrakeInput, Is.False);
            Assert.That(patrol.Gear, Is.EqualTo(1));
            Assert.That(niva.Speed, Is.Zero);
            Assert.That(niva.PedalInput, Is.Zero);
            Assert.That(pilot.ActiveCar, Is.SameAs(patrol));
        }

        void Run(Vector2 move, bool brake, int ticks)
        {
            pilot.CheckInput = new NivaPilot.PilotInput(move, Vector2.zero, brake, false, false);
            Call(pilot, "Update");
            for (int i = 0; i < ticks; ++i)
            {
                Call(pilot, "FixedUpdate");
                patrol.StepChassis();
                Physics.Simulate(.02f);
            }
        }
    }
}
