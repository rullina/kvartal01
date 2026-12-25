using System;
using System.Collections.Generic;

namespace Kvartal.Contracts
{
    /// <summary>
    /// Collision layers with 1-based Godot Inspector numbers and Unity equivalents.
    /// Unity layer = Godot layer + 7. Game layers start at 8. Leave built-in layers 0..7 untouched.
    /// Shift the Godot bitmask left by 8. See docs/unity/layers.md for the full mapping and sources.
    /// </summary>
    public static class CollisionLayers
    {
        // Godot layer numbers as used in code (collision_layer = 1 << (N-1)).
        public const int World = 1;            // world including walls, floor, furniture and doors (layer 1)
        public const int Hitbox = 2;           // living hitboxes (PhysicalBone3D), raycasts only (layer 2)
        public const int Vehicle = 3;          // vehicles (bit value 4, FX.LAYER_VEHICLE)
        public const int Player = 4;           // player and SWAT shield (bit value 8)
        public const int Debris = 5;           // corpse, ragdoll or debris (bit value 16)
        public const int DoorGhost = 10;       // open door leaf with no push response, detectable by the F ray (1 << 9)
        public const int MovementCapsule = 21; // crowd movement capsules (1 << 20), ignored by bullets

        public const int UnityOffset = 7;
        public const int MaxGodotLayer = 24;   // highest supported layer because Unity ends at 7 + 24 = 31

        /// <summary>Godot layer bit value (layer 3 → 4).</summary>
        public static int Bit(int godotLayer)
        {
            CheckRange(godotLayer);
            return 1 << (godotLayer - 1);
        }

        /// <summary>Unity layer number for a Godot layer number.</summary>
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
        /// Convert a Godot mask to Unity, dropping unused high bits (layers 25..32).
        /// "All except movement capsules" (~(1 &lt;&lt; 20)) becomes "all game layers except capsules".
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
                throw new ArgumentOutOfRangeException(nameof(godotLayer), godotLayer, "Godot layer outside 1.." + MaxGodotLayer);
        }

        /// <summary>Layer name in Unity TagManager.</summary>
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
    /// Named masks from Godot code using Godot bit values.
    /// Use CollisionLayers.ToUnityMask in Unity.
    /// </summary>
    public static class LayerMasks
    {
        public static readonly int WorldOnly = CollisionLayers.Bit(CollisionLayers.World);
        public static readonly int WorldAndVehicle = WorldOnly | CollisionLayers.Bit(CollisionLayers.Vehicle);
        /// <summary>Bullets hit all layers except movement capsules (ballistics.gd: mask &amp;= ~(1 &lt;&lt; 20)).</summary>
        public static readonly int Bullet = ~CollisionLayers.Bit(CollisionLayers.MovementCapsule);
        /// <summary>Crowds walk on the world and vehicles and avoid each other (guest.gd WALK_MASK).</summary>
        public static readonly int CrowdWalk = WorldAndVehicle | CollisionLayers.Bit(CollisionLayers.MovementCapsule);
        /// <summary>Moving player collides with world and vehicles (player.gd), plus crowds during intro free roam.</summary>
        public static readonly int PlayerMove = WorldAndVehicle;
        public static readonly int PlayerMoveWithCrowd = PlayerMove | CollisionLayers.Bit(CollisionLayers.MovementCapsule);
        /// <summary>Falling ragdolls and corpses collide with the world and vehicles (body_manager.gd WORLD_MASK).</summary>
        public static readonly int Ragdoll = WorldAndVehicle;
        /// <summary>Furniture and school debris collide with the world and each other (school.gd).</summary>
        public static readonly int SchoolDebris = WorldOnly | CollisionLayers.Bit(CollisionLayers.Debris);
        /// <summary>Damaged vehicle effects collide with the world and vehicles (fx/debris.gd).</summary>
        public static readonly int VehicleDebris = WorldAndVehicle;
        /// <summary>World only for navigation and queries (navmesh, audio rays).</summary>
        public static readonly int Navigation = WorldOnly;
    }

    /// <summary>
    /// Physical collision pairs. Godot collides if either mask contains the other layer.
    /// Unity's matrix is symmetric, so combine both directions.
    /// At rest, hitboxes (2) and the ghost door leaf (10) support raycasts. Hitboxes physically collide
    /// only with the chassis (chassis.gd). The ghost door leaf has no physical collisions.
    /// </summary>
    public static class LayerMatrix
    {
        public static readonly IReadOnlyList<(int A, int B)> CollidingPairs = new[]
        {
            (CollisionLayers.World, CollisionLayers.World),               // furniture and debris against the world
            (CollisionLayers.Player, CollisionLayers.World),
            (CollisionLayers.Player, CollisionLayers.Vehicle),
            (CollisionLayers.Player, CollisionLayers.MovementCapsule),    // free_roam.gd
            (CollisionLayers.Debris, CollisionLayers.World),
            (CollisionLayers.Debris, CollisionLayers.Vehicle),
            (CollisionLayers.Debris, CollisionLayers.Debris),
            (CollisionLayers.MovementCapsule, CollisionLayers.World),
            (CollisionLayers.MovementCapsule, CollisionLayers.Vehicle),
            (CollisionLayers.MovementCapsule, CollisionLayers.MovementCapsule),
            // Chassis (chassis.gd) uses bit value 4 (layer 3), mask 1|2|4|16 for world, hitboxes, vehicles and debris.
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
