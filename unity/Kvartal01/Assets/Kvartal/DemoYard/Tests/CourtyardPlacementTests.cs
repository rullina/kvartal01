using System.Linq;
using System.Reflection;
using Kvartal.Contracts;
using Kvartal.DemoYard.Editor;
using Kvartal.Vehicles.Pilot.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kvartal.DemoYard.Tests
{
    public sealed class CourtyardPlacementTests
    {
        static readonly int Mask = CollisionLayers.ToUnityMask(LayerMasks.PlayerMove);
        Transform course, yard;
        SceneSetup[] previous;
        string saved;

        [OneTimeSetUp]
        public void Build()
        {
            if (!Application.isBatchMode) Assert.Ignore("Use an isolated batch EditMode editor.");
            previous = EditorSceneManager.GetSceneManagerSetup();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Daytime courtyard").transform;
            // Exercise the private #144 generator without taking a dependency on DemoYard there.
            void Invoke(string name, params object[] args)
            {
                var method = typeof(NivaPilotBuild).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic);
                Assert.NotNull(method, name);
                method.Invoke(null, args);
            }
            const string pilot = "Assets/Kvartal/Vehicles/NivaPilot";
            if (!AssetDatabase.IsValidFolder(pilot + "/Generated")) AssetDatabase.CreateFolder(pilot, "Generated");
            Invoke("BuildCourtyard", root);
            Invoke("LightCourse", root, true);
            var vehicle = new GameObject("Vehicle reference").transform;
            var first = DemoYardBuilder.Install(root, vehicle);
            Assert.AreSame(first, DemoYardBuilder.Install(root));
            AssetDatabase.SaveAssets();
            saved = AssetDatabase.GenerateUniqueAssetPath(DemoYardBuilder.Path + "/Generated/Placement.unity");
            Assert.True(EditorSceneManager.SaveScene(scene, saved));
            EditorSceneManager.OpenScene(saved, OpenSceneMode.Single);
            course = GameObject.Find("Daytime courtyard").transform;
            yard = course.Find("DemoYard");
            Assert.NotNull(yard);
            Physics.SyncTransforms();
        }

        [OneTimeTearDown]
        public void Close()
        {
            if (previous == null) return;
            if (previous.Length != 0 && previous.All(s => !string.IsNullOrEmpty(s.path)))
                EditorSceneManager.RestoreSceneManagerSetup(previous);
            else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (saved != null) AssetDatabase.DeleteAsset(saved);
        }

        [Test]
        public void SavedYardHasOneFloorSunAndCompleteWorldSurfaces()
        {
            Assert.AreSame(RenderSettings.sun, course.GetComponentsInChildren<Light>().Single(light => light.type == LightType.Directional));
            Assert.NotNull(RenderSettings.customReflectionTexture);
            Assert.IsEmpty(yard.GetComponentsInChildren<Camera>());
            Assert.IsEmpty(yard.GetComponentsInChildren<AudioListener>());
            Assert.AreEqual(1, course.Cast<Transform>().Count(t => t.name == "DemoYard"));
            foreach (var c in course.GetComponentsInChildren<Collider>())
            {
                Assert.AreEqual(CollisionLayers.ToUnityLayer(CollisionLayers.World), c.gameObject.layer, c.name);
                Assert.False(c.isTrigger, c.name);
                Assert.IsNotEmpty(c.GetComponent<YardSurface>().kind);
            }
            foreach (var r in course.GetComponentsInChildren<MeshRenderer>())
            {
                var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                Assert.NotNull(mesh, r.name);
                Assert.AreEqual(mesh.subMeshCount, r.sharedMaterials.Length, r.name);
                string shader = r.GetComponent<YardContact>() ? "Kvartal/DemoYard/Contact" : "Universal Render Pipeline/Lit";
                foreach (var m in r.sharedMaterials)
                    Assert.AreEqual(shader, m.shader.name, r.name);
            }
            var mat = course.Find("Courtyard").GetComponent<MeshRenderer>().sharedMaterial;
            foreach (string slot in new[] { "_BaseMap", "_BumpMap", "_DetailAlbedoMap" })
                Assert.NotNull(mat.GetTexture(slot), slot);
        }

        [Test]
        public void PhysicsRoomAndRoadAreAccessibleFromTheYard()
        {
            var room = yard.Find("School");
            Assert.NotNull(room);
            Assert.AreEqual(3, room.Find("Test characters").childCount);
            Assert.NotNull(room.Find("Movable crate").GetComponent<Rigidbody>());
            // The western sidewalk is one step high; use a cast at its deck height.
            Walk(new Vector3(-6.0f, .14f, -5), new Vector3(-13.85f, .14f, -5));
            Transform door = room.Find("Door 203");
            Assert.NotNull(door.Find("Frame and sign").GetComponent<MeshFilter>().sharedMesh);
            Assert.NotNull(door.Find("Open door leaf").GetComponent<MeshFilter>().sharedMesh);
            Assert.IsTrue(Physics.Linecast(new Vector3(-12, 1.2f, -3.5f),
                new Vector3(-13, 1.2f, -3.5f), Mask), "The sides of the passage must stay solid.");
            Assert.IsFalse(Physics.BoxCast(new Vector3(0, .86f, -9), new Vector3(.79f, .58f, 1.77f),
                Vector3.back, Quaternion.identity, 13, Mask));
            Assert.IsTrue(Physics.Raycast(new Vector3(0, .1f, -23), Vector3.down, out var road, .25f, Mask));
            Assert.AreEqual("Driveway", road.collider.name);
        }

        [Test]
        public void BulletsStopOnTheWallsAroundTheYard()
        {
            var district = yard.Find("District");
            // Elevated sightlines clear the school and retaining wall.
            int world = CollisionLayers.ToUnityMask(LayerMasks.WorldOnly);
            void Stops(Vector3 from, Vector3 toward, string wall)
            {
                Assert.IsTrue(Physics.Raycast(from, toward, out var hit, 60f, world, QueryTriggerInteraction.Ignore), wall);
                Assert.IsTrue(hit.collider.transform.IsChildOf(district.Find(wall)), $"{wall}: {hit.collider.name}");
            }
            Stops(new Vector3(9f, 4f, -1.5f), Vector3.right, "Brick building");
            Stops(new Vector3(-9f, 4f, -2f), Vector3.left, "West wing");
            Stops(new Vector3(-1.8f, 8f, 13f), Vector3.forward, "North wing");
            Stops(new Vector3(1.1f, 4f, -20f), Vector3.back, "Distant building");
        }

        [Test]
        public void DistrictCoverStopsEyeHeightRaysAndLeavesOpenPropsClear()
        {
            var district = yard.Find("District");
            void Check(string name, string kind)
            {
                var block = district.Find(name);
                Assert.NotNull(block, name);
                var box = block.GetComponentsInChildren<BoxCollider>().Single(c => c.name == "Wall");
                Assert.AreEqual(CollisionLayers.ToUnityLayer(CollisionLayers.World), box.gameObject.layer, name);
                Assert.False(box.isTrigger, name);
                Assert.AreEqual(kind, box.GetComponent<YardSurface>().kind, name);
                Vector3 face = box.transform.TransformPoint(box.center + Vector3.forward * (.5f * box.size.z));
                face.y = 1.59f;
                var normal = box.transform.forward;
                Assert.True(box.Raycast(new Ray(face + normal * .5f, -normal), out var hit, 1f), name);
                Assert.That(hit.distance, Is.EqualTo(.5f).Within(.002f), name);
            }
            foreach (string name in new[] { "Brick building", "West wing", "North wing", "Distant building",
                "Behind garage", "Behind substation", "Behind parking lot", "Behind canopy",
                "Substation", "Substation fence" })
                Check(name, SurfaceKinds.Concrete);
            Check("Garage", SurfaceKinds.Metal);
            foreach (string name in new[] { "Utility canopy", "Carpet beating rack", "Heating pipes" })
                Assert.IsEmpty(district.Find(name).GetComponentsInChildren<BoxCollider>(), name);
        }

        [Test]
        public void ContactIsVisualOnlyAndReferencesTheVehicleAfterReload()
        {
            var shade = yard.GetComponentsInChildren<YardContact>().Single();
            Assert.AreSame(GameObject.Find("Vehicle reference").transform, shade.vehicle);
            Assert.IsNull(shade.GetComponent<Collider>());
            Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, shade.GetComponent<MeshRenderer>().shadowCastingMode);
            Assert.AreEqual(2, shade.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3);
        }

        [Test]
        public void FrontageHasNoDetachedShadowCardsAndRowsShareOneMesh()
        {
            var leaves = course.Find("Demo courtyard facade and trees/Foliage").GetComponent<MeshFilter>().sharedMesh;
            Assert.Greater(leaves.bounds.min.z, -2.8f, "Detached leaves in front of the east wall");
            Assert.Greater(leaves.bounds.max.y, 5f, "Canopy lost");
            Assert.Less(leaves.bounds.min.y, .25f, "Ground cover lost");
            var block = yard.Find("District");
            var row = block.Find("By west building").GetComponent<MeshFilter>().sharedMesh;
            foreach (var label in new[] { "By parking lot", "By entrance", "By fence", "Between buildings" })
                Assert.AreSame(row, block.Find(label).GetComponent<MeshFilter>().sharedMesh, label);
        }

        [TestCase("Stop", 2.30f, 2.1f, 4.40f, 8.93f)]
        [TestCase("FiringLine", 1.2f, 2.1f, 1.2f, 93)]
        [TestCase("Target", 1.8f, 2.55f, .34f, -117.6f)]
        [TestCase("SwatStart", 1.2f, 2.1f, 1.2f, -97)]
        [TestCase("Cover", 1.0f, 2.1f, 1.0f, -76)]
        public void ClearFloorSlot(string name, float width, float height, float depth, float yaw)
        {
            Transform t = yard.Cast<Transform>().Single(p => p.name == name);
            Assert.Less(Quaternion.Angle(t.rotation, Quaternion.Euler(0,yaw,0)), .05f);
            var half = new Vector3(width, height, depth) * .5f;
            Assert.IsEmpty(Physics.OverlapBox(t.position + Vector3.up * (half.y + .01f), half, t.rotation, Mask), name);
            var floors = Physics.RaycastAll(t.position + Vector3.up * .2f, Vector3.down, .45f, Mask);
            Assert.AreEqual(1, floors.Length, name);
            Assert.AreEqual("Courtyard", floors[0].collider.name);
        }

        static void Walk(Vector3 a, Vector3 b, float radius = .30f)
        {
            Vector3 low = Vector3.up * (.035f + radius), high = Vector3.up * (1.835f - radius);
            foreach (Vector3 p in new[] { a, b })
                Assert.IsFalse(Physics.CheckCapsule(p + low, p + high, radius, Mask), p.ToString());
            Assert.IsFalse(Physics.CapsuleCast(a + low, a + high, radius, b - a, out var hit,
                Vector3.Distance(a,b), Mask), $"{a} → {b}: {hit.collider}");
        }

        [Test]
        public void DriverApproachTurnCameraAndBothExits()
        {
            Walk(new Vector3(-5.6f,0,-8.95f), new Vector3(-1.48f,0,-9));
            var stop = yard.Find("Stop");
            Vector3 start = new Vector3(0,0,-9);
            for (int i = 0; i <= 60; i++)
            {
                float t = i / 60f;
                float turn = Mathf.InverseLerp(.50f, 1, t);
                var rotation = Quaternion.Slerp(Quaternion.identity, stop.rotation, turn);
                Vector3 p = Vector3.Lerp(start, stop.position, t);
                p.x = stop.position.x * turn * turn;
                Assert.IsFalse(Physics.CheckBox(p + Vector3.up * .87f, new Vector3(.79f,.59f,1.765f),
                    rotation, Mask), $"car {p}");
                var chase = rotation * new Vector3(2.8f, 2.2f, -4.8f);
                Assert.IsFalse(Physics.SphereCast(p + Vector3.up * .85f, .2f, chase, out _, chase.magnitude, Mask), $"view {p}");
            }
            // Include the parked body when testing the paths around the nose.
            var car = new GameObject("Parked envelope");
            try
            {
                car.layer = CollisionLayers.ToUnityLayer(CollisionLayers.Vehicle);
                car.transform.SetPositionAndRotation(stop.position + Vector3.up * .87f, stop.rotation);
                car.AddComponent<BoxCollider>().size = new Vector3(1.58f, 1.18f, 3.53f);
                Physics.SyncTransforms();
                Vector3 left = stop.TransformPoint(-1.48f, 0, 0), right = stop.TransformPoint(1.48f, 0, 0);
                Vector3 line = yard.Find("FiringLine").position, turn = new Vector3(3.10f,0,9.1f);
                Walk(left, line);
                Walk(right, turn);
                Walk(turn, line);
                Walk(yard.Find("SwatStart").position, yard.Find("Cover").position, .38f);
                foreach (string anchor in new[] { "Target", "SwatStart", "Cover", "Pane" })
                {
                    Vector3 aim = yard.Find(anchor).position + Vector3.up * (anchor == "Pane" ? .90f : 1.55f);
                    Vector3 eye = line + Vector3.up * 1.62f;
                    Assert.False(Physics.Linecast(eye, aim, Mask), anchor);
                    if (anchor == "Target") continue;
                    Transform target = yard.Find("Target");
                    var plate = new Bounds(new Vector3(0,1.25f,0), new Vector3(1.70f,2.4f,.20f));
                    var ray = new Ray(target.InverseTransformPoint(eye), target.InverseTransformDirection(aim - eye));
                    Assert.False(plate.IntersectRay(ray, out float d) && d < Vector3.Distance(eye,aim), anchor);
                }
            }
            finally { Object.DestroyImmediate(car); }
        }

        [Test]
        public void OpenWindowFitsFrameAndCoverStopsLowRay()
        {
            var pane = yard.Cast<Transform>().Single(p => p.name == "Pane");
            Assert.Less(Quaternion.Angle(pane.rotation, Quaternion.Euler(0,-90,0)), .05f);
            Assert.AreEqual(.9f, pane.position.y, .001f);
            Assert.IsEmpty(Physics.OverlapBox(pane.TransformPoint(0,.9f,0),
                new Vector3(.81f,.96f,.06f), pane.rotation, Mask));
            foreach (Vector2 p in new[] { new Vector2(-.9f, .9f), new Vector2(.9f, .9f),
                                         new Vector2(0, -.18f), new Vector2(0, 1.94f) })
                Assert.True(Physics.Raycast(pane.TransformPoint(p.x,p.y,1), -pane.forward, 1.2f, Mask), p.ToString());
            Vector3 from = yard.Find("FiringLine").position, to = yard.Find("Cover").position;
            Assert.True(Physics.Linecast(from + Vector3.up * .75f, to + Vector3.up * .75f, out var contact, Mask));
            Assert.IsTrue(contact.collider.transform.IsChildOf(yard.Find("Street/Bin area")));
            Debug.Log("KV-YARD PHYSX aperture=1.64x1.94 cover=" + contact.collider.name);
        }
    }
}
