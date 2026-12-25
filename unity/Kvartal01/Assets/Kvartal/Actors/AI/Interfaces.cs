using System;
using Kvartal.Contracts;

namespace Kvartal.Actors.AI
{
    /// <summary>AI target (player). In Godot, a Node3D in the "player" group.</summary>
    public interface IAimTarget
    {
        Vec3 Position { get; }
    }

    /// <summary>Police AI requirements for an officer (Godot scripts/actors/actor.gd).</summary>
    public interface IPoliceActor
    {
        /// <summary>is_instance_valid() checks whether the node still exists.</summary>
        bool IsValid { get; }
        bool Alive { get; }
        /// <summary>state == "down" or "knocked".</summary>
        bool IsDown { get; }
        /// <summary>state == "rising" (getting up after a fall).</summary>
        bool IsRising { get; }
        /// <summary>The officer still has a movement target.</summary>
        bool HasGoal { get; }
        /// <summary>"police" or "swat".</summary>
        string Kind { get; }
        Vec3 Position { get; set; }
        bool CrouchWanted { get; set; }
        void AimAt(IAimTarget target, bool hold);
        void ShootAt(IAimTarget target);
        /// <summary>Run to the point and crouch on arrival (actor.take_cover).</summary>
        void TakeCover(Vec3 position);
        /// <summary>The officer got up (got_up signal). The adapter calls NotifyGotUp on the AI.</summary>
        event Action GotUp;
    }

    /// <summary>Check line of sight before a burst by raycasting from the officer's chest to the aim point on the world layer.</summary>
    public interface ILineOfSight
    {
        /// <summary>True if no obstacle lies more than a meter from the target along the ray.</summary>
        bool ClearShot(IPoliceActor shooter, IAimTarget target);
    }

    /// <summary>Look up map markers by name (find_child), e.g. PoliceEntry, SwatStop1, CrowdCenter.</summary>
    public interface IMapMarkers
    {
        bool TryFind(string name, out Vec3 position);
    }

    /// <summary>Get an officer of the requested kind (Godot ActorPool.take).</summary>
    public interface IPoliceSpawner
    {
        IPoliceActor Take(string kind);
    }

    /// <summary>Crowd AI requirements for a civilian (Godot actor.gd with kind "civilian").</summary>
    public interface ICrowdActor
    {
        bool IsValid { get; }
        bool Alive { get; }
        bool IsDown { get; }
        bool HasGoal { get; }
        /// <summary>state == "idle".</summary>
        bool IsIdle { get; }
        Vec3 Position { get; }
        bool Fleeing { get; set; }
        /// <summary>Place on the ground and turn (global_position, yaw, rotation.y).</summary>
        void Place(Vec3 position, float yaw);
        void Panic(Vec3 from);
        void RunTo(Vec3 position);
        /// <summary>Remove from the world (queue_free()).</summary>
        void Free();
    }

    public interface ICrowdSpawner
    {
        ICrowdActor CreateCivilian();
    }

    /// <summary>Panic loop (Godot AudioStreamPlayer from Sfx.play("panic", -60, true)).</summary>
    public interface IPanicBed
    {
        void SetVolumeDb(float db);
    }
}
