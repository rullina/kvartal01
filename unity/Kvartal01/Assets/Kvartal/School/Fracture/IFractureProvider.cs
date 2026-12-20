using System;
using System.Collections.Generic;
using System.Numerics;
using Kvartal.Contracts;

namespace Kvartal.School.Fracture
{
    public enum FractureCause { Bullet, Blast, Fire, Impact, Collapse }

    /// <summary>
    /// Физические слои и маски разрушаемых объектов и обломков в терминах Kvartal.Contracts.CollisionLayers / LayerMasks.
    /// Сверено с scripts/school/dwall.gd, school.gd и barricade_desk.gd.
    /// </summary>
    public static class FractureLayers
    {
        /// <summary>Статичная ячейка стены (dwall.gd: collision_layer = 1, collision_mask = 0).</summary>
        public static readonly int WallCollisionLayer = CollisionLayers.Bit(CollisionLayers.World);
        public const int WallCollisionMask = 0;

        /// <summary>Оконное стекло (school.gd: collision_layer = 1, collision_mask = 0).</summary>
        public static readonly int GlassCollisionLayer = CollisionLayers.Bit(CollisionLayers.World);
        public const int GlassCollisionMask = 0;

        /// <summary>Выбитый обломок стены / плиты (school.gd spawn_debris/spawn_chunk: layer = 1 &lt;&lt; 4, mask = 1 | (1 &lt;&lt; 4)).</summary>
        public static readonly int CellDebrisCollisionLayer = CollisionLayers.Bit(CollisionLayers.Debris);
        public static readonly int CellDebrisCollisionMask = LayerMasks.WorldOnly | CollisionLayers.Bit(CollisionLayers.Debris);

        /// <summary>Парта-баррикада (barricade_desk.gd: collision_layer = 1, collision_mask = 1 | 4).</summary>
        public static readonly int BarricadeCollisionLayer = CollisionLayers.Bit(CollisionLayers.World);
        public static readonly int BarricadeCollisionMask = LayerMasks.WorldAndVehicle;

        /// <summary>Доски разбитой баррикады (barricade_desk.gd: collision_layer = 1, collision_mask = 1).</summary>
        public static readonly int BoardDebrisCollisionLayer = CollisionLayers.Bit(CollisionLayers.World);
        public static readonly int BoardDebrisCollisionMask = LayerMasks.WorldOnly;
    }

    /// <summary>
    /// Запрос к поставщику разрушения. Поставщик не хранит состояние: текущее hp цели (доля 0..1)
    /// приходит в запросе, новое возвращается в результате. Так одну и ту же логику можно подставить
    /// под ячейки стены, префрактурные куски или обломки на PhysX, а результат зависит только от запроса и seed.
    /// </summary>
    public sealed class FractureRequest
    {
        public string MaterialId;
        public string ItemId;                       // предмет мебели или null
        public FractureCause Cause;
        public double Hp = 1.0;
        public string Source = "";                  // rifle, mg, heli, gunship, police
        public double Damage = double.NaN;          // явный урон в абсолютных hp (info.damage), иначе по таблице
        public double Power = 1.0;                  // взрыв: сила; огонь: доза
        public double Distance, Radius;             // взрыв: расстояние до цели и радиус
        public Vector3 Position;                    // центр цели в мире
        public Vector3 Size;                        // размер цели (ячейки), м
        public Vector3 HitPoint;
        public Vector3 Direction = Vector3.UnitZ;   // куда летит пуля или откуда бьёт взрыв
        public bool Exterior;
        public int Seed;

        public Vec3 PositionContract => DataFractureProvider.ToContract(Position);
        public Vec3 SizeContract => DataFractureProvider.ToContract(Size);
        public Vec3 HitPointContract => DataFractureProvider.ToContract(HitPoint);
        public Vec3 DirectionContract => DataFractureProvider.ToContract(Direction);

        /// <summary>Создать запрос по контрактному попаданию пули (IBulletTarget.BulletHit).</summary>
        public static FractureRequest FromBulletHit(
            string materialId, BulletHitInfo info, double hp, Vec3 targetPosition, Vec3 targetSize,
            string itemId = null, bool useHitDamage = false, bool exterior = false, int seed = 0)
        {
            if (info == null) throw new ArgumentNullException(nameof(info));
            Vec3 dir = info.Velocity.LengthSquared > 1e-12f ? info.Velocity.Normalized() : new Vec3(0f, 0f, 1f);
            return new FractureRequest
            {
                MaterialId = materialId,
                ItemId = itemId,
                Cause = FractureCause.Bullet,
                Hp = hp,
                Source = info.Source ?? "",
                Damage = useHitDamage && info.Damage > 0.0 ? info.Damage : double.NaN,
                Position = DataFractureProvider.FromContract(targetPosition),
                Size = DataFractureProvider.FromContract(targetSize),
                HitPoint = DataFractureProvider.FromContract(info.Position),
                Direction = DataFractureProvider.FromContract(dir),
                Exterior = exterior,
                Seed = seed,
            };
        }

        /// <summary>Создать запрос по контрактному взрыву (IBlastable.ApplyBlast).</summary>
        public static FractureRequest FromBlast(
            string materialId, Vec3 blastPosition, double power, double radius, double hp,
            Vec3 targetPosition, Vec3 targetSize, string itemId = null, bool exterior = false, int seed = 0)
        {
            Vec3 delta = targetPosition - blastPosition;
            double dist = delta.Length;
            Vec3 dir = dist > 1e-6 ? delta / (float)dist : new Vec3(0f, 1f, 0f);
            return new FractureRequest
            {
                MaterialId = materialId,
                ItemId = itemId,
                Cause = FractureCause.Blast,
                Hp = hp,
                Power = power,
                Distance = dist,
                Radius = radius,
                Position = DataFractureProvider.FromContract(targetPosition),
                Size = DataFractureProvider.FromContract(targetSize),
                HitPoint = DataFractureProvider.FromContract(targetPosition),
                Direction = DataFractureProvider.FromContract(dir),
                Exterior = exterior,
                Seed = seed,
            };
        }

        /// <summary>Создать запрос по контрактной дозе огня (IFlammable.ApplyFire).</summary>
        public static FractureRequest FromFire(
            string materialId, double dose, double hp, Vec3 targetPosition, Vec3 targetSize,
            string itemId = null, bool exterior = false, int seed = 0)
        {
            return new FractureRequest
            {
                MaterialId = materialId,
                ItemId = itemId,
                Cause = FractureCause.Fire,
                Hp = hp,
                Power = dose,
                Position = DataFractureProvider.FromContract(targetPosition),
                Size = DataFractureProvider.FromContract(targetSize),
                HitPoint = DataFractureProvider.FromContract(targetPosition),
                Direction = Vector3.UnitY,
                Exterior = exterior,
                Seed = seed,
            };
        }
    }

    public sealed class FracturePiece
    {
        public string MaterialId;
        public string Name;
        public Vector3 Center, Size, Velocity, AngularVelocity;
        public double Mass;
        public double Lifetime;                     // 0: до замораживания менеджером тел
        public int CollisionLayer;
        public int CollisionMask;

        public Vec3 CenterContract => DataFractureProvider.ToContract(Center);
        public Vec3 SizeContract => DataFractureProvider.ToContract(Size);
        public Vec3 VelocityContract => DataFractureProvider.ToContract(Velocity);
        public Vec3 AngularVelocityContract => DataFractureProvider.ToContract(AngularVelocity);
    }

    public sealed class FractureEvent
    {
        public string Kind;                         // sound | effect
        public string Name;
        public double Db;
        public int Amount;
        public double Lifetime, Alpha;
        public Vector3 At;

        public Vec3 AtContract => DataFractureProvider.ToContract(At);

        /// <summary>Если событие звуковое, проиграть его через контрактный ISfxService.PlayAt.</summary>
        public bool PlayIfSound(ISfxService sfx)
        {
            if (sfx == null || Kind != "sound" || string.IsNullOrEmpty(Name)) return false;
            sfx.PlayAt(Name, AtContract, (float)Db);
            return true;
        }
    }

    public sealed class FractureResult
    {
        public double Hp;
        public int StageIndex;
        public string StageId;
        public bool StageChanged;
        public bool Destroyed;
        public bool Handled;
        public bool Collision = true;
        public Vector3 Impulse;                     // толчок по уцелевшему телу (мебель)
        public List<FracturePiece> Pieces = new List<FracturePiece>();
        public List<FractureEvent> Events = new List<FractureEvent>();

        public Vec3 ImpulseContract => DataFractureProvider.ToContract(Impulse);

        /// <summary>Проиграть все звуковые события результата через контрактный ISfxService.</summary>
        public int DispatchSounds(ISfxService sfx)
        {
            if (sfx == null) return 0;
            int played = 0;
            for (int i = 0; i < Events.Count; i++)
                if (Events[i].PlayIfSound(sfx)) played++;
            return played;
        }

        /// <summary>Проиграть все звуковые события результата через установленный Services.Sfx.</summary>
        public int DispatchSounds() => DispatchSounds(Services.Sfx);
    }

    /// <summary>Поставщик разрушения (ячейки Godot, префрактурные куски, обломки PhysX).</summary>
    public interface IFractureProvider
    {
        string Id { get; }
        bool Supports(string materialId);
        FractureResult Apply(FractureRequest request);
    }
}
