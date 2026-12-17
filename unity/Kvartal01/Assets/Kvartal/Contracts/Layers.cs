using System;
using System.Collections.Generic;

namespace Kvartal.Contracts
{
    /// <summary>
    /// Слои коллизий. Номера Godot (1-based, как в Инспекторе) и их место в Unity.
    /// Правило: слой Unity = слой Godot + 7 (игровые слои Unity начинаются с 8, встроенные 0..7 не трогаем).
    /// Битовая маска Godot сдвигается влево на 8. Полная карта и источники: docs/unity/layers.md.
    /// </summary>
    public static class CollisionLayers
    {
        // Номера слоёв Godot, как в коде (collision_layer = 1 << (N-1)).
        public const int World = 1;            // мир: стены, пол, мебель, двери (layer 1)
        public const int Hitbox = 2;           // хитбоксы живых (PhysicalBone3D), только для лучей (layer 2)
        public const int Vehicle = 3;          // техника (layer 4 в битах, FX.LAYER_VEHICLE)
        public const int Player = 4;           // игрок, он же щит спецназа (layer 8 в битах)
        public const int Debris = 5;           // труп/рэгдолл/обломки (layer 16 в битах)
        public const int DoorGhost = 10;       // распахнутая створка: ничего не толкает, но луч F её находит (1 << 9)
        public const int MovementCapsule = 21; // капсулы движения толпы (1 << 20), пулей не берутся

        public const int UnityOffset = 7;
        public const int MaxGodotLayer = 24;   // выше слоёв не используем: в Unity 7 + 24 = 31

        /// <summary>Битовое значение слоя Godot: layer 3 → 4.</summary>
        public static int Bit(int godotLayer)
        {
            CheckRange(godotLayer);
            return 1 << (godotLayer - 1);
        }

        /// <summary>Номер слоя Unity по номеру слоя Godot.</summary>
        public static int ToUnityLayer(int godotLayer)
        {
            CheckRange(godotLayer);
            return godotLayer + UnityOffset;
        }

        public static int ToGodotLayer(int unityLayer)
        {
            int g = unityLayer - UnityOffset;
            CheckRange(g);
            return g;
        }

        /// <summary>
        /// Маска Godot → маска Unity. Старшие биты (слои 25..32), которых игра не использует, отбрасываются:
        /// маска «всё, кроме капсул движения» (~(1 &lt;&lt; 20)) превращается в «все слои игры, кроме капсул».
        /// </summary>
        public static int ToUnityMask(int godotMask)
        {
            int m = godotMask & ((1 << MaxGodotLayer) - 1);
            return m << (UnityOffset + 1);
        }

        public static int ToGodotMask(int unityMask) => (unityMask >> (UnityOffset + 1)) & ((1 << MaxGodotLayer) - 1);

        static void CheckRange(int godotLayer)
        {
            if (godotLayer < 1 || godotLayer > MaxGodotLayer)
                throw new ArgumentOutOfRangeException(nameof(godotLayer), godotLayer, "слой Godot вне 1.." + MaxGodotLayer);
        }

        /// <summary>Имя слоя в TagManager Unity.</summary>
        public static readonly IReadOnlyDictionary<int, string> Names = new Dictionary<int, string>
        {
            { World, "Kvartal.World" },
            { Hitbox, "Kvartal.Hitbox" },
            { Vehicle, "Kvartal.Vehicle" },
            { Player, "Kvartal.Player" },
            { Debris, "Kvartal.Debris" },
            { DoorGhost, "Kvartal.DoorGhost" },
            { MovementCapsule, "Kvartal.MovementCapsule" },
        };
    }

    /// <summary>
    /// Именованные маски, как они задаются в коде Godot (битовые значения Godot).
    /// В Unity переводятся через CollisionLayers.ToUnityMask.
    /// </summary>
    public static class LayerMasks
    {
        public static readonly int WorldOnly = CollisionLayers.Bit(CollisionLayers.World);
        public static readonly int WorldAndVehicle = WorldOnly | CollisionLayers.Bit(CollisionLayers.Vehicle);
        /// <summary>Пуля: все слои, кроме капсул движения (ballistics.gd: mask &amp;= ~(1 &lt;&lt; 20)).</summary>
        public static readonly int Bullet = ~CollisionLayers.Bit(CollisionLayers.MovementCapsule);
        /// <summary>Толпа ходит по миру и технике, друг друга обходит (guest.gd WALK_MASK).</summary>
        public static readonly int CrowdWalk = WorldAndVehicle | CollisionLayers.Bit(CollisionLayers.MovementCapsule);
        /// <summary>Игрок в движении: мир и техника (player.gd), в свободной прогулке вступления ещё и толпа.</summary>
        public static readonly int PlayerMove = WorldAndVehicle;
        public static readonly int PlayerMoveWithCrowd = PlayerMove | CollisionLayers.Bit(CollisionLayers.MovementCapsule);
        /// <summary>Падающий рэгдолл и труп сталкиваются с миром и техникой (body_manager.gd WORLD_MASK).</summary>
        public static readonly int Ragdoll = WorldAndVehicle;
        /// <summary>Обломки мебели и школы сталкиваются с миром и между собой (school.gd).</summary>
        public static readonly int SchoolDebris = WorldOnly | CollisionLayers.Bit(CollisionLayers.Debris);
        /// <summary>Эффекты разбитой техники: мир и техника (fx/debris.gd).</summary>
        public static readonly int VehicleDebris = WorldAndVehicle;
        /// <summary>Только навигация и взгляд на мир (navmesh, лучи звука).</summary>
        public static readonly int Navigation = WorldOnly;
    }

    /// <summary>
    /// Пары слоёв, которые сталкиваются физически. В Godot столкновение есть, если маска одного содержит слой
    /// другого; матрица Unity симметрична, поэтому пары берутся как объединение обоих направлений.
    /// Хитбоксы (2) в покое и створка-призрак (10) нужны лучам; из физических столкновений у хитбоксов только удар
    /// шасси (chassis.gd). Створка-призрак ни с кем не сталкивается.
    /// </summary>
    public static class LayerMatrix
    {
        public static readonly IReadOnlyList<(int A, int B)> CollidingPairs = new[]
        {
            (CollisionLayers.World, CollisionLayers.World),               // мебель и обломки о мир
            (CollisionLayers.Player, CollisionLayers.World),
            (CollisionLayers.Player, CollisionLayers.Vehicle),
            (CollisionLayers.Player, CollisionLayers.MovementCapsule),    // free_roam.gd
            (CollisionLayers.Debris, CollisionLayers.World),
            (CollisionLayers.Debris, CollisionLayers.Vehicle),
            (CollisionLayers.Debris, CollisionLayers.Debris),
            (CollisionLayers.MovementCapsule, CollisionLayers.World),
            (CollisionLayers.MovementCapsule, CollisionLayers.Vehicle),
            (CollisionLayers.MovementCapsule, CollisionLayers.MovementCapsule),
            // Шасси chassis.gd: layer 4 (слой 3), mask 1|2|4|16 = мир, хитбоксы, техника, обломки.
            (CollisionLayers.Vehicle, CollisionLayers.World),
            (CollisionLayers.Vehicle, CollisionLayers.Hitbox),
            (CollisionLayers.Vehicle, CollisionLayers.Vehicle),
            (CollisionLayers.Vehicle, CollisionLayers.Debris),
        };

        public static bool Collides(int godotLayerA, int godotLayerB)
        {
            foreach (var (a, b) in CollidingPairs)
                if ((a == godotLayerA && b == godotLayerB) || (a == godotLayerB && b == godotLayerA)) return true;
            return false;
        }
    }
}
