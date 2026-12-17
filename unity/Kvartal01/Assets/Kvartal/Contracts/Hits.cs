namespace Kvartal.Contracts
{
    // Контракты, которые в Godot были утиной типизацией: has_method("bullet_hit"), has_meta("surface"),
    // группы "vehicle" и "player".

    /// <summary>Цель, которой пуля сообщает о попадании (bullet_hit(info) -> bool).</summary>
    public interface IBulletTarget
    {
        /// <summary>true — цель обработала попадание сама, дырка, искры и звук поверхности не нужны.</summary>
        bool BulletHit(BulletHitInfo info);
    }

    /// <summary>Что пуля знает о том, во что попала.</summary>
    public interface IBulletCollider : ISurface
    {
        /// <summary>Цель с обработчиком попадания или null (у стены его нет).</summary>
        IBulletTarget Target { get; }
    }

    /// <summary>
    /// Словарь info из Godot. Первые семь полей заполняет Ballistics, Zone, IsTarget и Killed дописывают хитбоксы
    /// и актёры (как info["zone"], info["is_target"], info["killed"]), HUD читает их в hit_landed.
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

        public string Zone;      // head, torso, arm, leg; null, если цель зон не знает
        public bool IsTarget;    // попали по живой цели (метка на HUD)
        public bool Killed;      // попадание убило цель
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
