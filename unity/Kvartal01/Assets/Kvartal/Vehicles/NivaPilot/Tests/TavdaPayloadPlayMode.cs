using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Kvartal.Vehicles.Pilot.Tests
{
    public sealed class TavdaPayloadPlayMode
    {
        [UnityTest]
        public IEnumerator BatchUsesRoadLayerAndReleasesOwnedMeshesWithoutPayload()
        {
            var batch = new TavdaPayload.Batch(null, "Tavda test");
            Mesh mesh;
            using (batch)
            {
                Assert.AreEqual(NivaPilotCar.RoadMask, 1 << batch.Root.layer);
                mesh = batch.New("Tavda test mesh");
                Assert.IsTrue(mesh);
            }
            Assert.IsFalse(batch.Root.activeSelf);
            yield return null;
            Assert.IsFalse(batch.Root);
            Assert.IsFalse(mesh);
        }

        [UnityTest]
        public IEnumerator TerrainQueryPreservesGroupAndRejectsUnmatchedOrStaleContact()
        {
            using (var batch = new TavdaPayload.Batch(null, "Tavda contact"))
            {
                batch.Root.transform.position = new Vector3(-1227, 35, -219);
                var floor = batch.Root.AddComponent<MeshCollider>();
                var mesh = batch.New("Contact test");
                var vertices = new[] { Vector3.zero, Vector3.forward * 3, Vector3.right * 3 };
                var indices = new[] { 0, 1, 2 };
                mesh.vertices = vertices;
                mesh.triangles = indices;
                floor.sharedMesh = mesh;
                var surface = batch.Root.AddComponent<CourtyardAudioSurface>();
                var contact = batch.Root.transform.position + new Vector3(.5f, 0, .5f);
                surface.BeginWalkFloor(floor);
                Assert.IsFalse(surface.TryTerrain(contact, out _, out _, out _, out _));
                surface.AddGround(default, vertices, indices, "gravel_road");
                Assert.IsTrue(surface.TryTerrain(contact, out string id, out var p, out var up, out var sound));
                Assert.AreEqual("gravel_road", id);
                Assert.AreEqual(contact, p);
                Assert.AreEqual(Vector3.up, up);
                Assert.AreEqual(Kvartal.DemoAudio.Footing.Gravel, sound);
                Assert.AreEqual(Kvartal.DemoAudio.Footing.Hard, surface.footing);
                Assert.IsFalse(surface.TryTerrain(contact + Vector3.up, out _, out _, out _, out _));
                surface.AddGround(default, vertices, indices, "terrain_grass");
                Assert.IsFalse(surface.TryTerrain(contact, out _, out _, out _, out _));
                Assert.AreEqual(Kvartal.DemoAudio.Footing.Hard, surface.ResolveFootstep(floor, contact));
                surface.BeginWalkFloor(floor);
                surface.AddGround(default, vertices, indices, "paving_asphalt");
                Assert.IsTrue(surface.TryTerrain(contact, out id, out _, out _, out sound));
                Assert.AreEqual("paving_asphalt", id);
                Assert.AreEqual(Kvartal.DemoAudio.Footing.Hard, sound);
                surface.AddGround(default, vertices, indices, "road_shoulder");
                Assert.IsFalse(surface.TryTerrain(contact, out _, out _, out _, out _));
                surface.BeginWalkFloor(floor);
                surface.AddGround(default, vertices, indices, "road_shoulder");
                surface.AddGround(default, vertices, indices, "paving_asphalt");
                Assert.IsFalse(surface.TryTerrain(contact, out _, out _, out _, out _));
                floor.sharedMesh = null;
                Assert.IsFalse(surface.TryTerrain(contact, out _, out _, out _, out _));
                surface.BeginWalkFloor(null);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator TerrainOverlapUsesFinalHeightInEitherOrder()
        {
            using (var batch = new TavdaPayload.Batch(null, "Terrain overlap"))
            {
                var floor = batch.Root.AddComponent<MeshCollider>();
                var mesh = batch.New("Overlap floor");
                var vertices = new[] { Vector3.zero, Vector3.forward * 3, Vector3.right * 3 };
                var indices = new[] { 0, 1, 2 };
                mesh.vertices = vertices;
                mesh.triangles = indices;
                floor.sharedMesh = mesh;
                var surface = batch.Root.AddComponent<CourtyardAudioSurface>();
                var contact = floor.transform.TransformPoint(new Vector3(.5f, 0, .5f));
                const string road = "paving_asphalt", edge = "road_shoulder", grass = "terrain_grass";

                void Check(string expected, float y, params (string key, float height)[] layers)
                {
                    for (int order = 0; order < 2; ++order)
                    {
                        surface.BeginWalkFloor(floor);
                        foreach (var layer in layers)
                            surface.AddGround(Vector3.up * layer.height, vertices, indices, layer.key);
                        bool hit = surface.TryTerrain(contact, out string key, out var p, out var up, out var kind);
                        Assert.AreEqual(expected != null, hit);
                        Assert.AreEqual(expected, key);
                        Assert.AreEqual(hit ? contact + Vector3.up * y : Vector3.zero, p);
                        Assert.AreEqual(hit ? Vector3.up : Vector3.zero, up);
                        var sound = expected == grass ? Kvartal.DemoAudio.Footing.Grass : Kvartal.DemoAudio.Footing.Hard;
                        Assert.AreEqual(sound, kind);
                        Assert.AreEqual(sound, surface.ResolveFootstep(floor, contact));
                        System.Array.Reverse(layers);
                    }
                }

                Check(road, .04f, (road, 0f), (edge, 0f), (road, .04f));
                Check(null, 0f, (road, 0f), (edge, 0f));
                Check(null, 0f, (road, 0f), (edge, .0009f), (road, .0011f));
                Check(road, .0011f, (edge, 0f), (road, .0011f));
                Check(road, 0f, (road, 0f), (road, 0f));
                Check(null, 0f, (road, 0f), (grass, .04f));
                Check(grass, 0f, (road, .151f), (grass, 0f));
                Check(grass, .149f, (grass, .149f), (road, -.151f));
                Check(null, 0f, (road, .151f), (grass, -.151f));
                Check(null, 0f, (null, 0f), (road, 0f));
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator ShortStepsOnKirovaGradeStopJumpLandAndLeaveTheEdge()
        {
            var ramp = new GameObject("Test grade");
            var actor = new GameObject("Test walker");
            try
            {
                var start = new Vector3(-1110, 37, -144);
                ramp.transform.SetPositionAndRotation(start, Quaternion.Euler(0, 0, 2.8f));
                var box = ramp.AddComponent<BoxCollider>();
                box.center = Vector3.down * .5f;
                box.size = new Vector3(14, 1, 4);
                actor.transform.position = start + .08f * Vector3.up;
                var body = actor.AddComponent<CharacterController>();
                body.minMoveDistance = 0f;
                var walker = new PilotWalker(body, Physics.defaultPhysicsScene);
                Physics.SyncTransforms();
                var right = new NivaPilot.PilotInput(Vector2.right, default, false, false, false);
                var jump = new NivaPilot.PilotInput(default, default, false, false, false, false, false, true, false);
                for (int i = 0; i < 30; ++i)
                    walker.Step(default, 0, 1f / 60, followWalkableSlopes: true);
                Assert.IsTrue(walker.OnGround);
                for (int i = 0; i < 1200; ++i)
                {
                    walker.Step(right, 0, i % 2 == 0 ? .00065f : .0012f, followWalkableSlopes: true);
                    Assert.IsTrue(walker.OnGround, "Contact lost on the grade at step " + i);
                }
                Assert.Greater(actor.transform.position.x, start.x + 2.5f);
                Assert.Greater(actor.transform.position.y, start.y + .1f);
                for (int i = 0; i < 1000; ++i)
                    walker.Step(default, 0, .001f, followWalkableSlopes: true);
                var stop = actor.transform.position;
                for (int i = 0; i < 500; ++i)
                {
                    walker.Step(default, 0, .001f, followWalkableSlopes: true);
                    Assert.IsTrue(walker.OnGround, "Contact lost at rest");
                }
                Assert.Less(Vector3.Distance(stop, actor.transform.position), .02f);
                walker.Step(jump, 0, .0007f, followWalkableSlopes: true);
                walker.Step(default, 0, 1f / 60, followWalkableSlopes: true);
                Assert.IsFalse(walker.OnGround, "Short jump press lost or snapped down");
                for (int i = 0; i < 18; ++i)
                    walker.Step(default, 0, 1f / 60, followWalkableSlopes: true);
                Assert.Greater(actor.transform.position.y, stop.y + .5f);
                for (int i = 0; i < 60; ++i)
                    walker.Step(default, 0, 1f / 60, followWalkableSlopes: true);
                Assert.IsTrue(walker.OnGround, "Landing failed");
                for (int i = 0; i < 110; ++i)
                    walker.Step(right, 0, 1f / 60, followWalkableSlopes: true);
                Assert.Greater(actor.transform.position.x, start.x + 7.5f);
                Assert.IsFalse(walker.OnGround, "Edge reported a floor");
                Assert.Less(actor.transform.position.y, start.y - .5f);
            }
            finally
            {
                Object.Destroy(actor);
                Object.Destroy(ramp);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator PrivateSchoolStepsSupportShortFramesAndRejectStaleJump()
        {
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Tavda"));
            if (!Directory.Exists(folder))
                Assert.Ignore("Install the private Tavda release next to Assets for the school stairs test.");
            using (var data = new TavdaPayload(folder))
            using (var terrain = data.Load(null, "Terrain", data.Read(data.Index.terrain)))
            using (var school = LoadCell(data, "Q01"))
            {
                data.InstallFloor(terrain);
                var actor = new GameObject("Tavda stairs walker");
                try
                {
                    actor.transform.position = TavdaSpace.ToGame(new Vector3(-1226.634f, 36.05f, -326.220f));
                    var body = actor.AddComponent<CharacterController>();
                    body.minMoveDistance = 0f;
                    var walker = new PilotWalker(body, Physics.defaultPhysicsScene);
                    Physics.SyncTransforms();
                    for (int i = 0; i < 30; ++i)
                        walker.Step(default, 0, 1f / 60, followWalkableSlopes: true);
                    Assert.IsTrue(walker.OnGround);
                    var jump = new NivaPilot.PilotInput(default, default, false, false, false, false, false, true, false);
                    walker.Step(jump, 0, .0006f, followWalkableSlopes: true);
                    walker.Step(default, 0, .017f, controlsAccepted: false, followWalkableSlopes: true);
                    Assert.IsTrue(walker.OnGround, "A pending jump survived lost focus");
                    var start = actor.transform.position;
                    var target = TavdaGuide.Path[1];
                    var forward = new NivaPilot.PilotInput(Vector2.up, default, false, false, false);
                    for (int i = 0; i < 3000; ++i)
                    {
                        var p = actor.transform.position;
                        var delta = target - new Vector2(p.x, p.z);
                        if (delta.magnitude <= .16f) break;
                        walker.Step(forward, Mathf.Atan2(delta.x, delta.y) * Mathf.Rad2Deg,
                            i % 2 == 0 ? .0006f : .0009f, followWalkableSlopes: true);
                    }
                    for (int i = 0; i < 16; ++i)
                        walker.Step(default, 0, 1f / 60, followWalkableSlopes: true);
                    var end = actor.transform.position;
                    Assert.Less(Vector2.Distance(target, new Vector2(end.x, end.z)), .5f, "Stuck on school steps");
                    Assert.Greater(end.y, start.y + .46f, "Failed to climb to the landing");
                    Assert.IsTrue(walker.OnGround);
                }
                finally
                {
                    Object.Destroy(actor);
                }
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator PrivatePayloadLoadsRouteAndReleasesTerrainAndCells()
        {
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Tavda"));
            if (!Directory.Exists(folder))
                Assert.Ignore("Private Tavda payload absent. Install Tavda next to Assets to run this test.");

            GameObject terrainRoot, firstRoot, secondRoot;
            Mesh floorMesh, visualMesh;
            Material material;
            using (var data = new TavdaPayload(folder))
            using (var terrain = data.Load(null, "Terrain", data.Read(data.Index.terrain)))
            using (var first = LoadCell(data, "Q01"))
            using (var second = LoadCell(data, "Q02"))
            {
                terrainRoot = terrain.Root;
                firstRoot = first.Root;
                secondRoot = second.Root;
                var floor = data.InstallFloor(terrain);
                floorMesh = floor.sharedMesh;
                var surface = floor.gameObject.AddComponent<CourtyardAudioSurface>();
                surface.BeginWalkFloor(floor);
                foreach (var group in new[] { terrain, first })
                    foreach (var part in group.Ground)
                        surface.AddGround(part.origin - floor.transform.localPosition, part.points, part.indices, part.key);
                var vertices = floorMesh.vertices;
                var faces = floorMesh.triangles;
                var counts = new int[3];
                int misses = 0;
                for (int i = 0; i < faces.Length; i += 3)
                {
                    var center = floor.transform.TransformPoint(
                        (vertices[faces[i]] + vertices[faces[i+1]] + vertices[faces[i+2]]) / 3);
                    var kind = surface.ResolveFootstep(floor, center);
                    ++counts[(int)kind];
                    if (!surface.TryTerrain(center, out _, out _, out _, out _)) ++misses;
                }
                Debug.Log($"KV-TAVDA SURFACES total={faces.Length/3} counts={string.Join(",", counts)} unmatched={misses}");
                Assert.AreEqual(11096, faces.Length / 3);
                Assert.IsTrue(System.Array.TrueForAll(counts, n => n > 0));
                Assert.AreEqual(0, misses, "All pinned floor face centres should resolve below the decorations");
                void CheckSurface(Vector3 point, string expected, Kvartal.DemoAudio.Footing expectedFoot)
                {
                    Assert.IsTrue(surface.TryTerrain(point, out var key, out _, out _, out var sound));
                    Assert.AreEqual(expected, key);
                    Assert.AreEqual(expectedFoot, sound);
                }
                CheckSurface(new Vector3(1360.4645f, 34.33295f, -334.90598f), "gravel_road", Kvartal.DemoAudio.Footing.Gravel);
                CheckSurface(new Vector3(1259.1257f, 34.66621f, -395.72974f), "stadium_grass", Kvartal.DemoAudio.Footing.Grass);
                CheckSurface(new Vector3(1286.1494f, 34.33295f, -402.4879f), "stadium_track_clay", Kvartal.DemoAudio.Footing.Hard);
                visualMesh = firstRoot.GetComponentInChildren<MeshFilter>().sharedMesh;
                material = secondRoot.GetComponentInChildren<MeshRenderer>().sharedMaterial;
                Assert.IsTrue(floorMesh);
                Assert.IsTrue(visualMesh);
                Assert.IsTrue(material);
                Assert.Greater(first.Triangles, 0);
                Assert.Greater(second.Triangles, 0);
                Assert.Greater(first.Solids + second.Solids, 0);
                foreach (var root in new[] { terrainRoot, firstRoot, secondRoot })
                    foreach (var collider in root.GetComponentsInChildren<MeshCollider>(true))
                    {
                        Assert.IsTrue(collider.sharedMesh);
                        Assert.AreEqual(NivaPilotCar.RoadMask, 1 << collider.gameObject.layer, collider.name);
                    }
                Physics.SyncTransforms();
                foreach (var p in new[] { TavdaWorld.Gate, TavdaWorld.Parking, TavdaWorld.Crossing })
                {
                    var ray = new Ray(new Vector3(p.x, 120, p.y), Vector3.down);
                    Assert.IsTrue(floor.Raycast(ray, out var hit, 180), "Missing welded floor at " + p);
                    Assert.GreaterOrEqual(hit.normal.y, .65f);
                }
            }
            yield return null;
            Assert.IsFalse(terrainRoot);
            Assert.IsFalse(firstRoot);
            Assert.IsFalse(secondRoot);
            Assert.IsFalse(floorMesh);
            Assert.IsFalse(visualMesh);
            Assert.IsFalse(material);
        }

        static TavdaPayload.Batch LoadCell(TavdaPayload data, string id)
        {
            var cell = System.Array.Find(data.Index.cells, entry => entry.id == id);
            Assert.IsNotNull(cell, "Missing route cell " + id);
            return data.Load(null, id, data.Read(cell.data));
        }
    }
}
