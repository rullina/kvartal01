using System;
using System.Linq;
using System.Text.Json;
using Kvartal.Core.Ballistics;
using Xunit;
using Kvartal.Contracts;

namespace Kvartal.Core.Tests
{
    public class DamageVectorTests
    {
        [Fact]
        public void Actor_hp_zones_and_kills_match_godot()
        {
            foreach (JsonElement a in Vectors.Root.GetProperty("actors").EnumerateArray())
            {
                string kind = a.GetProperty("kind").GetString();
                var h = new ActorHealth(kind);
                Assert.Equal(Vectors.D(a.GetProperty("hp_start")), h.Hp);
                foreach (JsonElement s in a.GetProperty("steps").EnumerateArray())
                {
                    string zone = s.GetProperty("zone").GetString();
                    Assert.Equal(s.GetProperty("alive_before").GetBoolean(), h.Alive);
                    var info = new BulletHitInfo { Damage = Vectors.D(s.GetProperty("damage")), Source = "rifle" };
                    bool ret = h.ApplyBullet(zone, info);
                    string at = $"{kind}/{zone}/{info.Damage}";
                    Assert.True(ret == s.GetProperty("returns").GetBoolean(), at);
                    Assert.True(Math.Abs(h.Hp - Vectors.D(s.GetProperty("hp"))) < 1e-4, $"{at}: hp {h.Hp}");
                    Assert.Equal(s.GetProperty("zone_out").GetString(), info.Zone);
                    Assert.Equal(s.GetProperty("alive_after").GetBoolean(), h.Alive);
                    JsonElement tgt = s.GetProperty("is_target"), killed = s.GetProperty("killed");
                    Assert.Equal(tgt.ValueKind == JsonValueKind.True, info.IsTarget);
                    Assert.Equal(killed.ValueKind == JsonValueKind.True, info.Killed);
                }
            }
        }

        [Fact]
        public void Player_bullets_blasts_and_downing_match_godot()
        {
            JsonElement p = Vectors.Root.GetProperty("player");
            Assert.Equal(PlayerHealth.MaxHp, Vectors.D(p.GetProperty("max_hp")));
            Assert.Equal(PlayerHealth.CrouchDrop, Vectors.D(p.GetProperty("crouch_drop")));

            var player = new PlayerHealth { Shake = true, Position = new Vec3(0, 0, -300) };
            int downed = 0, damaged = 0;
            player.Downed += () => downed++;
            player.Damaged += _ => damaged++;
            foreach (JsonElement c in p.GetProperty("bullets").EnumerateArray())
            {
                player.Crouch = Vectors.D(c.GetProperty("crouch"));
                player.Prone = Vectors.D(c.GetProperty("prone"));
                Assert.True(Math.Abs(player.Hp - Vectors.D(c.GetProperty("hp_before"))) < 1e-4);
                var info = new BulletHitInfo
                {
                    Position = new Vec3(0, (float)Vectors.D(c.GetProperty("y")), -300), Normal = new Vec3(0, 0, 1),
                    Velocity = new Vec3(3, -1, -80), Damage = Vectors.D(c.GetProperty("damage")), Source = c.GetProperty("source").GetString(),
                };
                string at = $"{info.Source} y={info.Position.Y} crouch={player.Crouch} prone={player.Prone}";
                Assert.True(player.BulletHit(info) == c.GetProperty("returns").GetBoolean(), at);
                Assert.True(Math.Abs(player.Hp - Vectors.D(c.GetProperty("hp"))) < 1e-4, $"{at}: hp {player.Hp}");
                Assert.True(player.HitDirection.DistanceTo(Vectors.V(c.GetProperty("hit_direction"))) < 1e-4, at);
                Assert.Equal(c.GetProperty("downed").GetBoolean(), player.IsDowned);
                Assert.True(Math.Abs(player.HurtKick - Vectors.D(c.GetProperty("hurt_kick"))) < 1e-5, $"{at}: kick {player.HurtKick}");
            }
            Assert.Equal(1, downed);

            foreach (JsonElement b in p.GetProperty("blasts").EnumerateArray())
            {
                var q = new PlayerHealth { Shake = true, Position = new Vec3(0, 0, -250) };
                Vec3 pos = Vectors.V(b.GetProperty("pos")) + new Vec3(0, 0, -250);
                q.ApplyBlast(pos, Vectors.D(b.GetProperty("power")));
                string at = $"blast {b.GetProperty("pos")} power {b.GetProperty("power")}";
                Assert.True(Math.Abs(q.Hp - Vectors.D(b.GetProperty("hp"))) < 1e-4, $"{at}: hp {q.Hp}");
                Assert.True(q.HitDirection.DistanceTo(Vectors.V(b.GetProperty("hit_direction"))) < 1e-4, at);
                Assert.True(Math.Abs(q.HurtKick - Vectors.D(b.GetProperty("hurt_kick"))) < 1e-5, $"{at}: kick {q.HurtKick}");
            }

            var inv = new PlayerHealth { Invulnerable = true, Position = new Vec3(0, 0, 0) };
            inv.Damage(50, new Vec3(1, 0, 0));
            Assert.Equal(Vectors.D(p.GetProperty("invulnerable_hp")), inv.Hp);
        }
    }
}
