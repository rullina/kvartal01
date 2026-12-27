using System;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kvartal.I13.Tests
{
    public sealed class DuoYardCourseTests
    {
        const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic;

        [Test]
        public void GeneratedCourtyardSupportsThePairRouteWithTheStockNiva()
        {
            if (!Application.isBatchMode) Assert.Ignore("Run in a disposable batch editor: the stock builder saves its generated scene.");
            SceneSetup[] previous = EditorSceneManager.GetSceneManagerSetup();
            var simulationMode = Physics.simulationMode;
            try
            {
                var builder = Type.GetType("Kvartal.Vehicles.Pilot.Editor.NivaPilotBuild, Kvartal.Vehicles.NivaPilot.Editor", true);
                var source = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../assets/vehicles/niva/niva_v2.glb"));
                builder.GetMethod("CreateScene", Static).Invoke(null, new object[] { source, true, "issue-288" });
                Physics.simulationMode = SimulationMode.Script;
                CheckCourse();
            }
            finally
            {
                Physics.simulationMode = simulationMode;
                if (previous.Length != 0 && previous.All(scene => !string.IsNullOrEmpty(scene.path)))
                    EditorSceneManager.RestoreSceneManagerSetup(previous);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }

        static void CheckCourse()
        {
            var courtyard = GameObject.Find("Daytime courtyard").transform;
            var yard = courtyard.Find("DemoYard");
            var school = yard.Find("School");
            var paving = yard.Find("Path").GetComponent<BoxCollider>();
            var road = yard.Find("Driveway").GetComponent<BoxCollider>();
            var pad = yard.Find("Turning area").GetComponent<BoxCollider>();
            var pavement = yard.Find("Entrance path and driveway").GetComponent<MeshFilter>();
            var pavingTriangles = pavement.sharedMesh.GetTriangles(0);
            var originalMesh = pavement.sharedMesh;
            var carObject = GameObject.Find("Niva");
            var body = carObject.GetComponent<Rigidbody>();
            var shell = carObject.GetComponent<BoxCollider>();
            var walker = GameObject.Find("Player").GetComponent<CharacterController>();
            var originalPlayer = walker.transform.position;
            var originalCar = body.position;
            var originalSchool = school.position;
            Physics.SyncTransforms();
            var originalPaving = paving.bounds;
            Assert.IsNull(courtyard.Find("DuoYard"));
            Assert.That(body.position.z, Is.EqualTo(-9f).Within(.001f));
            Assert.That(originalPlayer.x, Is.EqualTo(-5.6f).Within(.001f));
            CheckSize(road, 5, 16);
            CheckSize(pad, 11, 6);
            Debug.Log($"KV-DUO-YARD BEFORE road={road.bounds.size:F3} pad={pad.bounds.size:F3}");

            DuoYard.Install(courtyard, out var left, out var right);
            var extension = courtyard.Find("DuoYard");
            int pieces = courtyard.GetComponentsInChildren<Collider>().Length;
            var installedMesh = road.GetComponent<MeshFilter>().sharedMesh;
            DuoYard.Install(courtyard, out var againLeft, out var againRight);
            Assert.AreEqual(left, againLeft);
            Assert.AreEqual(right, againRight);
            Assert.AreEqual(pieces, courtyard.GetComponentsInChildren<Collider>().Length);
            Assert.AreSame(installedMesh, road.GetComponent<MeshFilter>().sharedMesh);
            Assert.AreEqual(originalPlayer, walker.transform.position);
            Assert.AreEqual(originalCar, body.position);
            Assert.AreEqual(originalSchool, school.position);
            Assert.AreEqual(originalPaving, paving.bounds);
            Assert.AreEqual(3, originalMesh.subMeshCount);
            Assert.AreEqual(1, pavement.sharedMesh.subMeshCount);
            CollectionAssert.AreEqual(pavingTriangles, pavement.sharedMesh.GetTriangles(0));
            Assert.AreEqual(new Vector3(-2.25f, 0, -3), left);
            Assert.AreEqual(new Vector3(2.25f, 0, -3), right);
            foreach (string marker in new[] { "D2 left", "D2 right" })
                Assert.That(Vector3.Angle(extension.Find(marker).forward, Vector3.back), Is.LessThan(.01f));

            CheckSize(road, 7, 26.002f);
            CheckSize(pad, 32, 22);
            foreach (var box in extension.GetComponentsInChildren<BoxCollider>().Concat(new[] { road, pad,
                yard.Find("Turning area curb").GetComponent<BoxCollider>() }).Concat(
                courtyard.Cast<Transform>().Where(p => p.name == "End of courtyard" && p.localPosition.z < 0)
                    .Select(p => p.GetComponent<BoxCollider>())))
            {
                var visible = box.GetComponent<MeshRenderer>().bounds;
                Assert.That(Vector3.Distance(box.bounds.min, visible.min), Is.LessThan(.001f), box.name);
                Assert.That(Vector3.Distance(box.bounds.max, visible.max), Is.LessThan(.001f), box.name);
            }

            float grassTop = courtyard.Find("Lawn around courtyard").GetComponent<MeshRenderer>().bounds.max.y;
            foreach (string name in new[] { "Driveway curb left", "Driveway curb right" })
                Assert.That(extension.Find(name).GetComponent<BoxCollider>().bounds.min.y, Is.EqualTo(grassTop).Within(.001f));
            var roadVolume = new Bounds(road.bounds.center + Vector3.up, new Vector3(7, 2, 26));
            foreach (string name in new[] { "District/Utility canopy", "District/By parking lot" })
                foreach (var renderer in yard.Find(name).GetComponentsInChildren<MeshRenderer>())
                    Assert.IsFalse(roadVolume.Intersects(renderer.bounds), name);
            var padVolume = new Bounds(pad.bounds.center + Vector3.up, new Vector3(32, 2, 22));
            foreach (var renderer in yard.Find("District/Distant building").GetComponentsInChildren<MeshRenderer>())
                Assert.IsFalse(padVolume.Intersects(renderer.bounds), renderer.name);

            int world = 1 << road.gameObject.layer;
            foreach (float x in new[] { -3.35f, -2.25f, 0, 2.25f, 3.35f })
            foreach (float z in new[] { -59.95f, -38.42f, -38.4f, -38.38f, -12.42f, -12.4f, -12.38f, -3f })
                Floor(new Vector3(x, 0, z), world);

            foreach (Vector3 feet in new[] { left, right })
            {
                Assert.IsFalse(Physics.CheckBox(feet + Vector3.up * 1.05f, new Vector3(2, 1, 2),
                    Quaternion.identity, world), "2 m of clear fall space around " + feet);
                Assert.IsFalse(Physics.BoxCast(new Vector3(feet.x, .9f, -30), new Vector3(.84f, .6f, 1.87f),
                    Vector3.forward, Quaternion.identity, 27, world), "straight approach to " + feet);
            }

            Debug.Log($"KV-DUO-YARD AFTER road={road.bounds.size:F3} pad={pad.bounds.size:F3} left={left:F3} right={right:F3}");
            DriveAndWalk(carObject, body, shell, walker, left, right, world);
        }

        static void DriveAndWalk(GameObject carObject, Rigidbody body, BoxCollider shell,
            CharacterController walker, Vector3 left, Vector3 right, int world)
        {
            var car = carObject.GetComponent("NivaPilotCar");
            var pilot = GameObject.Find("Niva run").GetComponent("NivaPilot");
            // Start the actual chassis and the pilot. In EditMode the damage renderer lifecycle
            // and window input are outside this test; the builder's model, body and wheel hubs are used.
            var model = (Transform)car.GetType().GetField("model", Instance).GetValue(car);
            // In Play Mode the chassis can reparent the imported wheel pivots directly.
            PrefabUtility.UnpackPrefabInstance(model.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            car.GetType().GetField("damage", Instance).SetValue(car, null);
            body.interpolation = RigidbodyInterpolation.None;
            Call(car, "Awake");
            pilot.GetType().GetProperty("DrivingCheck", Instance).SetValue(pilot, true);
            Call(pilot, "Start");
            var input = pilot.GetType().GetProperty("CheckInput", Instance);
            var update = pilot.GetType().GetMethod("Update", Instance);
            var step = car.GetType().GetMethod("StepChassis", Instance);
            var seated = pilot.GetType().GetProperty("IsDriving", Instance);
            var gear = car.GetType().GetProperty("Gear", Instance);
            var contacts = car.GetType().GetProperty("Contacts", Instance);

            Walk(walker, new Vector3(-1.5f, 0, -9), world);
            Send(Vector2.zero, interact: true);
            Assert.IsTrue((bool)seated.GetValue(pilot), "E at the actual driver door");
            Vector3 start = body.position;

            for (int i = 0; i < 1400 && body.position.z > -42f; i++)
                Drive(0, 3f);
            Assert.That(body.position.z, Is.LessThanOrEqualTo(-42f), "reverse exit through the neck");
            Vector3 turnStart = body.position;
            float yaw = body.rotation.eulerAngles.y;
            float turn = 0f;
            float topSpeed = 0f;
            Vector3[] samples = new Vector3[3];
            float[] angles = { 35f, 90f, 145f };
            int sample = 0;
            for (int i = 0; i < 1300 && Mathf.Abs(turn) < 178f; i++)
            {
                Drive(1, 1.9f);
                Assert.That((int)gear.GetValue(car), Is.EqualTo(-1));
                float next = body.rotation.eulerAngles.y;
                turn += Mathf.DeltaAngle(yaw, next);
                yaw = next;
                topSpeed = Mathf.Max(topSpeed, body.linearVelocity.magnitude);
                if (sample < angles.Length && Mathf.Abs(turn) >= angles[sample])
                    samples[sample++] = body.position;
            }
            Assert.That(Mathf.Abs(turn), Is.GreaterThanOrEqualTo(178f), "one reverse arc, same gear");
            Assert.That(sample, Is.EqualTo(3));
            float radius = Radius(samples[0], samples[1], samples[2]);

            for (int i = 0; i < 250 && body.linearVelocity.magnitude > .12f; i++)
            {
                Send(Vector2.zero, brake: true);
                Simulate();
            }
            Assert.That(body.linearVelocity.magnitude, Is.LessThanOrEqualTo(.12f), "handbrake");
            Vector3 stopped = body.position;
            Assert.That(Vector3.Angle(body.rotation * Vector3.forward, Vector3.back), Is.LessThan(10f));
            Send(Vector2.zero, interact: true);
            Assert.IsFalse((bool)seated.GetValue(pilot), "E returns to walking beside the stopped car");
            Assert.That(Vector3.Distance(walker.transform.position, stopped), Is.LessThan(2.2f));
            Assert.That(walker.gameObject.scene, Is.EqualTo(carObject.scene));
            var exit = walker.transform.position;
            Walk(walker, new Vector3(exit.x, 0, stopped.z + 3f), world);
            Walk(walker, new Vector3(0, 0, stopped.z + 3f), world);
            Walk(walker, new Vector3(0, 0, -8f), world);
            Walk(walker, left, world);
            Walk(walker, right, world);
            Debug.Log(FormattableString.Invariant($"KV-DUO-YARD TURN start={start:F3} arcStart={turnStart:F3} stop={stopped:F3} exit={exit:F3} yaw={turn:F1} max_mps={topSpeed:F2} radius_m={radius:F2} a={samples[0]:F3} b={samples[1]:F3} c={samples[2]:F3}"));

            void Send(Vector2 move, bool brake = false, bool interact = false)
            {
                input.SetValue(pilot, Activator.CreateInstance(input.PropertyType,
                    new object[] { move, Vector2.zero, brake, interact, false }));
                update.Invoke(pilot, null);
            }

            void Drive(float steer, float speed)
            {
                // Pulse S at low speed; let the actual gearbox, wheel rays and tyre forces work.
                Send(new Vector2(steer, body.linearVelocity.magnitude < speed ? -1 : 0));
                Simulate();
                Assert.That((int)contacts.GetValue(car), Is.GreaterThanOrEqualTo(3), "wheel support at " + body.position);
            }

            void Simulate()
            {
                step.Invoke(car, null);
                Physics.Simulate(Time.fixedDeltaTime);
                Assert.IsFalse(Physics.CheckBox(body.position + body.rotation * shell.center, shell.size * .5f,
                    body.rotation, world), "body clearance at " + body.position);
            }
        }

        static void CheckSize(BoxCollider box, float width, float length)
        {
            Assert.That(box.bounds.size.x, Is.EqualTo(width).Within(.001f), box.name);
            Assert.That(box.bounds.size.z, Is.EqualTo(length).Within(.001f), box.name);
        }

        static void Floor(Vector3 target, int mask)
        {
            Assert.IsTrue(Physics.Raycast(target + Vector3.up * .2f, Vector3.down, out var hit,
                .24f, mask), "level support at " + target);
            Assert.That(hit.point.y, Is.EqualTo(0).Within(.001f), target.ToString());
        }

        static void Walk(CharacterController walker, Vector3 target, int world)
        {
            int steps = Mathf.CeilToInt(Vector2.Distance(new Vector2(target.x, target.z),
                new Vector2(walker.transform.position.x, walker.transform.position.z)) / .12f);
            for (int i = steps; i > 0; i--)
            {
                Vector3 motion = (target - walker.transform.position) / i;
                motion.y = -.06f;
                walker.Move(motion);
                Floor(walker.transform.position - Vector3.up * walker.transform.position.y, world);
            }
            Assert.That(Vector3.Distance(walker.transform.position, target), Is.LessThan(.12f),
                "walking to " + target + " from " + walker.transform.position);
        }

        static float Radius(Vector3 a, Vector3 b, Vector3 c)
        {
            Vector2 ab = new Vector2(b.x - a.x, b.z - a.z);
            Vector2 ac = new Vector2(c.x - a.x, c.z - a.z);
            float twiceArea = Mathf.Abs(ab.x * ac.y - ab.y * ac.x);
            Assert.That(twiceArea, Is.GreaterThan(.01f));
            return ab.magnitude * ac.magnitude * (ac - ab).magnitude / (2f * twiceArea);
        }

        static void Call(Component component, string method) => component.GetType().GetMethod(method, Instance).Invoke(component, null);
    }
}
