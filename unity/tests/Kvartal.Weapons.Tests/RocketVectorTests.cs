using System;
using System.Linq;
using System.Text.Json;
using Kvartal.Core.Ballistics;
using Xunit;
using Kvartal.Contracts;

namespace Kvartal.Weapons.Tests
{
    /// <summary>Стена из tests/weapons_vectors.gd: ящик 40×40×1 в (0, 0, −150); у промаха мира нет.</summary>
    sealed class WallWorld : IRocketWorld
    {
        public bool HasWall;
        public bool Raycast(Vec3 from, Vec3 to, out RocketHit hit)
        {
            hit = default;
            if (!HasWall) return false;
            // грани z = −149.5 (передняя) и −150.5; ракета летит к −Z
            const float z = -149.5f;
            if (from.Z > z && to.Z <= z)
            {
                float t = (from.Z - z) / (from.Z - to.Z);
                Vec3 p = from + (to - from) * t;
                if (Math.Abs(p.X) <= 20 && Math.Abs(p.Y) <= 20) { hit = new RocketHit(p, "wall"); return true; }
            }
            return false;
        }
    }

    public class RocketVectorTests
    {
        [Fact]
        public void Rockets_match_godot_paths_and_explosions()
        {
            foreach (JsonElement r in Vectors.Root.GetProperty("rpg").GetProperty("rockets").EnumerateArray())
            {
                string id = r.GetProperty("id").GetString();
                var rocket = new Rocket(Vectors.V(r.GetProperty("origin")), Vectors.V(r.GetProperty("velocity")));
                var world = new WallWorld { HasWall = id == "wall" };
                Vec3? boom = null; object hitObj = null;
                rocket.Detonated += (p, power, o) => { boom = p; hitObj = o; Assert.Equal(1.0, power); };
                JsonElement path = r.GetProperty("path");
                // в Godot запись идёт после ожидания кадра: path[k] — положение после k+1 шагов; взрывной шаг не пишется
                int steps = 0;
                while (true)
                {
                    RocketOutcome outcome = rocket.Step(1.0 / 60.0, world);
                    steps++;
                    if (outcome == RocketOutcome.Detonated) break;
                    Assert.True(steps - 1 < path.GetArrayLength(), $"{id}: лишний шаг {steps}");
                    Assert.True(rocket.Position.DistanceTo(Vectors.V(path[steps - 1])) < 1e-3, $"{id}: шаг {steps}: {rocket.Position}");
                    Assert.True(steps < 1000);
                }
                Assert.Equal(path.GetArrayLength(), steps - 1);
                Assert.NotNull(boom);
                Assert.True(boom.Value.DistanceTo(Vectors.V(r.GetProperty("explosion"))) < 1e-3, $"{id}: взрыв {boom}");
                Assert.Equal(id == "wall" ? "wall" : null, hitObj);
            }
        }
    }
}
