using System.Collections.Generic;
using System.Linq;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using NUnit.Framework;
using UnityEngine;
using SectionStage = Kvartal.School.Destruction.SectionStage;

namespace Kvartal.DemoRange.Tests
{
    public sealed class CourtyardDestructionTests
    {
        static readonly int World = CollisionLayers.ToUnityMask(LayerMasks.WorldOnly);
        readonly UnityBulletWorld world = new UnityBulletWorld { mask = World };
        readonly BulletSimulator simulation = new BulletSimulator();
        Transform yard, school, feet;
        Mesh original;
        MeshFilter shell;
        CourtyardDestruction scene;

        // Mirror DemoYardBuilder's shared visual batch and independent solid boxes.
        [SetUp]
        public void Build()
        {
            simulation.Clear();
            yard = new GameObject("D08 fixture").transform;
            yard.position = new Vector3(220, 20, 260);
            school = Child(yard, "School");
            school.localPosition = new Vector3(-13, 0, -5);
            feet = Child(yard, "Feet");
            var crate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            crate.name = "Movable crate";
            crate.layer = CollisionLayers.ToUnityLayer(CollisionLayers.World);
            crate.transform.SetParent(school, false);
            crate.transform.localPosition = new Vector3(1.45f, .30f, -1.10f);
            crate.GetComponent<BoxCollider>().size = new Vector3(.54f, .52f, .42f);
            crate.AddComponent<Rigidbody>().mass = 4;

            var parts = new List<CombineInstance>();
            void Add(string label, Vector3 center, Vector3 size)
            {
                var part = Child(school, label);
                part.localPosition = center;
                part.gameObject.layer = crate.layer;
                part.gameObject.AddComponent<BoxCollider>().size = size;
                parts.Add(new CombineInstance
                {
                    mesh = crate.GetComponent<MeshFilter>().sharedMesh,
                    transform = Matrix4x4.TRS(center, Quaternion.identity, size)
                });
            }
            Add("Floor and entrance", new Vector3(.65f, -.10f, 0), new Vector3(8.3f, .2f, 6));
            Add("Entrance lintel", new Vector3(3.4f, 2.65f, 0), new Vector3(.2f, .7f, 1.8f));
            foreach (int sign in new[] { -1, 1 })
            {
                Add("Side wall", new Vector3(0, 1.5f, sign * 2.8f), new Vector3(6.6f, 3, .2f));
                Add("Entrance pier", new Vector3(3.4f, 1.5f, sign * 1.9f), new Vector3(.2f, 3, 2));
            }
            shell = Child(school, "Walls and floor").gameObject.AddComponent<MeshFilter>();
            original = new Mesh();
            original.CombineMeshes(parts.ToArray());
            shell.sharedMesh = original;
            shell.gameObject.AddComponent<MeshRenderer>().sharedMaterial = crate.GetComponent<Renderer>().sharedMaterial;
        }

        static Transform Child(Transform parent, string label)
        {
            var node = new GameObject(label).transform;
            node.SetParent(parent, false);
            return node;
        }

        [TearDown]
        public void Remove()
        {
            if (scene) scene.ResetDamage();
            var opened = shell.sharedMesh;
            var chip = yard.GetComponentInChildren<ParticleSystemRenderer>()?.mesh;
            var glass = yard.GetComponentsInChildren<MeshFilter>(true)
                .FirstOrDefault(f => f.name == "Broken glass edge")?.sharedMesh;
            Object.DestroyImmediate(yard.gameObject);
            if (glass) Object.DestroyImmediate(glass);
            if (chip) Object.DestroyImmediate(chip);
            if (opened && opened != original) Object.DestroyImmediate(opened);
            Object.DestroyImmediate(original);
        }

        bool Through(Vector3 point, Vector3 direction, out RayHit hit) =>
            world.Raycast(UnityAxes.ToCore(point - direction * .35f), UnityAxes.ToCore(point + direction * .35f), false, out hit);

        void Shoot(Vector3 point, Vector3 direction, string surface)
        {
            Assert.True(Through(point, direction, out var hit));
            Assert.AreEqual(surface, hit.Collider.SurfaceMeta);
            Assert.NotNull(hit.Collider.Target);
            simulation.Fire(UnityAxes.ToCore(point - direction * .35f), UnityAxes.ToCore(direction * 32), 0, 0, 25, "rifle");
            simulation.Step(.022, world);
            Assert.IsEmpty(simulation.Shots);
        }

        [Test]
        public void BadLayoutFailsBeforeRemovingAnyBacking()
        {
            school.Find("Side wall").GetComponent<BoxCollider>().size = Vector3.one;
            Assert.Throws<System.InvalidOperationException>(() => CourtyardDestruction.Install(yard, feet));
            Assert.AreSame(original, shell.sharedMesh);
            Assert.True(school.GetComponentsInChildren<Collider>().All(box => box.enabled));
            Assert.IsNull(yard.GetComponent<CourtyardDestruction>());
        }

        [Test]
        public void TwoIndependentPanesOpenForShotsButKeepGuardsAndSills()
        {
            scene = CourtyardDestruction.Install(yard, feet);
            Assert.AreSame(scene, CourtyardDestruction.Install(yard, feet));
            Assert.AreEqual(2, scene.Windows.Count);
            Assert.AreEqual(2, feet.GetComponents<CourtyardBoxPush>().Length);
            Assert.AreNotSame(original, shell.sharedMesh);
            Assert.AreEqual(6 * 36, original.triangles.Length);
            Assert.AreEqual(2 * 36, shell.sharedMesh.triangles.Length);
            foreach (var pane in scene.Windows)
            {
                var center = pane.Center;
                Assert.False(pane.Broken);
                var rim = pane.GetComponentsInChildren<MeshFilter>(true).Single(f => f.name == "Broken glass edge");
                Assert.False(rim.gameObject.activeSelf);
                Assert.IsNull(rim.GetComponent<Collider>());
                Shoot(center, Vector3.forward, SurfaceKinds.Glass);
                Assert.True(rim.gameObject.activeSelf);
                Assert.AreEqual(64 * 3, rim.sharedMesh.triangles.Length);
                Assert.True(pane.Broken);
                Assert.False(Through(center, Vector3.forward, out _));
                Assert.True(Through(center + Vector3.right * .25f, Vector3.forward, out var guard));
                Assert.AreEqual(SurfaceKinds.Metal, guard.Collider.SurfaceMeta);
                Assert.IsNull(guard.Collider.Target);
                Assert.True(Through(center - Vector3.up * 1.3f, Vector3.forward, out var sill));
                Assert.IsNull(sill.Collider.Target);
            }
            Assert.LessOrEqual(scene.Windows.Sum(p => p.ActiveShards), 32);
            scene.ResetDamage();
            foreach (var pane in scene.Windows)
            {
                Assert.False(pane.Broken);
                Assert.AreEqual(0, pane.ActiveShards);
                Assert.False(pane.GetComponentsInChildren<MeshFilter>().Any(f => f.name == "Broken glass edge"));
                Assert.True(Through(pane.Center, Vector3.forward, out _));
            }
        }

        static bool Blocked(Vector3 floor) => Physics.CapsuleCast(floor + Vector3.up * .32f + Vector3.right * .65f,
            floor + Vector3.up * 1.45f + Vector3.right * .65f, .29f, Vector3.left, 1.3f, World, QueryTriggerInteraction.Ignore);

        [Test]
        public void UpperOpeningPassesShotsBeforeTheFinalBreachPassesAWalker()
        {
            scene = CourtyardDestruction.Install(yard, feet);
            Assert.False(Blocked(school.TransformPoint(new Vector3(3.4f, 0, 0))));
            Assert.AreEqual(2, scene.Walls.Count);
            foreach (var wall in scene.Walls)
            {
                var floor = wall.transform.position;
                var eye = floor + Vector3.up * 1.59f;
                var low = floor + Vector3.up * .55f;
                Assert.True(Blocked(floor));
                Shoot(eye, Vector3.left, SurfaceKinds.Brick);
                Assert.AreEqual(SectionStage.Cracked, wall.Stage);
                Shoot(eye, Vector3.left, SurfaceKinds.Brick);
                Shoot(eye, Vector3.left, SurfaceKinds.Brick);
                Assert.AreEqual(SectionStage.UpperGone, wall.Stage);
                Assert.False(Through(eye, Vector3.left, out _));
                Assert.True(Blocked(floor));
                Shoot(low, Vector3.left, SurfaceKinds.Brick);
                Shoot(low, Vector3.left, SurfaceKinds.Brick);
                Assert.False(wall.IsAlive);
                Assert.False(Blocked(floor));
                Assert.True(Through(floor, Vector3.down, out _));
                Assert.True(Through(floor + Vector3.up * 2.6f, Vector3.left, out var header));
                Assert.IsNull(header.Collider.Target);
            }
            scene.ResetDamage();
            foreach (var wall in scene.Walls)
            {
                Assert.AreEqual(SectionStage.Intact, wall.Stage);
                Assert.True(Blocked(wall.transform.position));
            }
        }

        [Test]
        public void ParkingDividerFollowsYardAndSharesTheTwoCourseHitPath()
        {
            yard.rotation = Quaternion.Euler(0, 31, 0);
            scene = CourtyardDestruction.Install(yard, feet);
            var panel = scene.Divider;
            Assert.AreEqual(3, scene.Props.Count);
            Assert.AreEqual(2, scene.Walls.Count);
            Assert.AreEqual(2, panel.GetComponentsInChildren<CourtyardWallImpact>().Length);
            var center = yard.TransformPoint(new Vector3(3.45f, 0, -3.5f));
            Assert.Less(Vector3.Distance(center, panel.transform.position), .001f);
            var eye = center + Vector3.up * 1.59f;
            var low = center + Vector3.up * .55f;
            var direction = yard.right;
            Assert.True(Through(eye, direction, out var hit));
            Assert.AreSame(panel, hit.Collider.Target);
            Assert.False(Through(eye + yard.forward * 1.50f, direction, out _));
            for (int i = 0; i < 3; i++) Shoot(eye, direction, SurfaceKinds.Brick);
            Assert.False(Through(eye, direction, out _));
            Assert.True(Through(low, direction, out _));
            Shoot(low, -direction, SurfaceKinds.Brick);
            Shoot(low, -direction, SurfaceKinds.Brick);
            Assert.False(Through(low, direction, out _));
            scene.ResetDamage();
            Assert.True(Through(eye, direction, out _));
            Assert.True(Through(low, direction, out _));
        }

        [Test]
        public void CratesNotifyOncePerHitStopBurningAndRestore()
        {
            scene = CourtyardDestruction.Install(yard, feet);
            var kinds = new List<DamageKind>();
            scene.PropHit += (target, hit) => kinds.Add(hit.Kind);
            Assert.AreEqual(3, scene.Props.Count);
            foreach (var crate in scene.Props)
            {
                kinds.Clear();
                var start = crate.transform.position;
                Shoot(start, Vector3.forward, SurfaceKinds.Wood);
                Assert.AreEqual(50, crate.Health);
                Assert.True(crate.ApplyFire(50));
                Assert.False(crate.ApplyFire(50));
                Assert.False(Through(start, Vector3.forward, out _));
                CollectionAssert.AreEqual(new[] { DamageKind.Bullet, DamageKind.Fire }, kinds);
                crate.transform.position += Vector3.up;
                scene.ResetDamage();
                Assert.AreEqual(start, crate.transform.position);
                Assert.AreEqual(75, crate.Health);
                Assert.True(Through(start, Vector3.forward, out _));
            }
        }
    }
}
