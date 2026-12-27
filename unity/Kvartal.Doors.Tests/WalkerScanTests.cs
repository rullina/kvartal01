using System;
using Kvartal.Contracts;
using Xunit;

namespace Kvartal.Doors.Tests
{
    public class WalkerScanTests
    {
        [Theory]
        [InlineData(0f, 1.25f, true)]  // Walking toward the door
        [InlineData(1.5f, 1.25f, true)] // Planar speed is valid even when total speed exceeds the cap.
        [InlineData(0f, 1.03f, false)] // Too slow
        [InlineData(0f, 3.25f, false)] // Teleport speed
        [InlineData(0.25f, 1f, false)] // Vertical movement only
        public void ScanOpensOnlyForWalkingApproach(float startY, float startZ, bool opens)
        {
            var leaf = DoorLeaf.Make(Vec3.Zero, Basis3.Identity, 1.0, 2.15);
            var leaves = new[] { leaf };
            var host = new Host();
            var use = new DoorUse();
            var walker = new Walker { Id = 1, Position = new Vec3(0f, startY, startZ) };

            use.Scan(DoorUse.ScanStep, new[] { walker }, leaves, host);
            AssertScanState(leaf, use, opens: false);

            walker.Position = new Vec3(0f, 0f, 1f);
            use.Scan(DoorUse.ScanStep, new[] { walker }, leaves, host);
            AssertScanState(leaf, use, opens);
        }

        [Fact]
        public void ScanDiscardsPositionWhenWalkerIsAbsent()
        {
            var leaf = DoorLeaf.Make(Vec3.Zero, Basis3.Identity, 1.0, 2.15);
            var leaves = new[] { leaf };
            var host = new Host();
            var use = new DoorUse();
            var walker = new Walker { Id = 1, Position = new Vec3(0f, 0f, 1.25f) };

            use.Scan(DoorUse.ScanStep, new[] { walker }, leaves, host);
            AssertScanState(leaf, use, opens: false);

            use.Scan(DoorUse.ScanStep, Array.Empty<Walker>(), leaves, host);
            AssertScanState(leaf, use, opens: false);

            // The same ID returns at a position that would open the door using stale history.
            walker.Position = new Vec3(0f, 0f, 1f);
            use.Scan(DoorUse.ScanStep, new[] { walker }, leaves, host);
            AssertScanState(leaf, use, opens: false);

            walker.Position = new Vec3(0f, 0f, 0.75f);
            use.Scan(DoorUse.ScanStep, new[] { walker }, leaves, host);
            AssertScanState(leaf, use, opens: true);
        }

        static void AssertScanState(DoorLeaf leaf, DoorUse use, bool opens)
        {
            Assert.Equal(opens, leaf.IsOpen);
            Assert.Equal(opens, leaf.IsMoving);
            Assert.Equal(opens ? 1 : 0, use.OpenedByNpc);
        }
    }
}
