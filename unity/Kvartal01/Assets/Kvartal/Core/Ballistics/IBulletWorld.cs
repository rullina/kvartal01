using Kvartal.Contracts;

namespace Kvartal.Core.Ballistics
{
    /// <summary>Omit only the firing actor while retaining other actors and the scenery.</summary>
    public interface IActorBulletWorld : IBulletWorld
    {
        bool RaycastExcept(object shooter, Vec3 from, Vec3 to, bool excludePlayer, out RayHit hit);
    }

    /// <summary>Bullet world physics provides raycasts and player position.</summary>
    public interface IBulletWorld
    {
        /// <summary>
        /// Find the first collider on from→to across all layers except movement capsules
        /// (CollisionLayers.MovementCapsule, Godot layer 21, LayerMasks.Bullet). Include triggers
        /// (Godot collide_with_areas). With excludePlayer, ignore the player's body
        /// to prevent self-hits. Starting inside a collider yields no hit.
        /// </summary>
        bool Raycast(Vec3 from, Vec3 to, bool excludePlayer, out RayHit hit);

        /// <summary>Player foot position. Return false when no player is present.</summary>
        bool TryGetPlayerPosition(out Vec3 position);
    }
}
