using System.Collections.Generic;
using Kvartal.Contracts;
using Xunit;

namespace Kvartal.Contracts.Tests
{
    public class LayerTests
    {
        [Theory]
        [InlineData(1, 1)]
        [InlineData(2, 2)]
        [InlineData(3, 4)]
        [InlineData(4, 8)]
        [InlineData(5, 16)]
        [InlineData(10, 1 << 9)]
        [InlineData(21, 1 << 20)]
        public void BitMatchesGodotValuesFoundInCode(int layer, int bit)
        {
            Assert.Equal(bit, CollisionLayers.Bit(layer));
        }

        [Fact]
        public void UnityLayersAreUserLayersAndDistinct()
        {
            var seen = new HashSet<int>();
            foreach (var kv in CollisionLayers.Names)
            {
                int u = CollisionLayers.ToUnityLayer(kv.Key);
                Assert.InRange(u, 8, 31);                 // 0..7 — встроенные слои Unity
                Assert.True(seen.Add(u));
                Assert.Equal(kv.Key, CollisionLayers.ToGodotLayer(u));
            }
            Assert.Equal(8, CollisionLayers.ToUnityLayer(CollisionLayers.World));
            Assert.Equal(28, CollisionLayers.ToUnityLayer(CollisionLayers.MovementCapsule));
        }

        [Fact]
        public void OutOfRangeLayersThrow()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() => CollisionLayers.ToUnityLayer(0));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => CollisionLayers.ToUnityLayer(25));
        }

        [Fact]
        public void MaskShiftMatchesLayerNumbers()
        {
            foreach (var kv in CollisionLayers.Names)
            {
                int unityBit = 1 << CollisionLayers.ToUnityLayer(kv.Key);
                Assert.Equal(unityBit, CollisionLayers.ToUnityMask(CollisionLayers.Bit(kv.Key)));
                Assert.Equal(CollisionLayers.Bit(kv.Key), CollisionLayers.ToGodotMask(unityBit));
            }
        }

        [Fact]
        public void BulletMaskSeesEverythingExceptMovementCapsules()
        {
            int unity = CollisionLayers.ToUnityMask(LayerMasks.Bullet);
            foreach (var kv in CollisionLayers.Names)
            {
                bool seen = (unity & (1 << CollisionLayers.ToUnityLayer(kv.Key))) != 0;
                Assert.Equal(kv.Key != CollisionLayers.MovementCapsule, seen);
            }
        }

        [Fact]
        public void NamedMasksMatchGodotConstants()
        {
            Assert.Equal(1 | 4, LayerMasks.WorldAndVehicle);          // body_manager.gd WORLD_MASK
            Assert.Equal(1 | 4 | (1 << 20), LayerMasks.CrowdWalk);    // guest.gd WALK_MASK
            Assert.Equal(1 | 16, LayerMasks.SchoolDebris);            // school.gd: 1 | (1 << 4)
        }

        [Fact]
        public void MatrixIsSymmetricAndOnlyUsesKnownLayers()
        {
            Assert.True(LayerMatrix.Collides(CollisionLayers.Player, CollisionLayers.World));
            Assert.True(LayerMatrix.Collides(CollisionLayers.World, CollisionLayers.Player));
            Assert.True(LayerMatrix.Collides(CollisionLayers.Vehicle, CollisionLayers.Hitbox));
            Assert.False(LayerMatrix.Collides(CollisionLayers.DoorGhost, CollisionLayers.World));
            Assert.False(LayerMatrix.Collides(CollisionLayers.Hitbox, CollisionLayers.World));
            foreach (var (a, b) in LayerMatrix.CollidingPairs)
            {
                Assert.True(CollisionLayers.Names.ContainsKey(a));
                Assert.True(CollisionLayers.Names.ContainsKey(b));
            }
        }
    }
}
