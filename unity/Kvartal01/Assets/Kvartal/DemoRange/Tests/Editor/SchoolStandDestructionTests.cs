using System.Linq;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using NUnit.Framework;
using UnityEngine;

namespace Kvartal.DemoRange.Tests
{
    public sealed class SchoolStandDestructionTests
    {
        readonly UnityBulletWorld world = new UnityBulletWorld { mask = CollisionLayers.ToUnityMask(LayerMasks.WorldOnly) };
        readonly BulletSimulator simulation = new BulletSimulator();
        GameObject site, feet;
        CourtyardDestruction scene;

        [SetUp]
        public void InstallInactive()
        {
            simulation.Clear();
            feet = new GameObject("Stand feet");
            site = new GameObject("Материалы");
            site.SetActive(false);
            site.transform.SetPositionAndRotation(new Vector3(1265, 35, -375), Quaternion.Euler(0, 31, 0));
            scene = CourtyardDestruction.InstallStand(site.transform, feet.transform);
            Assert.AreSame(scene, CourtyardDestruction.InstallStand(site.transform, feet.transform));
            site.SetActive(true);
            Physics.SyncTransforms();
            Assert.AreEqual(2, feet.GetComponents<CourtyardBoxPush>().Length);
            Assert.AreEqual(9, site.GetComponentsInChildren<CourtyardWallImpact>().Length);
        }

        [TearDown]
        public void Release()
        {
            if (scene) scene.ResetDamage();
            // In EditMode OnDestroy may be skipped for objects created while inactive.
            var meshes = site.GetComponentsInChildren<MeshFilter>(true).Select(f => f.sharedMesh)
                .Where(m => m && (m.name.StartsWith("School ") || m.name == "D08 retained glass")).Distinct().ToArray();
            var chip = site.GetComponentInChildren<ParticleSystemRenderer>(true)?.mesh;
            var wood = scene ? scene.Wood.GetComponent<Renderer>().sharedMaterials : new Material[0];
            var brick = scene ? scene.Divider.GetComponent<Renderer>().sharedMaterial : null;
            Object.DestroyImmediate(site);
            Object.DestroyImmediate(feet);
            foreach (var mesh in meshes) if (mesh) Object.DestroyImmediate(mesh);
            if (chip) Object.DestroyImmediate(chip);
            if (brick) Object.DestroyImmediate(brick);
            foreach (var material in wood) if (material) Object.DestroyImmediate(material);
        }

        bool Solid(Vector3 center, Vector3 dir) =>
            world.Raycast(UnityAxes.ToCore(center - dir * .36f), UnityAxes.ToCore(center + dir * .36f), false, out _);

        void Shoot(Vector3 center, Vector3 dir, string material)
        {
            Vector3 from = center - dir * .36f;
            Assert.IsTrue(world.Raycast(UnityAxes.ToCore(from), UnityAxes.ToCore(center + dir * .36f), false, out var hit));
            Assert.AreEqual(material, hit.Collider.SurfaceMeta);
            Assert.IsInstanceOf<CourtyardBreakable>(hit.Collider.Target);
            simulation.Fire(UnityAxes.ToCore(from), UnityAxes.ToCore(dir * 330), 0, 0, 25, "rifle");
            simulation.Step(.003, world);
            Assert.IsEmpty(simulation.Shots);
        }

        [Test]
        public void RotatedGlassReopensLocallyAndResetsWithoutAnInvisibleSheet()
        {
            var pane = scene.Windows[0];
            int events = 0;
            pane.Shattered += _ => ++events;
            Vector3 dir = pane.transform.forward;
            Vector3 left = pane.Center - pane.transform.right * .52f + Vector3.up * .42f;
            Vector3 right = pane.Center + pane.transform.right * .48f - Vector3.up * .39f;
            int boxes = pane.GetComponentsInChildren<BoxCollider>(true).Length;
            for (int pass = 1; pass <= 3; pass++)
            {
                Assert.IsTrue(Solid(left, dir) && Solid(right, dir));
                Shoot(left, dir, SurfaceKinds.Glass);
                Assert.IsTrue(pane.Broken && pane.ActiveShards > 0 && !scene.Windows[1].Broken);
                int vehicle = 1 << CollisionLayers.ToUnityLayer(CollisionLayers.Vehicle);
                foreach (var shard in pane.GetComponentsInChildren<Rigidbody>())
                {
                    Assert.Less(Vector3.Distance(shard.position, left), .62f);
                    Assert.AreNotEqual(0, shard.excludeLayers.value & vehicle);
                }
                Assert.IsFalse(Solid(left, dir));
                Assert.IsTrue(Solid(right, dir));
                Shoot(right, dir, SurfaceKinds.Glass);
                Assert.AreEqual(pass, events);
                Assert.IsFalse(Solid(right, dir));
                Assert.IsTrue(Solid(pane.Center, dir));
                Assert.IsTrue(Solid(pane.Center + pane.transform.right * .78f, dir));
                scene.ResetDamage();
                scene.ResetDamage();
                Assert.IsFalse(pane.Broken);
                Assert.AreEqual(0, pane.ActiveShards);
                Assert.AreEqual(boxes, pane.GetComponentsInChildren<BoxCollider>(true).Length);
                Assert.IsTrue(Solid(left, dir) && Solid(right, dir));
            }
        }

        [Test]
        public void ResetRetiresTheActualArrowAnchorWithoutAddingColliders()
        {
            var wood = scene.Wood;
            var ray = wood.transform.right;
            var origin = wood.transform.TransformPoint(-.35f, 1.29f, .22f);
            int count = wood.GetComponents<BoxCollider>().Length;
            for (int i = 0; i < 3; i++)
            {
                Assert.IsTrue(world.Raycast(UnityAxes.ToCore(origin), UnityAxes.ToCore(origin + ray * .7f),
                    false, out var hit));
                var anchor = ((UnityBulletCollider)hit.Collider).Collider;
                simulation.Impact(hit, UnityAxes.ToCore(ray * 54), 50, "arrow");
                var other = wood.transform.TransformPoint(0, 1.29f, -.48f);
                Shoot(other, ray, SurfaceKinds.Wood);
                Shoot(other, ray, SurfaceKinds.Wood);
                Assert.IsFalse(Solid(other, ray));
                Assert.IsTrue(anchor.enabled);
                scene.ResetDamage();
                scene.ResetDamage();
                Assert.IsFalse(anchor.enabled);
                Assert.AreEqual(count, wood.GetComponents<BoxCollider>().Length);
                Assert.AreEqual(wood.RemainingCells, wood.GetComponents<BoxCollider>().Count(c => c.enabled));
            }
        }

        [Test]
        public void TwoCourseReplayAndLocalPlankDamagePreserveNeighbours()
        {
            var wall = scene.Walls[1];
            var d = -wall.transform.right;
            var eye = wall.transform.position + Vector3.up * 1.59f;
            var low = wall.transform.position + Vector3.up * .55f;
            for (int i = 1; i <= 5; ++i)
            {
                Shoot(i <= 3 ? eye : low, d, SurfaceKinds.Brick);
                Assert.AreEqual(125 - 25 * i, wall.Health);
                Assert.AreEqual(i < 3, Solid(eye, d));
                Assert.AreEqual(i < 5, Solid(low, d));
                Assert.AreEqual(i < 5, Solid(eye + wall.transform.forward * .65f, d));
            }
            Assert.AreEqual(125, scene.Walls[0].Health);
            var wood = scene.Wood;
            var p = wood.transform.TransformPoint(0, 1.3f, .28f);
            d = wood.transform.right;
            Shoot(p, d, SurfaceKinds.Wood);
            Assert.IsTrue(Solid(p, d));
            Shoot(p, d, SurfaceKinds.Wood);
            Assert.IsFalse(Solid(p, d));
            Assert.IsTrue(Solid(p - wood.transform.forward * .7f, d));
            scene.ResetDamage();
            Assert.IsTrue(Solid(p, d) && Solid(eye, -wall.transform.right));
            Assert.AreEqual(wood.RemainingCells, wood.GetComponents<BoxCollider>().Count(b => b.enabled));
        }

        [Test]
        public void PushedCrateHasTwoLayersAndSharesTheBoundedPool()
        {
            var prop = scene.Props[1];
            var body = prop.GetComponent<Rigidbody>();
            Vector3 home = body.position;
            Quaternion homeRotation = body.rotation;
            int hits = 0;
            scene.PropHit += (target, _) => { if (target == prop) hits++; };
            for (int pass = 1; pass <= 8; pass++)
            {
                body.position = home + Vector3.up * 1.5f;
                body.rotation = Quaternion.Euler(11, 55, -8);
                Physics.SyncTransforms();
                var center = body.position;
                var d = body.rotation * Vector3.forward;
                Shoot(center, d, SurfaceKinds.Wood);
                Assert.AreEqual(50, prop.Health,
                    $"pass={pass}, hits={hits}, simulated={body.position:F4}, rendered={prop.transform.position:F4}");
                Assert.IsTrue(Solid(center, d));
                Shoot(center, d, SurfaceKinds.Wood);
                Assert.IsFalse(Solid(center, d));
                Assert.IsTrue(Solid(center + body.rotation * Vector3.right * .21f, d));
                Assert.IsTrue(prop.ApplyFire(25));
                Assert.IsFalse(prop.gameObject.activeSelf);
                Assert.AreEqual(pass * 3, hits);
                scene.ResetDamage();
                Assert.AreEqual(75, prop.Health);
                Assert.Less(Vector3.Distance(home, body.position), .001f);
                Assert.Less(Quaternion.Angle(homeRotation, body.rotation), .05f);
                Assert.AreEqual(Vector3.zero, body.linearVelocity);
                Assert.AreEqual(Vector3.zero, body.angularVelocity);
                Assert.AreEqual(1, prop.GetComponents<BoxCollider>().Count(b => b.enabled));
                var pool = site.GetComponentsInChildren<ParticleSystem>(true).Where(s => s.name == "Impact chips").ToArray();
                Assert.LessOrEqual(pool.Length, 4);
                Assert.IsTrue(pool.All(b => b.particleCount == 0 && !b.GetComponent<Collider>()));
            }
        }
    }
}
