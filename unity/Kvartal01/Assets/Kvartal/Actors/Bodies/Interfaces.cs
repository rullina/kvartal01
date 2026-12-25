using System.Collections.Generic;
using System.Numerics;

namespace Kvartal.Actors.Bodies
{
    /// <summary>Ragdoll hitbox bone (Godot PhysicalBone3D, Unity Rigidbody on a joint).</summary>
    public interface IBodyBone
    {
        Vector3 Position { get; set; }
        Vector3 LinearVelocity { get; set; }
        Vector3 AngularVelocity { get; set; }
        double Mass { get; }
        double LinearDamp { set; }
        double AngularDamp { set; }
        /// <summary>The physics engine considers the bone asleep.</summary>
        bool Sleeping { get; }
        /// <summary>Collision layer and mask (corpse 16, world 1 | 4).</summary>
        void SetCollision(int layer, int mask);
        /// <summary>Ignore collisions between bones of the same person.</summary>
        void IgnoreCollisionWith(IBodyBone other);
        /// <summary>Apply an impulse at offset from the bone center.</summary>
        void ApplyImpulse(Vector3 impulse, Vector3 offset);
        void ApplyCentralImpulse(Vector3 impulse);
    }

    /// <summary>Dead actor as seen by the body manager.</summary>
    public interface IRagdollActor
    {
        /// <summary>The scene object still exists (is_instance_valid).</summary>
        bool Valid { get; }
        IReadOnlyList<IBodyBone> Bones { get; }
        /// <summary>Frozen body (actor's frozen flag).</summary>
        bool Frozen { set; get; }
        /// <summary>Stop ragdoll simulation (physical_bones_stop_simulation).</summary>
        void StopSimulation();
        void StartSimulation();
        /// <summary>Set the skeleton pose from a snapshot of bone transforms. The host chooses the format, e.g. 7 numbers per bone.</summary>
        void ApplyPose(object pose);
        /// <summary>Enable or disable pose effect updates (fx, fx_late).</summary>
        void SetPoseEffects(bool active);
        /// <summary>Apply the pose once and switch to manual skeleton updates.</summary>
        void FreezeSkeleton();
        /// <summary>Resume automatic skeleton updates.</summary>
        void ThawSkeleton();
        /// <summary>Remove the corpse from the scene (queue_free).</summary>
        void Remove();
    }

    /// <summary>Camera view for culling excess corpses.</summary>
    public interface ICameraView
    {
        bool InFrustum(Vector3 point);
        double DistanceTo(Vector3 point);
    }

    /// <summary>Body manager access to raycasts and the camera.</summary>
    public interface IBodyWorld
    {
        /// <summary>
        /// Top of the highest corpse below the point (ray from p+2.2 to p−0.6 on the corpse layer, excluding own bones).
        /// Return null if none. Exclude all own bones or a standing actor could rise 1.8 m.
        /// </summary>
        double? CorpseTopBelow(Vector3 point, IRagdollActor self);

        /// <summary>Check pelvis support with a 0.7 m downward ray against the world or other bodies, excluding own bones.</summary>
        bool HasSupportBelow(Vector3 pelvis, IRagdollActor self);

        /// <summary>Current camera or null.</summary>
        ICameraView Camera { get; }
    }
}
