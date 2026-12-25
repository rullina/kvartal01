using System;
using System.Numerics;
using Kvartal.Contracts;

namespace Kvartal.Vehicles.Drive.Tests
{
    public static class ContractTests
    {
        public static void Run(TestContext t)
        {
            // 1. Round-trip conversion between System.Numerics.Vector3 and Kvartal.Contracts.Vec3.
            var orig = new Vector3(-2.5f, 0.8f, 14.25f);
            Vec3 c = Mathf.ToContract(orig);
            Vector3 back = Mathf.FromContract(c);
            t.Check(orig == back, "Mathf.ToContract/FromContract round-trip");

            // 2. GroundRayHit does not shadow Kvartal.Contracts.RayHit and converts via ToContract().
            var ground = new FlatGround();
            t.Check(ground.Raycast(new Vector3(1f, 2f, -3f), new Vector3(1f, -2f, -3f), out GroundRayHit ghit), "FlatGround.Raycast hits plane");
            RayHit chit = ghit.ToContract();
            t.Check(chit.Position.Equals(new Vec3(1f, 0f, -3f)), "GroundRayHit.ToContract Position");
            t.Check(chit.Normal.Equals(new Vec3(0f, 1f, 0f)), "GroundRayHit.ToContract Normal");

            // 3. Check chassis collision layers against Kvartal.Contracts.CollisionLayers / LayerMasks.
            t.Check(Chassis.CollisionLayer == CollisionLayers.Vehicle, "Chassis.CollisionLayer == CollisionLayers.Vehicle");
            t.Check(Chassis.GroundMask == LayerMasks.WorldAndVehicle, "Chassis.GroundMask == LayerMasks.WorldAndVehicle");
            t.Check(LayerMatrix.Collides(CollisionLayers.Vehicle, CollisionLayers.Player), "Vehicle collides with Player");
            t.Check((LayerMasks.Bullet & CollisionLayers.Bit(Chassis.CollisionLayer)) != 0, "Bullet mask includes Vehicle layer");

            // 4. Chassis implements ISurface (car, IsVehicle = true).
            t.Check(typeof(ISurface).IsAssignableFrom(typeof(Chassis)), "Chassis implements ISurface");
            var spec = DriveSpec.Niva();
            var stand = new RigidBodyStand(spec, new Vector3(0f, 0.6f, 0f));
            var chassis = new Chassis(spec, stand, ground);
            ISurface surface = chassis;
            t.Check(surface.IsVehicle, "Chassis.IsVehicle == true");
            t.Check(SurfaceKinds.ForImpact(surface) == SurfaceKinds.Car, "SurfaceKinds.ForImpact(Chassis) == car");
        }

        sealed class FlatGround : IGroundProbe
        {
            public bool Raycast(Vector3 from, Vector3 to, out GroundRayHit hit)
            {
                if (from.Y >= 0f && to.Y <= 0f)
                {
                    float t = from.Y / (from.Y - to.Y);
                    hit = new GroundRayHit { Position = Vector3.Lerp(from, to, t), Normal = Vector3.UnitY };
                    return true;
                }
                hit = default;
                return false;
            }
            public int Surface(Vector3 point) => 0;
        }
    }
}
