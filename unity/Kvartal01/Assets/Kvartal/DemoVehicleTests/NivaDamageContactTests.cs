using System.Collections;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.DemoPistol;
using Kvartal.DemoReactions;
using Kvartal.Vehicles.Pilot;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Kvartal.DemoVehicle.Tests
{
    // Enter Play Mode so PhysX dispatches collision callbacks. No direct damage injection.
    public sealed class NivaDamageContactTests
    {
        GameObject root;
        NivaPilotCar car;
        Rigidbody body;
        Material metal;
        Mesh mesh;
        Renderer window;
        Light head, tail;
        SimulationMode prior;
        bool manual;

        GameObject Node(string name, Transform parent, Vector3 local = default)
        {
            var item = new GameObject(name);
            item.transform.SetParent(parent, false);
            item.transform.localPosition = local;
            return item;
        }

        BoxCollider Block(Vector3 local, Vector3 size)
        {
            var item = Node("Block", root.transform, local);
            item.layer = CollisionLayers.ToUnityLayer(CollisionLayers.World);
            var collider = item.AddComponent<BoxCollider>();
            collider.size = size;
            return collider;
        }

        void Build()
        {
            prior = Physics.simulationMode;
            manual = true;
            Physics.simulationMode = SimulationMode.Script;
            root = new GameObject("Vehicle damage fixture");
            root.transform.position = new Vector3(2370, 80, 2380);
            var vehicle = Node("Car", root.transform);
            vehicle.SetActive(false);
            vehicle.layer = CollisionLayers.ToUnityLayer(CollisionLayers.Vehicle);
            var shell = vehicle.AddComponent<BoxCollider>();
            shell.center = NivaPilotCar.ColliderCenter;
            shell.size = NivaPilotCar.ColliderSize;
            body = vehicle.AddComponent<Rigidbody>();
            body.useGravity = false;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            // Restrict yaw and pitch so the impulse and contact footprint are repeatable.
            body.constraints = RigidbodyConstraints.FreezeRotation |
                RigidbodyConstraints.FreezePositionX | RigidbodyConstraints.FreezePositionY;
            var model = Node("Model", vehicle.transform).transform;
            foreach (string name in new[] { "WheelFL", "WheelRL", "WheelFR", "WheelRR",
                "SteeringWheel", "GaugeNeedle1", "GaugeNeedle2" }) Node(name, model);

            // Small readable panels exercise live rig binding without importing the game scene.
            mesh = new Mesh
            {
                vertices = new[] { new Vector3(-.7f, .5f, 1.6f), new Vector3(.7f, .5f, 1.6f),
                    new Vector3(0, .9f, 1.6f) },
                triangles = new[] { 0, 1, 2 }
            };
            metal = new Material(Shader.Find("Sprites/Default")) { name = "niva_bodyshell" };
            foreach (string name in new[] { "ShellFrame", "FrontBumper", "RearBumper", "DoorL", "DoorR", "Tailgate" })
            {
                var panel = Node(name, model);
                panel.AddComponent<MeshFilter>().sharedMesh = mesh;
                panel.AddComponent<MeshRenderer>().sharedMaterial = metal;
            }
            window = Node("WindowDoorL", model, new Vector3(-.75f, 1.2f, 0)).AddComponent<MeshRenderer>();
            var front = Node("HeadlampL", model, new Vector3(-.57f, .69f, 1.61f));
            var rear = Node("TailLampL", model, new Vector3(-.47f, .7f, -1.83f));
            front.AddComponent<MeshRenderer>();
            rear.AddComponent<MeshRenderer>();
            car = vehicle.AddComponent<NivaPilotCar>();
            car.ExternalClock = true;
            car.SetModel(model);
            car.EnableDamage();
            vehicle.SetActive(true);
            car.SetDriver(true);
            head = front.GetComponentInChildren<Light>();
            tail = rear.GetComponentInChildren<Light>();
            Physics.SyncTransforms();
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (manual) Physics.simulationMode = prior;
            if (root) Object.Destroy(root);
            if (metal) Object.Destroy(metal);
            if (mesh) Object.Destroy(mesh);
            if (Application.isPlaying)
            {
                yield return null;
                yield return new ExitPlayMode();
            }
        }

        [UnityTest]
        public IEnumerator CornerAndBroadWallProduceDifferentLoads()
        {
            yield return new EnterPlayMode();
            Build();
            var barrier = Block(new Vector3(-.69f, .58f, 2.6f), new Vector3(.16f, .22f, .5f));
            void Crash()
            {
                Physics.SyncTransforms();
                body.linearVelocity = Vector3.forward * 14;
                for (int i = 0; i < 10; i++) Physics.Simulate(.01f);
                Assert.That(body.linearVelocity.z, Is.LessThan(1f), "car reached the barrier");
            }
            Crash();
            Assert.That(car.Pull, Is.LessThan(-.5));
            Assert.That(car.Faults, Does.Contain("Pulls left"));
            Assert.That(car.FlatMask, Is.EqualTo(1));
            Assert.That(head.enabled, Is.False);
            Assert.That(car.transform.Find("Sparks"), Is.Not.Null);

            body.position = root.transform.position;
            car.Recover();
            Assert.That(car.Pull, Is.Zero);
            Assert.That(head.enabled, Is.True);
            barrier.transform.localPosition = new Vector3(0, .58f, 2.6f);
            barrier.size = new Vector3(4, .22f, .5f);
            Physics.SyncTransforms();
            Physics.Simulate(.01f);
            Crash();
            Assert.That(car.EngineLoss, Is.InRange(.001, .25));
            Assert.That(car.Pull, Is.Zero);
            Assert.That(car.FlatMask, Is.Zero);
        }

        [UnityTest]
        public IEnumerator BrokenSideWindowAndFailedEngineStillShieldTheTarget()
        {
            yield return new EnterPlayMode();
            Build();
            var witness = Block(new Vector3(2, 1, 0), new Vector3(.2f, 2, .5f)).gameObject.AddComponent<D1Target>();
            var bullets = new BulletSimulator();
            var world = new UnityBulletWorld { mask = D2Encounter.BulletMask };
            Physics.SyncTransforms();
            void Fire(Vector3 from, Vector3 direction)
            {
                bullets.Fire(UnityAxes.ToCore(root.transform.TransformPoint(from)),
                    UnityAxes.ToCore(direction * 32), 0, 0, 25, "police");
                for (int i = 0; i < 14 && bullets.Shots.Count != 0; i++) bullets.Step(.02, world);
                Assert.That(bullets.Shots, Is.Empty);
            }
            car.ToggleLights();
            Assert.That(head.enabled, Is.False);
            car.SetControls(Vector2.zero, true);
            car.StepChassis();
            Assert.That(tail.enabled, Is.True);
            Fire(new Vector3(-.47f, .7f, -3), Vector3.forward);
            Assert.That(tail.enabled, Is.False);
            for (int i = 0; i < 4; i++) Fire(new Vector3(0, .7f, 3), Vector3.back);
            Assert.That(car.EngineFailed, Is.True);
            for (int i = 0; i < 3; i++) Fire(new Vector3(-3, 1.2f, 0), Vector3.right);
            Assert.That(window.enabled, Is.False);
            Assert.That(car.transform.Find("Glass bits"), Is.Not.Null);
            Assert.That(car.ShotCount, Is.EqualTo(8));
            Assert.That(witness.Hits, Is.Zero);
            Fire(new Vector3(-3, 1.75f, 0), Vector3.right);
            Assert.That(witness.Health, Is.EqualTo(75), "unobstructed shot above roof");
            yield return new WaitForFixedUpdate();
            Assert.That(car.Smoking, Is.True);
            car.Recover();
            Assert.That(car.Smoking || car.EngineFailed, Is.False);
            Assert.That(window.enabled && head.enabled, Is.True);
            Assert.That(car.Faults, Is.Empty);
            Assert.That(car.ShotCount, Is.Zero);
        }
    }
}
