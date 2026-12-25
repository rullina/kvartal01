using System;
using System.Collections.Generic;
using Kvartal.Contracts;
using Xunit;

namespace Kvartal.Crowd.Tests
{
    [Collection("GameEvents")]
    public sealed class ContractParityTests
    {
        [Fact]
        public void DuplicateV3IsRemovedFromCrowdAssembly()
        {
            var crowdTypes = typeof(AudienceData).Assembly.GetTypes();
            Assert.DoesNotContain(crowdTypes, t => t.Namespace == "Kvartal.Crowd" && (t.Name == "V3" || t.Name == "Vec3"));

            Assert.Equal(typeof(Vec3), typeof(SeatedGuest).GetField("Up").FieldType);
            Assert.Equal(typeof(Vec3), typeof(SeatedGuest).GetField("Right").FieldType);
            Assert.Equal(typeof(Vec3), typeof(SeatedGuest).GetField("Axis").FieldType);
            Assert.Equal(typeof(Vec3[]), typeof(AudienceData).GetMethod("Escape").ReturnType);
        }

        [Fact]
        public void CrowdCollisionLayersMatchGuestAndBallisticsContract()
        {
            int capsuleBit = CollisionLayers.Bit(CollisionLayers.MovementCapsule);

            // guest.gd includes the world, vehicles and crowd movement capsules in WALK_MASK.
            Assert.NotEqual(0, LayerMasks.CrowdWalk & CollisionLayers.Bit(CollisionLayers.World));
            Assert.NotEqual(0, LayerMasks.CrowdWalk & CollisionLayers.Bit(CollisionLayers.Vehicle));
            Assert.NotEqual(0, LayerMasks.CrowdWalk & capsuleBit);

            // In free_roam.gd the player collides with the crowd, but bullets ignore movement capsules.
            Assert.NotEqual(0, LayerMasks.PlayerMoveWithCrowd & capsuleBit);
            Assert.Equal(0, LayerMasks.Bullet & capsuleBit);
            Assert.True(LayerMatrix.Collides(CollisionLayers.Player, CollisionLayers.MovementCapsule));
            Assert.True(LayerMatrix.Collides(CollisionLayers.MovementCapsule, CollisionLayers.World));
        }

        [Fact]
        public void WaveSchedulerIntegratesWithShotFiredContractEvent()
        {
            GameEvents.Reset();
            try
            {
                var rooms = new Dictionary<string, WaveRoom>();
                foreach (var kv in V.Crowd.GetProperty("rooms").EnumerateObject())
                    rooms[kv.Name] = new WaveRoom(kv.Value.GetProperty("y0").GetDouble(), kv.Value.GetProperty("z").GetDouble());

                var byCoords = new WaveScheduler(rooms);
                var byEvent = new WaveScheduler(rooms);

                var shotOrigin = new Vec3(1.5f, 4.35f, 6.2f);
                List<string> expectedNow = byCoords.HearShot(shotOrigin.X, shotOrigin.Y, shotOrigin.Z, "203", 12.0);
                List<string> actualNow = null;

                using (GameEvents.Subscribe<ShotFired>(evt =>
                {
                    actualNow = byEvent.HearShot(evt.Origin, "203", 12.0);
                }))
                {
                    GameEvents.Publish(new ShotFired(shotOrigin, "player"));
                }

                Assert.NotNull(actualNow);
                Assert.Equal(expectedNow, actualNow);
                Assert.Equal(byCoords.OriginFloor, byEvent.OriginFloor);
                Assert.True(byEvent.IsAlerted("203"));
                Assert.True(byEvent.Active);
            }
            finally
            {
                GameEvents.Reset();
            }
        }

        [Fact]
        public void EscapePathsReturnFiniteContractVectorsForAllRoomTypes()
        {
            var rooms = V.Crowd.GetProperty("rooms");
            foreach (string code in new[] { "101", "203", "204", "Учительская" })
            {
                RectXZ rect = V.Rect(rooms.GetProperty(code));
                var start = new Vec3(rect.CenterX, code.StartsWith("1", StringComparison.Ordinal) ? 0.6f : 4.35f, rect.CenterZ + 0.5f);
                Vec3[] path = AudienceData.Escape(code, rect, start, 3);

                Assert.True(path.Length >= 5, "слишком короткий маршрут для " + code);
                foreach (Vec3 wp in path)
                {
                    Assert.True(wp.IsFinite, "некорректная точка маршрута для " + code);
                    Assert.Equal(start.Y, wp.Y);
                }
            }
        }

        [Fact]
        public void HeadPoseAndBodyPickUseContractVec3()
        {
            var guest = new SeatedGuest
            {
                Track = Gestures.TrackFor(0),
                Lean = 0.08,
                Delay = 0.2,
                Phase = 0.5,
                Up = Vec3.Up,
                Right = Vec3.Right,
                Axis = Vec3.Right,
                Base = new Quat(0f, 0f, 0f, 1f),
                Chest = new Quat(0f, 0f, 0f, 1f),
            };

            HeadPose.Compute(guest, 2.5, -1.0, true, 1.0, new Vec3(2.0f, 0f, 2.0f), out Quat head, out Quat spine);
            double headNorm = Math.Sqrt(head.X * head.X + head.Y * head.Y + head.Z * head.Z + head.W * head.W);
            double spineNorm = Math.Sqrt(spine.X * spine.X + spine.Y * spine.Y + spine.Z * spine.Z + spine.W * spine.W);
            V.Near(1.0, headNorm, "единичная длина head", 1e-5);
            V.Near(1.0, spineNorm, "единичная длина spine", 1e-5);

            ClipChoice sprint = ClipSelector.BodyPick(Vec3.Forward * 6.0f, 0.0, 0.0, true, "");
            Assert.Equal("sprint", sprint.Clip);
            Assert.True(sprint.Rate > 0.8 && sprint.Rate <= 1.3);
        }
    }
}
