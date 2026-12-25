using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Kvartal.Core.Ballistics;
using Xunit;
using Kvartal.Contracts;

namespace Kvartal.Core.Tests
{
    /// <summary>Replay each shot in tests/vectors/ballistics.json frame by frame and compare it with Godot.</summary>
    public class BallisticsVectorTests
    {
        public static IEnumerable<object[]> Ids() =>
            Vectors.Root.GetProperty("shots").EnumerateArray().Select(s => new object[] { s.GetProperty("id").GetString() });

        static JsonElement Shot(string id) =>
            Vectors.Root.GetProperty("shots").EnumerateArray().First(s => s.GetProperty("id").GetString() == id);

        [Fact]
        public void Vectors_cover_all_scenarios()
        {
            Assert.True(Vectors.Root.GetProperty("shots").GetArrayLength() >= 19);
        }

        [Theory, MemberData(nameof(Ids))]
        public void Shot_matches_godot(string id)
        {
            JsonElement j = Shot(id);
            double dt = Vectors.D(Vectors.Root.GetProperty("dt"));
            var world = new TestWorld();
            var sim = new BulletSimulator();
            int discharged = 0; string dischargedSource = null;
            BulletHitInfo hit = null; string surface = null; int hits = 0; int whizAt = -1;
            int step = 0;
            sim.Discharged += (o, s) => { discharged++; dischargedSource = s; };
            sim.HitLanded += i => { hit = i; hits++; };
            sim.SurfaceImpact += (i, s) => surface = s;
            sim.Whiz += p => whizAt = step;

            Bullet b = sim.Fire(Vectors.V(j.GetProperty("origin")), Vectors.V(j.GetProperty("velocity")),
                Vectors.D(j.GetProperty("gravity")), Vectors.D(j.GetProperty("drag")), Vectors.D(j.GetProperty("damage")),
                j.GetProperty("source").GetString(), j.GetProperty("tracer").GetBoolean());

            Assert.Equal(j.GetProperty("discharged").GetInt32(), discharged);
            Assert.Equal(j.GetProperty("source").GetString(), dischargedSource);
            Assert.Equal(j.GetProperty("from_player").GetBoolean(), b.FromPlayer);

            JsonElement path = j.GetProperty("path");
            int steps = j.GetProperty("steps").GetInt32();
            Assert.Equal(path.GetArrayLength(), steps);
            for (step = 1; step <= steps; step++)
            {
                Assert.Contains(b, sim.Shots); // bullet stays alive until the last frame
                sim.Step(dt, world);
                Vec3 expected = Vectors.V(path[step - 1]);
                Assert.True(b.Pos.DistanceTo(expected) < Vectors.Pos,
                    $"{id}: кадр {step}: ожидали {expected}, получили {b.Pos}");
            }
            Assert.DoesNotContain(b, sim.Shots);

            Assert.True(b.Pos.DistanceTo(Vectors.V(j.GetProperty("final_pos"))) < Vectors.Pos);
            Assert.True(b.Vel.DistanceTo(Vectors.V(j.GetProperty("final_vel"))) < Vectors.Tight);
            Assert.Equal(j.GetProperty("whiz_step").GetInt32(), whizAt);

            string end = j.GetProperty("end").GetString();
            if (end == "impact")
            {
                Assert.Equal(1, hits);
                JsonElement h = j.GetProperty("hit");
                Assert.True(hit.Position.DistanceTo(Vectors.V(h.GetProperty("position"))) < Vectors.Pos);
                Assert.True(hit.Normal.DistanceTo(Vectors.V(h.GetProperty("normal"))) < 1e-3);
                Assert.True(hit.Velocity.DistanceTo(Vectors.V(h.GetProperty("velocity"))) < Vectors.Tight);
                Assert.Equal(Vectors.D(h.GetProperty("damage")), hit.Damage);
                Assert.Equal(h.GetProperty("source").GetString(), hit.Source);
                Assert.Equal(h.GetProperty("collider").GetString(), ((Box)hit.Collider).Name);
            }
            else
            {
                Assert.Equal(0, hits);
                if (end == "age") Assert.True(b.Age > BulletSimulator.MaxAge);
                else Assert.True(b.Pos.Y < BulletSimulator.MinY);
            }

            // the same targets receive the same number of calls as in Godot
            var expectedCalls = new Dictionary<string, int>();
            foreach (var p in j.GetProperty("target_calls").EnumerateObject()) expectedCalls[p.Name] = p.Value.GetInt32();
            var actualCalls = world.Boxes.Where(x => x.HasTarget && x.Calls > 0).ToDictionary(x => x.Name, x => x.Calls);
            Assert.Equal(expectedCalls.OrderBy(k => k.Key), actualCalls.OrderBy(k => k.Key));

            // target declined the hit, so request a hole, sparks and a surface sound
            if (end == "impact")
            {
                var box = (Box)hit.Collider;
                bool handled = box.HasTarget && box.Handled;
                Assert.Equal(!handled, surface != null);
            }
        }

        [Fact]
        public void Surface_by_collider_matches_godot_rules()
        {
            var sim = new BulletSimulator();
            Assert.Equal("stone", BulletSimulator.SurfaceOf(new Box()));
            Assert.Equal("stone", BulletSimulator.SurfaceOf(null));
            Assert.Equal("wood", BulletSimulator.SurfaceOf(new Box { SurfaceMeta = "wood" }));
            Assert.Equal("metal", BulletSimulator.SurfaceOf(new Box { IsVehicle = true }));
            // check metadata before vehicle status to preserve elif precedence
            Assert.Equal("glass", BulletSimulator.SurfaceOf(new Box { SurfaceMeta = "glass", IsVehicle = true }));
        }
    }
}
