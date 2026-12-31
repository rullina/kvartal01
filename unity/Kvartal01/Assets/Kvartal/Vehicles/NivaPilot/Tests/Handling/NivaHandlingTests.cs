using System;
using System.Collections.Generic;
using System.Reflection;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kvartal.Vehicles.Pilot.Tests
{
    // Scripted runs of the game's car in PhysX: turns, brake, bumps, surfaces, a parked hit and reset.
    // Each run logs one KV-HANDLING line with its measurements.
    public sealed class NivaHandlingTests
    {
        readonly List<GameObject> objects = new List<GameObject>();
        NivaPilotCar car;
        Rigidbody body;
        BulletSurface road;
        SimulationMode simulationMode;

        // Far from anything an open scene may hold.
        static readonly Vector3 Origin = new Vector3(2000f, 0f, 2000f);
        static float Step => Time.fixedDeltaTime;

        [SetUp]
        public void SetUp()
        {
            // Physics.Simulate does nothing in the other modes.
            simulationMode = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;

            road = Box("Road", new Vector3(0f, -.5f, 0f), new Vector3(600f, 1f, 600f)).AddComponent<BulletSurface>();
            road.surface = SurfaceKinds.Asphalt;

            var vehicle = Create("Niva", new Vector3(0f, .01f, 0f));
            vehicle.layer = CollisionLayers.ToUnityLayer(CollisionLayers.Vehicle);
            body = vehicle.AddComponent<Rigidbody>();
            var shell = vehicle.AddComponent<BoxCollider>();
            shell.center = NivaPilotCar.ColliderCenter;
            shell.size = NivaPilotCar.ColliderSize;
            var model = new GameObject("Model").transform;
            model.SetParent(vehicle.transform, false);
            foreach (string part in new[] { "WheelFL", "WheelRL", "WheelFR", "WheelRR",
                         "SteeringWheel", "GaugeNeedle1", "GaugeNeedle2" })
                new GameObject(part).transform.SetParent(model, false);
            car = vehicle.AddComponent<NivaPilotCar>();
            car.SetModel(model);
            typeof(NivaPilotCar).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(car, null);
            Physics.SyncTransforms();
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = objects.Count - 1; i >= 0; --i)
                if (objects[i] != null) Object.DestroyImmediate(objects[i]);
            objects.Clear();
            Physics.simulationMode = simulationMode;
        }

        GameObject Create(string name, Vector3 at)
        {
            var item = new GameObject(name);
            item.transform.position = Origin + at;
            objects.Add(item);
            return item;
        }

        GameObject Box(string name, Vector3 center, Vector3 size)
        {
            var item = Create(name, center);
            item.layer = CollisionLayers.ToUnityLayer(CollisionLayers.World);
            item.AddComponent<BoxCollider>().size = size;
            return item;
        }

        void Tick()
        {
            car.StepChassis();
            Physics.SyncTransforms();
            Physics.Simulate(Step);
        }

        void Run(float seconds)
        {
            for (int i = 0, n = Mathf.RoundToInt(seconds / Step); i < n; i++) Tick();
        }

        // Throttle that holds a target speed, with the given steering key.
        void Cruise(float kmh, float key) =>
            car.SetControls(new Vector2(key, Mathf.Clamp01((kmh / 3.6f - car.Speed) * .6f)), false);

        // Put the settled car at speed and let the gearbox catch up.
        void Launch(float kmh)
        {
            car.SetDriver(true);
            Run(1f);
            for (int i = 0; i < 30; i++)
            {
                body.linearVelocity = body.rotation * Vector3.forward * (kmh / 3.6f);
                Cruise(kmh, 0f);
                Tick();
            }
        }

        float Roll => Mathf.Abs(Vector3.SignedAngle(Vector3.up,
            Vector3.ProjectOnPlane(body.rotation * Vector3.up, body.rotation * Vector3.forward), body.rotation * Vector3.forward));

        float Sideslip
        {
            get
            {
                Vector3 v = Quaternion.Inverse(body.rotation) * body.linearVelocity;
                v.y = 0f;
                return v.magnitude < 3f ? 0f : Mathf.Abs(Mathf.Atan2(v.x, v.z)) * Mathf.Rad2Deg;
            }
        }

        static void Note(FormattableString line)
        {
            string text = "KV-HANDLING " + FormattableString.Invariant(line);
            TestContext.WriteLine(text);
            Debug.Log(text);
        }

        [Test]
        public void SharpTurnsStayOnTheWheels(
            [Values("held", "fishhook", "slalom")] string run, [Values(30f, 40f, 60f, 80f, 100f)] float kmh)
        {
            Launch(kmh);
            float roll = 0f, slide = 0f;
            int ticks = Mathf.RoundToInt(6f / Step), second = Mathf.RoundToInt(1f / Step);
            for (int i = 0; i < ticks; i++)
            {
                float key = run == "held" ? 1f : run == "fishhook" ? (i < second ? 1f : -1f) : (i / second % 2 == 0 ? 1f : -1f);
                Cruise(kmh, key);
                Tick();
                roll = Mathf.Max(roll, Roll);
                slide = Mathf.Max(slide, Sideslip);
            }
            Note($"turn={run} kmh={kmh:F0} roll={roll:F1} sideslip={slide:F1} end_kmh={car.Speed * 3.6f:F0}");
            Assert.That(roll, Is.LessThan(12f), "roll");
            Assert.That(slide, Is.LessThan(15f), "sideslip");
        }

        float StopDistance(float kmh)
        {
            Launch(kmh);
            Vector3 start = body.position;
            float heading = body.rotation.eulerAngles.y, time = 0f;
            car.SetControls(new Vector2(0f, -1f), false);
            while (car.Speed > .2f && time < 20f)
            {
                Tick();
                time += Step;
            }
            float distance = Vector3.Distance(start, body.position);
            float yaw = Mathf.Abs(Mathf.DeltaAngle(heading, body.rotation.eulerAngles.y));
            Note($"brake road={road.surface} kmh={kmh:F0} m={distance:F2} s={time:F2} yaw={yaw:F1}");
            Assert.That(yaw, Is.LessThan(5f), "straight stop");
            return distance;
        }

        [Test]
        public void BrakesFromEighty() => Assert.That(StopDistance(80f), Is.InRange(27f, 37f));

        [Test]
        public void TaggedGroundChangesTheStop(
            [Values(SurfaceKinds.Water, SurfaceKinds.Gravel, SurfaceKinds.Grass)] string kind)
        {
            float dry = StopDistance(50f);
            car.SetDriver(false);
            body.linearVelocity = body.angularVelocity = Vector3.zero;
            body.position = Origin + new Vector3(0f, .01f, 0f);
            body.rotation = Quaternion.identity;
            car.transform.SetPositionAndRotation(body.position, body.rotation);
            road.surface = kind;
            Physics.SyncTransforms();
            float soft = StopDistance(50f);
            Assert.That(soft, Is.GreaterThan(dry * 1.15f));
        }

        [Test]
        public void BumpsKeepTheWheelsDown([Values(30f, 60f)] float kmh, [Values(false, true)] bool oneSide)
        {
            // An 8 cm ridge across the lane, or under the right wheels only.
            Box("Ridge", new Vector3(oneSide ? 2.05f : 0f, .04f, 30f), new Vector3(oneSide ? 4f : 8f, .08f, .5f));
            Physics.SyncTransforms();
            Launch(kmh);
            float roll = 0f, pitch = 0f, air = 0f, settled = 0f;
            float deadline = 6f, time = 0f, passed = -1f;
            while (time < deadline)
            {
                Cruise(kmh, 0f);
                Tick();
                time += Step;
                float nose = Mathf.Abs(Mathf.DeltaAngle(0f, body.rotation.eulerAngles.x));
                roll = Mathf.Max(roll, Roll);
                pitch = Mathf.Max(pitch, nose);
                if (car.Contacts == 0) air += Step;
                if (passed < 0f && body.position.z > Origin.z + 31.5f)
                {
                    passed = time;
                    deadline = time + 1.5f;
                }
            }
            settled = Mathf.Max(Mathf.Abs(Mathf.DeltaAngle(0f, body.rotation.eulerAngles.x)), Roll);
            Note($"bump kmh={kmh:F0} one_side={oneSide} roll={roll:F2} pitch={pitch:F2} air_s={air:F2} after={settled:F2}");
            Assert.That(passed, Is.GreaterThan(0f), "crossed the ridge");
            Assert.That(air, Is.EqualTo(0f), "all wheels off the ground");
            Assert.That(roll, Is.LessThan(8f));
            Assert.That(pitch, Is.LessThan(8f));
            Assert.That(settled, Is.LessThan(1f), "settled 1.5 s later");
        }

        // A slow machine reads a key for one long frame: 16 physics steps, then the hand brake again.
        [Test]
        public void AShortTapMovesTheStoppedCar()
        {
            car.SetDriver(true);
            void Frames(int count, float throttle, bool handbrake)
            {
                for (int i = 0; i < count; i++)
                {
                    car.SetControls(new Vector2(0f, throttle), handbrake);
                    for (int step = 0; step < 16; step++) Tick();
                }
            }

            Frames(6, 0f, true);
            foreach (int frames in new[] { 1, 1, 2, 1, 1, 1 })
            {
                Vector3 start = body.position;
                bool asleep = body.IsSleeping();
                Frames(frames, 1f, false);
                Frames(6, 0f, true);
                float moved = Vector3.Distance(start, body.position);
                Note($"tap frames={frames} m={moved:F3} asleep_before={asleep} gear={car.Gear}");
                Assert.That(moved, Is.GreaterThan(.08f), $"a {frames}-frame tap moves the car");
            }
        }

        [Test]
        public void ADisabledCarStillBlocksRoundsAndRecoverRestoresDrive()
        {
            var rotation = Quaternion.Euler(0, 90, 0);
            body.rotation = rotation;
            car.transform.rotation = rotation;
            var witness = Box("Behind car", new Vector3(-3, 1, 0), new Vector3(.2f, 2, 1));
            Physics.SyncTransforms();
            var world = new UnityBulletWorld { mask = CollisionLayers.ToUnityMask(LayerMasks.WorldAndVehicle) };
            var simulation = new BulletSimulator();
            BulletHitInfo hit = null;
            string material = null;
            simulation.HitLanded += info => hit = info;
            simulation.SurfaceImpact += (_, surface) => material = surface;
            void Shoot(Vector3 local, Vector3 direction, string source)
            {
                hit = null;
                material = null;
                simulation.Fire(UnityAxes.ToCore(car.transform.TransformPoint(local)),
                    UnityAxes.ToCore(rotation * direction * 32), 0, 0, 25, source);
                simulation.Step(.25, world);
                Assert.That(simulation.Shots.Count, Is.Zero);
                Assert.That(hit, Is.Not.Null);
            }

            Shoot(new Vector3(0, 1.7f, 3), Vector3.back, "police");
            Assert.That(((UnityBulletCollider)hit.Collider).Collider, Is.SameAs(witness.GetComponent<BoxCollider>()));
            Assert.That(car.ShotCount, Is.Zero);
            var rest = car.WheelPivot(0).localScale;
            Shoot(new Vector3(-3, .35f, 1.1f), Vector3.right, "rifle");
            Assert.That(car.FlatMask, Is.EqualTo(1));
            Assert.That(car.WheelPivot(0).localScale.y, Is.LessThan(rest.y));
            Assert.That(car.Pull, Is.LessThan(0));
            Shoot(new Vector3(.57f, .7f, 3), Vector3.back, "rifle");
            Assert.That(car.BrokenLampMask, Is.EqualTo(4));
            for (int i = 0; i < 5; i++)
            {
                Shoot(new Vector3(0, .7f, 3), Vector3.back, "police");
                Assert.That(hit.Collider.Target, Is.SameAs(car));
                Assert.That(hit.IsTarget || hit.Killed, Is.False);
                Assert.That(material, Is.EqualTo(SurfaceKinds.Metal));
            }
            Assert.That(car.EngineLoss, Is.EqualTo(1));
            Assert.That(car.ShotCount, Is.EqualTo(7));
            car.SetDriver(true);
            car.SetControls(Vector2.up, false);
            Run(1.5f);
            Assert.That(car.Speed, Is.LessThan(.2f));
            car.Recover();
            Assert.That(car.EngineLoss, Is.Zero);
            Assert.That(car.WheelPivot(0).localScale, Is.EqualTo(rest));
            Assert.That(car.Pull, Is.Zero);
            Assert.That(car.FlatMask | car.BrokenLampMask | car.ShotCount, Is.Zero);
            car.SetControls(Vector2.up, false);
            Run(1.5f);
            Assert.That(car.Speed, Is.GreaterThan(1f));
        }

        [Test]
        public void AHitPushesTheParkedCar()
        {
            car.SetDriver(false);
            Run(1f);
            Assert.That(body.IsSleeping(), Is.True, "parked car rests");
            Vector3 parked = body.position;

            var other = Create("Ram", new Vector3(-3f, .8f, 0f));
            other.layer = CollisionLayers.ToUnityLayer(CollisionLayers.Vehicle);
            var ram = other.AddComponent<Rigidbody>();
            ram.gameObject.AddComponent<BoxCollider>().size = new Vector3(1f, .8f, 1.5f);
            ram.mass = 800f;
            ram.useGravity = false;
            Physics.SyncTransforms();
            ram.linearVelocity = Vector3.right * 8f;
            Run(4f);

            float moved = Vector3.ProjectOnPlane(body.position - parked, Vector3.up).magnitude;
            Note($"parked_hit m={moved:F2} speed={car.Speed:F3} up={car.transform.up.y:F3} contacts={car.Contacts}");
            Assert.That(moved, Is.GreaterThan(.3f), "the hit moved the car");
            Assert.That(car.Speed, Is.LessThan(.1f), "the hand brake stops it again");
            Assert.That((body.rotation * Vector3.up).y, Is.GreaterThan(.99f));
        }

        [Test]
        public void ResetRightsAnOverturnedCar([Values(180f, 90f)] float roll)
        {
            car.SetDriver(true);
            Run(1f);
            body.position += Vector3.up * 1.6f;
            body.rotation = Quaternion.Euler(0f, 35f, roll);
            car.transform.SetPositionAndRotation(body.position, body.rotation);
            body.WakeUp();
            Physics.SyncTransforms();
            Run(2f);
            Assert.That((body.rotation * Vector3.up).y, Is.LessThan(.5f), "stays over without help");

            Vector3 heading = Vector3.ProjectOnPlane(body.rotation * Vector3.forward, Vector3.up);
            car.Recover();
            Run(2f);
            float yaw = Vector3.Angle(heading, body.rotation * Vector3.forward);
            Note($"reset from={roll:F0} up={(body.rotation * Vector3.up).y:F3} yaw_error={yaw:F1} contacts={car.Contacts}");
            Assert.That((body.rotation * Vector3.up).y, Is.GreaterThan(.99f));
            Assert.That(car.Contacts, Is.EqualTo(4));
            Assert.That(yaw, Is.LessThan(20f), "keeps its heading");
        }
    }
}
