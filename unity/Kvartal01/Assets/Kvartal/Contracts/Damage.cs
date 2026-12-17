namespace Kvartal.Contracts
{
    public enum DamageKind
    {
        Bullet,
        Blast,
        Fire,
        Collision,
        Fall,
        Other,
    }

    /// <summary>Урон, который получает живое существо. Godot: player.damage(amount, origin := Vector3.INF), actor.apply_fire(amount).</summary>
    public readonly struct DamageInfo
    {
        public readonly double Amount;
        public readonly DamageKind Kind;
        /// <summary>Откуда пришёл удар (для стрелок на экране); Vec3.PositiveInfinity, если неизвестно.</summary>
        public readonly Vec3 Origin;
        /// <summary>Кто нанёс: "rifle", "mg", "police", "fire"...; null, если не важно.</summary>
        public readonly string Source;
        /// <summary>head, torso, arm, leg или null.</summary>
        public readonly string Zone;

        public DamageInfo(double amount, DamageKind kind = DamageKind.Other, Vec3? origin = null, string source = null, string zone = null)
        {
            Amount = amount; Kind = kind; Origin = origin ?? Vec3.PositiveInfinity; Source = source; Zone = zone;
        }

        public bool HasOrigin => Origin.IsFinite;
    }

    /// <summary>Всё, что можно ранить: игрок, бойцы, толпа, техника.</summary>
    public interface IDamageable
    {
        bool IsAlive { get; }

        /// <summary>Применить урон. Смерть и падение объект объявляет событиями GameEvents (ActorDied, PlayerDowned).</summary>
        void TakeDamage(in DamageInfo damage);
    }

    /// <summary>Реагирует на взрыв: apply_blast(pos, power) у игрока, бойцов, школы, ломаемых объектов.</summary>
    public interface IBlastable
    {
        void ApplyBlast(Vec3 position, double power);
    }

    /// <summary>Горит: actor.apply_fire(amount). true, если от огня погиб.</summary>
    public interface IFlammable
    {
        bool ApplyFire(double amount);
    }

    /// <summary>Живой человек в мире: игрок не входит (у него свой контракт здоровья), бойцы и толпа входят.</summary>
    public interface IActor : IDamageable
    {
        /// <summary>"police", "swat", "civilian", "yarik"...</summary>
        string Kind { get; }
        Vec3 Position { get; }
    }

    /// <summary>Укрытие: узел группы "cover" с метой cover_radius (в Godot по умолчанию 0,9).</summary>
    public interface ICover
    {
        Vec3 Position { get; }
        float Radius { get; }
        /// <summary>Узел жив, не помечен на удаление и всё ещё в группе "cover" (WorldBreaker убирает объект из группы сразу).</summary>
        bool IsValid { get; }
    }

    /// <summary>Источник положения, за которым что-то следует (узел-цель, кузов машины, маркер).</summary>
    public interface IPositionSource
    {
        Vec3 Position { get; }
        bool IsValid { get; }
    }
}
