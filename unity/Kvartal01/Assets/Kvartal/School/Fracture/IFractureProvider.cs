using System;
using System.Collections.Generic;
using System.Numerics;
using Kvartal.Contracts;

namespace Kvartal.School.Fracture
{
    public enum FractureCause { Bullet, Blast, Fire, Impact, Collapse }

    /// <summary>
    /// Physics layers and masks for breakable objects and debris in Kvartal.Contracts.CollisionLayers / LayerMasks.
    /// Checked against scripts/school/dwall.gd, school.gd and barricade_desk.gd.
    /// </summary>
    public static class FractureLayers
    {
        /// <summary>Static wall cell (dwall.gd, collision_layer = 1, collision_mask = 0).</summary>
        public static readonly int WallCollisionLayer = CollisionLayers.Bit(CollisionLayers.World);
        public const int WallCollisionMask = 0;

        /// <summary>Window glass (school.gd, collision_layer = 1, collision_mask = 0).</summary>
        public static readonly int GlassCollisionLayer = CollisionLayers.Bit(CollisionLayers.World);
        public const int GlassCollisionMask = 0;

        /// <summary>Wall or slab fragment (school.gd spawn_debris/spawn_chunk, layer = 1 &lt;&lt; 4, mask = 1 | (1 &lt;&lt; 4)).</summary>
        public static readonly int CellDebrisCollisionLayer = CollisionLayers.Bit(CollisionLayers.Debris);
        public static readonly int CellDebrisCollisionMask = LayerMasks.WorldOnly | CollisionLayers.Bit(CollisionLayers.Debris);

        /// <summary>Barricade desk (barricade_desk.gd, collision_layer = 1, collision_mask = 1 | 4).</summary>
        public static readonly int BarricadeCollisionLayer = CollisionLayers.Bit(CollisionLayers.World);
        public static readonly int BarricadeCollisionMask = LayerMasks.WorldAndVehicle;

        /// <summary>Broken barricade boards (barricade_desk.gd, collision_layer = 1, collision_mask = 1).</summary>
        public static readonly int BoardDebrisCollisionLayer = CollisionLayers.Bit(CollisionLayers.World);
        public static readonly int BoardDebrisCollisionMask = LayerMasks.WorldOnly;
    }

    /// <summary>
    /// Stateless fracture request. The caller supplies current target hp (fraction 0..1)
    /// and receives the new hp. Wall cells, prefractured pieces and PhysX debris share this logic.
    /// The result depends only on the request and its seed.
    /// </summary>
    public sealed class FractureRequest
    {
        public string MaterialId;
        public string ItemId;                       // furniture item or null
        public FractureCause Cause;
        public double Hp = 1.0;
        public string Source = "";                  // rifle, mg, heli, gunship, police
        public double Damage = double.NaN;          // explicit damage in absolute hp (info.damage), otherwise use the table
        public double Power = 1.0;                  // blast strength or fire dose
        public double Distance, Radius;             // blast distance to target and radius
        public Vector3 Position;                    // world-space target center
        public Vector3 Size;                        // target (cell) size, m
        public Vector3 HitPoint;
        public Vector3 Direction = Vector3.UnitZ;   // bullet direction or direction from which the blast strikes
        public bool Exterior;
        public int Seed;

        public Vec3 PositionContract => DataFractureProvider.ToContract(Position);
        public Vec3 SizeContract => DataFractureProvider.ToContract(Size);
        public Vec3 HitPointContract => DataFractureProvider.ToContract(HitPoint);
        public Vec3 DirectionContract => DataFractureProvider.ToContract(Direction);

        /// <summary>Builds a request from a bullet hit (IBulletTarget.BulletHit).</summary>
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

        /// <summary>Builds a request from a blast (IBlastable.ApplyBlast).</summary>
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

        /// <summary>Builds a request from a fire dose (IFlammable.ApplyFire).</summary>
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
        public double Lifetime;                     // 0 means until the body manager freezes it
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

        /// <summary>Plays a sound event via ISfxService.PlayAt if applicable.</summary>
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
        public Vector3 Impulse;                     // impulse on a surviving body (furniture)
        public List<FracturePiece> Pieces = new List<FracturePiece>();
        public List<FractureEvent> Events = new List<FractureEvent>();

        public Vec3 ImpulseContract => DataFractureProvider.ToContract(Impulse);

        /// <summary>Plays all sound events in the result via ISfxService.</summary>
        public int DispatchSounds(ISfxService sfx)
        {
            if (sfx == null) return 0;
            int played = 0;
            for (int i = 0; i < Events.Count; i++)
                if (Events[i].PlayIfSound(sfx)) played++;
            return played;
        }

        /// <summary>Plays all sound events in the result via the registered Services.Sfx.</summary>
        public int DispatchSounds() => DispatchSounds(Services.Sfx);
    }

    /// <summary>Fracture provider for Godot cells, prefractured pieces and PhysX debris.</summary>
    public interface IFractureProvider
    {
        string Id { get; }
        bool Supports(string materialId);
        FractureResult Apply(FractureRequest request);
    }
}
