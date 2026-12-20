using System;
using System.Collections.Generic;
using Kvartal.Contracts;
using Xunit;

namespace Kvartal.Doors.Tests
{
    public sealed class ContractParityTests
    {
        sealed class FixedRandom : IRandom
        {
            public double RandfRange(double from, double to) => (from + to) * 0.5;
        }

        sealed class RecordingHost : IDoorHost
        {
            public readonly List<(string sound, Vec3 at, double db)> Sounds = new List<(string, Vec3, double)>();
            public readonly List<(Vec3 at, int count)> ChipEvents = new List<(Vec3, int)>();
            public double LastShake;

            public void Play(string sound, Vec3 at, double db) => Sounds.Add((sound, at, db));
            public void Chips(Vec3 at, int count) => ChipEvents.Add((at, count));
            public void Shake(double amount) => LastShake = amount;
        }

        [Fact]
        public void DuplicateVec3IsRemovedFromDoorsAssembly()
        {
            var doorTypes = typeof(DoorLeaf).Assembly.GetTypes();
            Assert.DoesNotContain(doorTypes, t => t.Namespace == "Kvartal.Doors" && t.Name == "Vec3");
            Assert.Equal(typeof(Vec3), typeof(DoorLeaf).GetField("Hinge").FieldType);
            Assert.Equal(typeof(Vec3), typeof(Hatch).GetField("LidPivot").FieldType);
        }

        [Fact]
        public void DoorCollisionLayersMatchContractsLayerMap()
        {
            Assert.Equal(DoorLeaf.SolidLayer, CollisionLayers.Bit(CollisionLayers.World));
            Assert.Equal(DoorLeaf.GhostLayer, CollisionLayers.Bit(CollisionLayers.DoorGhost));
            Assert.False(LayerMatrix.Collides(CollisionLayers.DoorGhost, CollisionLayers.Player));
            Assert.False(LayerMatrix.Collides(CollisionLayers.DoorGhost, CollisionLayers.MovementCapsule));
            Assert.True((LayerMasks.Bullet & DoorLeaf.GhostLayer) != 0);

            var leaf = DoorLeaf.Make(Vec3.Zero, Basis3.Identity, 1.0, 2.15);
            Assert.Equal(DoorLeaf.SolidLayer, leaf.CollisionLayer);
            leaf.OpenNow(new Vec3(0f, 0f, 1f));
            Assert.Equal(DoorLeaf.GhostLayer, leaf.CollisionLayer);
            leaf.CloseNow();
            Assert.Equal(DoorLeaf.SolidLayer, leaf.CollisionLayer);
        }

        [Fact]
        public void DoorLeafImplementsISurfaceAndAcceptsBulletHitInfo()
        {
            var leaf = DoorLeaf.Make(Vec3.Zero, Basis3.Identity, 1.0, 2.15);
            ISurface surface = leaf;
            Assert.Equal(SurfaceKinds.Wood, SurfaceKinds.ForImpact(surface));
            Assert.False(surface.IsVehicle);

            var host = new RecordingHost();
            var rng = new FixedRandom();
            var hit = new BulletHitInfo
            {
                Position = new Vec3(0f, 1.1f, 0f),
                Velocity = new Vec3(0f, 0f, -20f),
                Damage = 160.0,
                Source = "rifle",
            };

            bool consumed = leaf.BulletHit(hit, host, rng, out KnockResult knock);
            Assert.False(consumed);
            Assert.True(leaf.Knocked);
            Assert.True(knock.LinearVelocity.Length > 0f);
            Assert.Equal(0.15, host.LastShake, 6);
            Assert.Contains(host.Sounds, s => s.sound == SurfaceKinds.Fence && Math.Abs(s.db - 2.0) < 1e-6);
        }

        [Fact]
        public void DoorUseIsWalkingAndPromptMatchGodotRules()
        {
            Assert.True(DoorUse.IsWalking(true, "walk", false));
            Assert.False(DoorUse.IsWalking(false, "walk", false));
            Assert.False(DoorUse.IsWalking(true, "walk", true));
            foreach (string dead in new[] { "down", "dying", "knocked", "rising" })
                Assert.False(DoorUse.IsWalking(true, dead, false));

            Assert.Equal("E — открыть дверь", DoorUse.Prompt("E", false));
            Assert.Equal("E — закрыть дверь", DoorUse.Prompt("E", true));
        }

        [Fact]
        public void LidBurstFires26RoundsOverOneSecondAroundPivotOffset()
        {
            var burst = new LidBurst();
            var rng = new FixedRandom();
            var pivot = new Vec3(-18.4f, 9.1f, -1.65f);
            burst.Start();

            int total = 0;
            bool finished = false;
            for (int i = 0; i < 60 && !finished; i++)
            {
                var shots = burst.Step(1.0 / 60.0, pivot, rng, out finished);
                foreach (var p in shots)
                {
                    // Midpoint of ranges: x in [-0.2, 0.25] -> 0.025; y in [-0.45, 0.5] -> 0.025 + 0.55; z in [-0.55, 0.55] -> 0
                    Assert.Equal(pivot.X + 0.025f, p.X, 4);
                    Assert.Equal(pivot.Y + 0.575f, p.Y, 4);
                    Assert.Equal(pivot.Z, p.Z, 4);
                }
                total += shots.Count;
            }

            Assert.True(finished);
            Assert.Equal(LidBurst.RoundsPerBurst, total);
            Assert.False(burst.Active);
        }
    }
}
