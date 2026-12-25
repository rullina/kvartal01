using System.Numerics;
using Kvartal.Contracts;

namespace Kvartal.Vehicles.Drive
{
    /// <summary>Ground or obstacle ray hit. Renamed from RayHit to avoid shadowing Kvartal.Contracts.RayHit.</summary>
    public struct GroundRayHit
    {
        public Vector3 Position;
        public Vector3 Normal;

        public RayHit ToContract(IBulletCollider collider = null, int shapeIndex = 0) =>
            new RayHit(Mathf.ToContract(Position), Mathf.ToContract(Normal), collider, shapeIndex);
    }

    /// <summary>Chassis ray and surface queries. Hosts use Unity Physics.Raycast or Godot intersect_ray.</summary>
    public interface IGroundProbe
    {
        /// <summary>Casts a ray between the endpoints on ground and vehicle layers, excluding the vehicle's own colliders.</summary>
        bool Raycast(Vector3 from, Vector3 to, out GroundRayHit hit);

        /// <summary>Surface below the point (0 dry, 1 wet, 2 grass, 3 dirt).</summary>
        int Surface(Vector3 point);
    }

    /// <summary>
    /// Rigid chassis body. The host applies forces to a Unity Rigidbody or a test rig.
    /// World axes use Y up and nose -Z as in Godot. The host rotates them for Unity.
    /// </summary>
    public interface IChassisBody
    {
        double Mass { get; }
        /// <summary>World-space body origin.</summary>
        Vector3 Position { get; }
        /// <summary>Body orientation from local to world axes.</summary>
        Quaternion Rotation { get; }
        Vector3 LinearVelocity { get; set; }
        Vector3 AngularVelocity { get; set; }
        bool Sleeping { get; set; }
        bool Frozen { get; set; }

        /// <summary>Force at a point. offset runs from body origin to point in world axes, as in Godot's apply_force.</summary>
        void ApplyForce(Vector3 force, Vector3 offset);
        void ApplyCentralForce(Vector3 force);
    }

    /// <summary>Per-step body contact data from Jolt or PhysX for toe damage and sound.</summary>
    public struct BodyContact
    {
        /// <summary>World-space point and normal.</summary>
        public Vector3 Point;
        public Vector3 Normal;
        public Vector3 Impulse;
        /// <summary>Body velocity at the contact point relative to the collider.</summary>
        public Vector3 RelativeVelocity;
    }
}
