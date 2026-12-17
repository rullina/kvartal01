using System.Collections.Generic;
using UnityEngine;

namespace Kvartal.Bootstrap
{
    /// <summary>
    /// Матрица столкновений слоёв игры (docs/unity/layers.md). Применяется при старте программно:
    /// так она не зависит от того, сохранил ли редактор DynamicsManager.asset.
    /// Когда Kvartal.Contracts будет в main, пары берутся из LayerMatrix.CollidingPairs (задача U-00a), а не из этого списка.
    /// </summary>
    public static class PhysicsSetup
    {
        public const string World = "Kvartal.World";
        public const string Hitbox = "Kvartal.Hitbox";
        public const string Vehicle = "Kvartal.Vehicle";
        public const string Player = "Kvartal.Player";
        public const string Debris = "Kvartal.Debris";
        public const string DoorGhost = "Kvartal.DoorGhost";
        public const string MovementCapsule = "Kvartal.MovementCapsule";

        public static readonly string[] GameLayers = { World, Hitbox, Vehicle, Player, Debris, DoorGhost, MovementCapsule };

        /// <summary>Пары слоёв, которые сталкиваются. Остальные пары слоёв игры выключаются.</summary>
        public static readonly string[][] CollidingPairs =
        {
            new[] { World, World }, new[] { World, Vehicle }, new[] { World, Player }, new[] { World, Debris }, new[] { World, MovementCapsule },
            new[] { Hitbox, Vehicle },
            new[] { Vehicle, Vehicle }, new[] { Vehicle, Player }, new[] { Vehicle, Debris }, new[] { Vehicle, MovementCapsule },
            new[] { Player, MovementCapsule },
            new[] { Debris, Debris },
            new[] { MovementCapsule, MovementCapsule },
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void Apply()
        {
            var ids = new List<int>();
            foreach (string name in GameLayers)
            {
                int id = LayerMask.NameToLayer(name);
                if (id >= 0) ids.Add(id);
            }
            for (int i = 0; i < ids.Count; i++)
                for (int j = i; j < ids.Count; j++)
                    Physics.IgnoreLayerCollision(ids[i], ids[j], true);
            foreach (string[] pair in CollidingPairs)
            {
                int a = LayerMask.NameToLayer(pair[0]), b = LayerMask.NameToLayer(pair[1]);
                if (a >= 0 && b >= 0) Physics.IgnoreLayerCollision(a, b, false);
            }
        }
    }
}
