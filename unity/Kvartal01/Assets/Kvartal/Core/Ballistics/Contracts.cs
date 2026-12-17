namespace Kvartal.Core.Ballistics
{
    // Интерфейсы этого файла описывают то, что в Godot делалось утиной типизацией
    // (has_method("bullet_hit"), has_meta("surface"), группа "vehicle", группа "player").
    // Когда U-00 заведёт Kvartal.Contracts, IBulletTarget, IBulletCollider и BulletHitInfo переедут туда.

    /// <summary>Цель, которой пуля сообщает о попадании (bullet_hit(info) -> bool).</summary>
    public interface IBulletTarget
    {
        /// <summary>true — цель обработала попадание сама, дырка, искры и звук поверхности не нужны.</summary>
        bool BulletHit(BulletHitInfo info);
    }

    /// <summary>Что пуля знает о том, во что попала.</summary>
    public interface IBulletCollider
    {
        /// <summary>Цель с обработчиком попадания или null (у стены его нет).</summary>
        IBulletTarget Target { get; }

        /// <summary>Метаданные "surface" (wood, metal, glass...) или null.</summary>
        string SurfaceMeta { get; }

        /// <summary>Сам коллайдер или его родитель входит в группу vehicle: звук металла.</summary>
        bool IsVehicle { get; }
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

    /// <summary>Физика мира для пули: луч и положение игрока.</summary>
    public interface IBulletWorld
    {
        /// <summary>
        /// Первый коллайдер на отрезке from→to. Участвуют все слои, кроме капсул движения (слой 21 в Godot),
        /// триггеры тоже (в Godot collide_with_areas). При excludePlayer тело игрока в расчёт не берётся
        /// (свои пули его не задевают). Старт внутри коллайдера попадания не даёт.
        /// </summary>
        bool Raycast(Vec3 from, Vec3 to, bool excludePlayer, out RayHit hit);

        /// <summary>Положение ног игрока; false, если игрока в мире нет.</summary>
        bool TryGetPlayerPosition(out Vec3 position);
    }
}
