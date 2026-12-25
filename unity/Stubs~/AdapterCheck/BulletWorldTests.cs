using System;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using NUnit.Framework;
using UnityEngine;

namespace Kvartal.AdapterCheck
{
    public class BulletWorldTests
    {
        [SetUp]
        public void Setup() { StubScene.Clear(); Physics.Handler = null; }

        static Collider NewCollider(string name, Transform parent = null)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.parent = parent;
            return go.AddComponent<BoxCollider>();
        }

        [Test]
        public void AxesAreMirroredInZ()
        {
            var u = new Vector3(1f, 2f, 3f);
            Assert.AreEqual(new Vec3(1f, 2f, -3f), UnityAxes.ToCore(u));
            Assert.AreEqual(u, UnityAxes.ToUnity(UnityAxes.ToCore(u)));
            Assert.AreEqual(-Math.PI / 2, UnityAxes.YawToCore(90f), 1e-9);
        }

        [Test]
        public void RaycastPicksNearestAndConvertsAxes()
        {
            var far = NewCollider("far");
            var near = NewCollider("near");
            near.gameObject.AddComponent<BulletSurface>().surface = "wood";
            Physics.Handler = (Vector3 o, Vector3 d, RaycastHit[] r, float max, int mask, QueryTriggerInteraction q) =>
            {
                r[0] = new RaycastHit { point = new Vector3(0, 1, 9), normal = new Vector3(0, 0, -1), distance = 9, collider = far };
                r[1] = new RaycastHit { point = new Vector3(0, 1, 4), normal = new Vector3(0, 0, -1), distance = 4, collider = near };
                return 2;
            };
            var world = new UnityBulletWorld();
            // ray in core coordinates, where forward is −Z and maps to +Z in Unity
            Assert.IsTrue(world.Raycast(new Vec3(0, 1, 0), new Vec3(0, 1, -10), false, out var hit));
            Assert.AreEqual(new Vec3(0, 1, -4), hit.Position);
            Assert.AreEqual(new Vec3(0, 0, 1), hit.Normal);
            Assert.AreEqual("wood", hit.Collider.SurfaceMeta);
            Assert.IsFalse(hit.Collider.IsVehicle);
            Assert.AreEqual("wood", SurfaceKinds.ForImpact(hit.Collider));
        }

        [Test]
        public void RaycastPassesDirectionLengthAndMask()
        {
            Vector3 gotDir = default; float gotMax = 0; int gotMask = 0; QueryTriggerInteraction gotQ = default;
            Physics.Handler = (Vector3 o, Vector3 d, RaycastHit[] r, float max, int mask, QueryTriggerInteraction q) =>
            { gotDir = d; gotMax = max; gotMask = mask; gotQ = q; return 0; };
            var world = new UnityBulletWorld { mask = CollisionLayers.ToUnityMask(LayerMasks.Bullet) };
            Assert.IsFalse(world.Raycast(new Vec3(0, 0, 0), new Vec3(0, 0, -20), false, out _));
            Assert.AreEqual(new Vector3(0, 0, 1), gotDir);
            Assert.AreEqual(20f, gotMax, 1e-4f);
            Assert.AreEqual(QueryTriggerInteraction.Collide, gotQ);
            Assert.AreEqual(0, gotMask & (1 << CollisionLayers.ToUnityLayer(CollisionLayers.MovementCapsule)));
            Assert.AreNotEqual(0, gotMask & (1 << CollisionLayers.ToUnityLayer(CollisionLayers.World)));
        }

        [Test]
        public void PlayerBodyIsSkippedOnlyWhenAsked()
        {
            var player = new GameObject("player");
            var mine = NewCollider("body", player.transform);
            var wall = NewCollider("wall");
            Physics.Handler = (Vector3 o, Vector3 d, RaycastHit[] r, float max, int mask, QueryTriggerInteraction q) =>
            {
                r[0] = new RaycastHit { point = new Vector3(0, 1, 1), distance = 1, collider = mine };
                r[1] = new RaycastHit { point = new Vector3(0, 1, 6), distance = 6, collider = wall };
                return 2;
            };
            var world = new UnityBulletWorld { playerRoot = player.transform };
            Assert.IsTrue(world.Raycast(Vec3.Zero, new Vec3(0, 0, -10), true, out var skip));
            Assert.AreEqual(-6f, skip.Position.Z, 1e-5f);
            Assert.IsTrue(world.Raycast(Vec3.Zero, new Vec3(0, 0, -10), false, out var own));
            Assert.AreEqual(-1f, own.Position.Z, 1e-5f);
        }

        [Test]
        public void VehicleFlagAndSurfaceComeFromParent()
        {
            var car = new GameObject("car");
            var body = car.AddComponent<BulletSurface>();
            body.vehicle = true;
            var col = new UnityBulletCollider(NewCollider("door", car.transform));
            Assert.IsTrue(col.IsVehicle);
            Assert.IsNull(col.SurfaceMeta);
            Assert.AreEqual("metal", SurfaceKinds.ForImpact(col));
        }

        [Test]
        public void TargetIsFoundInParents()
        {
            var root = new GameObject("actor");
            var target = root.AddComponent<TargetBehaviour>();
            var col = new UnityBulletCollider(NewCollider("bone", root.transform));
            Assert.AreSame(target, col.Target);
        }

        [Test]
        public void BulletSystemStepsSimulatorWithFixedDelta()
        {
            var go = new GameObject("bullets");
            var system = go.AddComponent<BulletSystem>();
            Time.fixedDeltaTime = 1f / 60f;
            system.simulator.Fire(new Vec3(0, 1.6f, 0), new Vec3(0, 0, -100), 3.8, 0.04, 100, "rifle");
            float y0 = system.simulator.Shots[0].Pos.Y;
            StubScene.Invoke(system, "FixedUpdate");
            Assert.Less(system.simulator.Shots[0].Pos.Y, y0);       // gravity took effect
            Assert.Less(system.simulator.Shots[0].Pos.Z, 0f);
        }

        sealed class TargetBehaviour : MonoBehaviour, IBulletTarget
        {
            public bool BulletHit(BulletHitInfo info) => true;
        }
    }
}
