using System.Collections.Generic;
using Kvartal.Contracts;
using Xunit;

namespace Kvartal.Crowd.Tests
{
    public class ImpactAlertTests
    {
        static readonly Vec3 BoundaryImpact = new Vec3(1.05f, 2f, 0.75f);
        static readonly Vec3 BaseVelocity = new Vec3(2f, -3f, 6f);

        [Theory]
        [InlineData(1f)]
        [InlineData(10f)]
        public void HearImpactLooksBackAQuarterMeterAndReportsTheRoom(float velocityScale)
        {
            var (sim, world, alerts) = Build();

            sim.HearImpact(BoundaryImpact, BaseVelocity * velocityScale);

            Vec3 lookup = Assert.Single(world.Lookups);
            // The base velocity has length 7. The offset crosses the wall at x = 1.
            V.Near(1.05 - 2.0 / 28, lookup.X, "lookup x", 1e-6);
            V.Near(2.00 + 3.0 / 28, lookup.Y, "lookup y", 1e-6);
            V.Near(0.75 - 6.0 / 28, lookup.Z, "lookup z", 1e-6);
            Assert.Equal(("101", 2), Assert.Single(alerts));
        }

        [Fact]
        public void HearImpactReportsOneAlertEventPerRoom()
        {
            var (sim, _, alerts) = Build();

            sim.HearImpact(BoundaryImpact, BaseVelocity);
            Assert.Equal(("101", 2), Assert.Single(alerts));

            sim.HearImpact(new Vec3(1.05f, 2f, 0.5f), BaseVelocity);
            Assert.Single(alerts);

            sim.HearImpact(new Vec3(2.05f, 2f, 0.75f), BaseVelocity);
            Assert.Equal(new[] { ("101", 2), ("102", 1) }, alerts);
        }

        [Fact]
        public void HearImpactReportsNoAlertEventWhenLookupIsOutsideAllRooms()
        {
            var (sim, world, alerts) = Build();

            sim.HearImpact(new Vec3(0.02f, 2f, 0.75f), BaseVelocity);

            Assert.True(Assert.Single(world.Lookups).X < 0f);
            Assert.Empty(alerts);
            Assert.Empty(sim.Wave.Alerted);
        }

        static (CrowdSim Sim, FakeWorld World, List<(string Room, int Count)> Alerts) Build()
        {
            var rooms = new Dictionary<string, RectXZ>
            {
                ["101"] = new RectXZ(0f, 0f, 1f, 1f),
                ["102"] = new RectXZ(1f, 0f, 1f, 1f),
            };
            var floors = new Dictionary<string, double>();
            // Give the remaining scheduler rooms synthetic one-meter bays.
            foreach (string code in AudienceData.DoorCodes)
            {
                rooms.TryAdd(code, new RectXZ(rooms.Count, 0f, 1f, 1f));
                floors.Add(code, 0.0);
            }

            var plans = new[]
            {
                new GuestPlan { N = 1, Room = "101" },
                new GuestPlan { N = 2, Room = "102" },
                new GuestPlan { N = 3, Room = "101" },
            };
            var world = new FakeWorld(rooms);
            var sim = new CrowdSim(plans, rooms, floors, world);
            var alerts = new List<(string Room, int Count)>();
            sim.RoomAlerted += (room, count) => alerts.Add((room, count));
            return (sim, world, alerts);
        }

        sealed class FakeWorld : ICrowdWorld
        {
            readonly Dictionary<string, RectXZ> _rooms;
            public readonly List<Vec3> Lookups = new List<Vec3>();

            public FakeWorld(Dictionary<string, RectXZ> rooms)
            {
                _rooms = rooms;
            }

            public string RoomAt(Vec3 point)
            {
                Lookups.Add(point);
                foreach (var (code, room) in _rooms)
                {
                    if (point.X >= room.X && point.X < room.EndX &&
                        point.Z >= room.Z && point.Z < room.EndZ)
                        return code + " test room";
                }
                return string.Empty;
            }
        }
    }
}
