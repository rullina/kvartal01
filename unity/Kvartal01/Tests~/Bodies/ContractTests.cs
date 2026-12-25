using System;
using System.Numerics;
using Kvartal.Contracts;

namespace Kvartal.Actors.Bodies.Tests
{
    public static class ContractTests
    {
        public static void Run(TestContext t)
        {
            // 1. BodyManager collision layers use Kvartal.Contracts.CollisionLayers / LayerMasks.
            t.Check(BodyManager.Layer == CollisionLayers.Bit(CollisionLayers.Debris), "BodyManager.Layer == Bit(Debris)");
            t.Check(BodyManager.WorldMask == LayerMasks.WorldAndVehicle, "BodyManager.WorldMask == LayerMasks.WorldAndVehicle");
            t.Check(BodyManager.Layer == 16 && BodyManager.WorldMask == 5, "BodyManager.Layer/WorldMask numeric parity with body_manager.gd");

            // 2. Round-trip conversion between System.Numerics.Vector3 and Kvartal.Contracts.Vec3.
            var orig = new Vector3(-3.5f, 1.25f, 8.75f);
            Vec3 c = BodyManager.ToContract(orig);
            t.Check(BodyManager.FromContract(c) == orig, "BodyManager.ToContract/FromContract round-trip");

            // 3. Gore.SurfaceKind and Gore.BasisUp(Vec3) agree with Gore.BasisUp(Vector3).
            t.Check(Gore.SurfaceKind == SurfaceKinds.Flesh, "Gore.SurfaceKind == SurfaceKinds.Flesh");
            var n = new Vector3(0.2f, 0.9f, -0.35f);
            var (vx, vy, vz) = Gore.BasisUp(n);
            var (cx, cy, cz) = Gore.BasisUp(BodyManager.ToContract(n));
            t.Check(BodyManager.FromContract(cx) == vx, "Gore.BasisUp(Vec3) X parity");
            t.Check(BodyManager.FromContract(cy) == vy, "Gore.BasisUp(Vec3) Y parity");
            t.Check(BodyManager.FromContract(cz) == vz, "Gore.BasisUp(Vec3) Z parity");

            // 4. Contract overloads WakeAt(..., Vec3, Vec3) and Blast(Vec3, ...) match the base methods.
            var world = new FakeWorld();
            var mgr = new BodyManager(world);
            var actor = new FakeActor("c1", new Vector3(2f, 0.5f, 0f));
            mgr.Track(actor);

            // Wait for the body to freeze.
            for (int i = 0; i < 20; i++)
            {
                mgr.Tick(0.1);
                mgr.OnSkeletonUpdated(actor, "pose");
            }
            mgr.Tick(0.1);
            t.Check(mgr.IsFrozen(actor), "BodyManager froze calm actor");

            // Wake it via WakeAt with Contracts.Vec3.
            var bone = actor.BoneList[0];
            bool woke = mgr.WakeAt(actor, bone, new Vec3(4f, 1f, 0f), new Vec3(2f, 0.6f, 0f));
            t.Check(woke && !mgr.IsFrozen(actor), "BodyManager.WakeAt(Vec3) woke frozen actor");
            t.Check(bone.Impulses.Count == 1 && bone.Impulses[0].impulse == new Vector3(4f, 1f, 0f), "BodyManager.WakeAt(Vec3) applied exact impulse");

            // Freeze it again and wake it via Blast(Vec3, ...).
            for (int i = 0; i < 20; i++)
            {
                mgr.Tick(0.1);
                mgr.OnSkeletonUpdated(actor, "pose");
            }
            mgr.Tick(0.1);
            t.Check(mgr.IsFrozen(actor), "BodyManager re-froze actor before Blast");

            mgr.Blast(new Vec3(0f, 0.5f, 0f), 10.0, 15.0);
            t.Check(!mgr.IsFrozen(actor), "BodyManager.Blast(Vec3) woke frozen actor in radius");
            t.Check(bone.Central.Count == 1 && bone.Central[0].X > 0f && bone.Central[0].Y > 0f, "BodyManager.Blast(Vec3) applied outward+upward impulse");
        }
    }
}
