namespace Kvartal.Contracts
{
    // Contracts for Godot duck typing via has_method("bullet_hit"), has_meta("surface")
    // and the "vehicle" and "player" groups.

    /// <summary>Target notified of a bullet hit (bullet_hit(info) -> bool).</summary>
    public interface IBulletTarget
    {
        /// <summary>True means the target handled the hit. Skip bullet holes, sparks and surface audio.</summary>
        bool BulletHit(BulletHitInfo info);
    }

    /// <summary>What the bullet knows about the object it hit.</summary>
    public interface IBulletCollider : ISurface
    {
        /// <summary>Target with a hit handler, or null for objects such as walls.</summary>
        IBulletTarget Target { get; }
    }

    /// <summary>
    /// Godot info dictionary. Ballistics sets the first seven fields. Hitboxes and actors add Zone, IsTarget
    /// and Killed (info["zone"], info["is_target"], info["killed"]). The HUD reads them on hit_landed.
    /// </summary>
    public sealed class BulletHitInfo
    {
        public Vec3 Position;
        public Vec3 Normal;
        public Vec3 Velocity;
        public double Damage;
        public string Source;
        public IBulletCollider Collider;
        public int ShapeIndex;

        public string Zone;      // head, torso, arm, leg or null if the target has no zones
        public bool IsTarget;    // hit a living target (HUD marker)
        public bool Killed;      // hit killed the target
    }

    public readonly struct RayHit
    {
        public readonly Vec3 Position;
        public readonly Vec3 Normal;
        public readonly IBulletCollider Collider;
        public readonly int ShapeIndex;

        public RayHit(Vec3 position, Vec3 normal, IBulletCollider collider, int shapeIndex)
        {
            Position = position; Normal = normal; Collider = collider; ShapeIndex = shapeIndex;
        }
    }
}
