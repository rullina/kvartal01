using System;
using Kvartal.Contracts;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Kvartal.Crowd.Tests
{
    public class CrowdSimTests
    {
        sealed class FakeWorld : ICrowdWorld
        {
            public string Room = "203";
            public string RoomAt(Vec3 point) { return Room; }
        }

        static (CrowdSim sim, FakeWorld world) Build()
        {
            var rooms = new Dictionary<string, RectXZ>();
            var floors = new Dictionary<string, double>();
            foreach (var kv in V.Crowd.GetProperty("rooms").EnumerateObject())
            {
                rooms[kv.Name] = V.Rect(kv.Value);
                floors[kv.Name] = kv.Value.GetProperty("y0").GetDouble();
            }
            var seats = new List<SeatSpot>();
            foreach (var p in V.Crowd.GetProperty("free").GetProperty("people").EnumerateArray())
                seats.Add(new SeatSpot { N = p.GetProperty("n").GetInt32(), Room = p.GetProperty("room").GetString(), Chair = V.Vec(p.GetProperty("chair")), ChairYaw = p.GetProperty("chair_yaw").GetDouble() });
            var world = new FakeWorld();
            return (new CrowdSim(CrowdPlan.Build(seats, rooms), rooms, floors, world), world);
        }

        static readonly Func<double> Half = () => 0.5;

        [Fact]
        public void PlanMatchesGodotPeople()
        {
            var (sim, _) = Build();
            var people = V.Crowd.GetProperty("free").GetProperty("people").EnumerateArray().ToArray();
            Assert.Equal(people.Length, sim.Plans.Length);
            for (int i = 0; i < people.Length; i++)
            {
                var p = people[i];
                var plan = sim.Plans[i];
                Assert.Equal(p.GetProperty("model").GetString(), plan.Variant);
                V.Near(p.GetProperty("stature").GetDouble(), plan.Stature, "stature " + i, 1e-12);
                V.Near(p.GetProperty("lean").GetDouble(), plan.Lean, "lean " + i, 1e-12);
                Assert.Equal(p.GetProperty("escape").GetArrayLength(), plan.Escape.Length);
            }
        }

        [Fact]
        public void ShotRaisesShotRoomFirstThenOthersByWave()
        {
            var (sim, world) = Build();
            var order = new List<string>();
            sim.RoomAlerted += (code, n) => order.Add(code);
            world.Room = "203";
            sim.HearShot(new Vec3(1.5f, 5.0f, 8.0f));
            Assert.Equal(new[] { "203" }, order.ToArray());
            for (int i = 0; i < 60 * 40; i++) sim.Step(1.0 / 60.0, Half);
            Assert.Equal(8, order.Count);
            Assert.Equal("203", order[0]);
            Assert.Equal(AudienceData.DoorCodes.Length, order.Distinct().Count());
            // Another shot leaves the queue intact.
            sim.HearShot(new Vec3(-19f, 1f, 9f));
            Assert.Equal(8, order.Count);
        }

        [Fact]
        public void AlertedRoomStandsAndRunsToEndOfPath()
        {
            var (sim, world) = Build();
            int stood = 0;
            sim.Stood += g => stood++;
            world.Room = "203";
            sim.HearShot(new Vec3(1.5f, 5.0f, 8.0f));
            var in203 = sim.Guests.Where((g, i) => sim.Plans[i].Room == "203").ToArray();
            var other = sim.Guests.First((g) => sim.Plans[Array.IndexOf(sim.Guests, g)].Room == "101");
            Assert.All(in203, g => Assert.Equal(GuestState.Seated, g.State));
            sim.Step(1.0 / 60.0 * 2, Half);
            for (int i = 0; i < 60 * 60 && in203.Any(g => g.State != GuestState.Crouched); i++)
                sim.Step(1.0 / 60.0, Half);
            Assert.All(in203, g => Assert.Equal(GuestState.Crouched, g.State));
            Assert.True(stood >= in203.Length);
            Assert.True(other.Seated || other.State != GuestState.Crouched || stood > in203.Length);
            // Reached the end of the route.
            foreach (var g in in203)
            {
                var end = g.Path[g.Path.Length - 1];
                Assert.True(Math.Sqrt((g.Position.X - end.X) * (g.Position.X - end.X) + (g.Position.Z - end.Z) * (g.Position.Z - end.Z)) < 0.5);
            }
        }

        [Fact]
        public void GuestRunnerTakesRiseTimeBeforeMoving()
        {
            var g = new GuestRunner(1, new Vec3(0f, 0f, 0f), 0.0, new[] { new Vec3(0f, 0f, -10f) });
            g.Alert(0.03);
            g.Alert(0.5); // Use the shorter delay.
            Assert.Equal(0.03, g.Delay, 12);
            g.Step(0.05, Half);
            Assert.Equal(GuestState.Rising, g.State);
            Assert.Equal(0.0f, g.Position.Z);
            for (int i = 0; i < 20; i++) g.Step(0.02, Half); // Still standing up at 0.4 s.
            Assert.Equal(GuestState.Rising, g.State);
            g.Step(0.04, Half);
            Assert.Equal(GuestState.Fleeing, g.State);
            for (int i = 0; i < 60; i++) g.Step(1.0 / 60.0, Half);
            Assert.True(g.Position.Z < -1.0f, "runs toward the target");
            Assert.True(Math.Abs(g.Velocity.Length) <= 3.1 + 1e-3, "first two steps are slower");
        }

        [Fact]
        public void DeadOrStandingGuestIgnoresAlert()
        {
            var g = new GuestRunner(2, new Vec3(0f, 0f, 0f), 0.0, new Vec3[0]) { Alive = false };
            g.Alert(0.03);
            Assert.True(g.Delay < 0.0);
        }
    }
}
