using System;
using Kvartal.Contracts;
using System.Collections.Generic;
using System.Linq;
using Kvartal.School.Destruction;
using Xunit;

namespace Kvartal.School.Destruction.Tests
{
    public class DebrisTests
    {
        [Fact]
        public void Budget_never_exceeds_260_and_evicts_oldest_first()
        {
            var b = new DebrisBudget();
            var evicted = new List<int>();
            b.Evicted += evicted.Add;
            for (int i = 0; i < 300; i++) b.Track();
            Assert.Equal(260, b.Count);
            Assert.Equal(Enumerable.Range(1, 40), evicted);
        }

        [Fact]
        public void Slow_bodies_freeze_once_after_nine_seconds_and_fast_ones_never()
        {
            var b = new DebrisBudget();
            int slow = b.Track(), fast = b.Track(), gone = b.Track();
            var frozen = new List<int>();
            b.Frozen += frozen.Add;
            Func<int, float?> speed = id => id == slow ? 0.1f : id == fast ? 2.0f : (float?)null;
            b.Tick(8.9f, speed);
            Assert.Empty(frozen);
            b.Tick(0.2f, speed);
            Assert.Equal(new[] { slow }, frozen);
            b.Tick(30f, id => 0.0f);                    // No further speed checks.
            Assert.Equal(new[] { slow }, frozen);
            Assert.NotEqual(gone, fast);
        }

        [Fact]
        public void Forget_drops_a_removed_body()
        {
            var b = new DebrisBudget();
            int a = b.Track(); b.Track();
            b.Forget(a);
            Assert.Equal(1, b.Count);
        }

        [Fact]
        public void Debris_spec_rules()
        {
            var rnd = new SeededRandom(3);
            int mats1 = 0, n = 400;
            for (int i = 0; i < n; i++)
            {
                var d = DebrisFactory.Make(new Vec3(1, 2, 3), new Vec3(0.1f, 0.1f, 0.1f), new Vec3(0, 2, 3), 6f, true, rnd);
                Assert.True(d.Mass >= 2f);                                 // floor mass 2 kg
                Assert.Contains(d.MaterialIndex, new[] { 1, 2 });          // exterior, standard or brick
                if (d.MaterialIndex == 1) mats1++;
                Assert.InRange(d.Rotation.X, 0f, 0.6f);
                Assert.InRange(d.AngularVelocity.X, -4f, 4f);
            }
            Assert.InRange(mats1 / (float)n, 0.5f, 0.7f);                   // ~60 %
            var inner = DebrisFactory.Make(Vec3.Zero, new Vec3(1, 1, 1), Vec3.Zero, 3f, false, new SeededRandom(1));
            Assert.Equal(1600f, inner.Mass, 2);
            Assert.Contains(inner.MaterialIndex, new[] { 0, 1 });
        }

        [Fact]
        public void Stress_blast_all_walls_three_times_keeps_budget_and_destroys_cells()
        {
            // As in tests/stress.gd, blast every wall in turn and keep the body count at or below 260.
            var budget = new DebrisBudget();
            var host = new BudgetHost(budget);
            var walls = new List<SchoolWall>();
            var rnd = new SeededRandom(7);
            for (int i = 0; i < 12; i++)
                walls.Add(SchoolWall.Make(new Vec2(i * 11, 0), new Vec2(i * 11 + 10, 3 * (i % 3)), 0f, 3.5f, 0.2f, new Rect[0], null, host, rnd));
            int before = walls.Sum(w => w.AliveCount());
            for (int round = 0; round < 3; round++)
                foreach (var w in walls)
                {
                    var a = w.WorldAabb();
                    var p = a.Center + new Vec3((rnd.Next() * 2 - 1) * a.Size.X * 0.3f, (rnd.Next() - 0.5f) * a.Size.Y * 0.3f, (rnd.Next() * 2 - 1) * a.Size.Z * 0.3f);
                    w.Blast(p, 2.2f, 4f);
                    Assert.True(budget.Count <= DebrisBudget.Max);
                }
            Assert.True(walls.Sum(w => w.AliveCount()) < before);
            Assert.True(host.Spawned > 0);
            Assert.True(budget.Count <= DebrisBudget.Max);
        }

        sealed class BudgetHost : ISchoolHost
        {
            readonly DebrisBudget _b;
            public int Spawned;
            public BudgetHost(DebrisBudget b) { _b = b; }
            public void SpawnDebris(DebrisSpec s) { _b.Track(); Spawned++; }
            public void SpawnChunk(ChunkSpec s) { _b.Track(); Spawned++; }
            public void Dust(Vec3 p, float r) { }
        }
    }

    public class GlassTests
    {
        [Fact]
        public void Shatters_once_and_raises_event()
        {
            var g = new GlassPane { Inward = new Vec3(0, 0, -1), Position = new Vec3(3, 2, 4), FloorY = 0.5f };
            int events = 0; g.Shattered += _ => events++;
            var s = g.Shatter(new Vec3(5, 0, 0));
            Assert.NotNull(s); Assert.True(g.Broken);
            Assert.Equal(new Vec3(1, 0, 0), s.Direction);
            Assert.Null(g.Shatter(new Vec3(1, 0, 0)));
            Assert.Equal(1, events);
            Assert.True(g.BulletHit(Vec3.Zero, out var second));
            Assert.Null(second);
        }

        [Fact]
        public void Direction_falls_back_to_inward_then_back_of_pane()
        {
            var a = new GlassPane { Inward = new Vec3(0, 0, -1) };
            Assert.Equal(new Vec3(0, 0, -1), a.Shatter(new Vec3(0, 0.05f, 0)).Direction);
            var b = new GlassPane();
            Assert.Equal(-b.Basis.Z, b.Shatter(Vec3.Zero).Direction);
        }

        [Fact]
        public void Particle_specs_and_floor_shards_match_the_original_numbers()
        {
            var g = new GlassPane { Inward = new Vec3(0, 0, -1), Position = new Vec3(3, 2, 4), FloorY = 0.5f, Size = new Vec2(1.5f, 1.8f) };
            var s = g.Shatter(Vec3.Zero);
            Assert.Equal(new[] { 130, 90 }, s.Particles.Select(p => p.Amount));
            Assert.Equal(new[] { 2.4f, 1.8f }, s.Particles.Select(p => p.Lifetime));
            Assert.Equal(0.6f, s.Particles[0].VelMin, 3);
            Assert.Equal(18, s.DustAmount);
            Assert.Equal(34 * 3, s.FloorTriangles.Count);
            Assert.All(s.FloorTriangles, v => Assert.InRange(v.Y, 0.5f + 0.012f - 1e-3f, 0.5f + 0.012f + 1e-3f));   // on the floor
            Assert.All(s.FloorTriangles, v => Assert.InRange(v.Z, 4f - 2.2f, 4f + 0.1f));                             // up to about 2 m into the building
        }

        [Fact]
        public void Floor_shards_are_repeatable_per_window_and_skipped_without_inward()
        {
            Func<Vec3, GlassShatter> make = pos => new GlassPane { Inward = new Vec3(1, 0, 0), Position = pos, FloorY = 0 }.Shatter(Vec3.Zero);
            Assert.Equal(make(new Vec3(5, 1, 7)).FloorTriangles, make(new Vec3(5, 1, 7)).FloorTriangles);
            Assert.NotEqual(make(new Vec3(5, 1, 7)).FloorTriangles, make(new Vec3(9, 1, 2)).FloorTriangles);
            Assert.Empty(new GlassPane().Shatter(Vec3.Zero).FloorTriangles);
        }
    }

    public class BarricadeTests
    {
        [Fact]
        public void Holds_eleven_default_hits_then_falls_into_six_boards()
        {
            var d = new BarricadeDesk(new Vec3(2, 0, 3), new SeededRandom(5));
            Assert.True(d.IsCover);
            BarricadeHit last = null;
            int n = 0;
            while (!d.Broken) { last = d.BulletHit(new Vec3(2, 0.7f, 3), new Vec3(0, 0, -50)); n++; Assert.True(last.Handled); }
            Assert.Equal(11, n);                                          // 330 / 30
            Assert.True(last.Broke); Assert.Equal(40, last.Splinters);
            Assert.Equal(BarricadeDesk.BoardCount, last.Boards.Count);
            Assert.False(d.IsCover);
            Assert.All(last.Boards, b => Assert.InRange(b.Position.Y, 0.5f, 0.9f));
            Assert.All(last.Boards, b => Assert.InRange(b.LinearVelocity.Y, 1f, 3f));
            Assert.False(d.BulletHit(Vec3.Zero, Vec3.Zero).Handled);       // broken object ignores bullets
        }

        [Fact]
        public void Hit_impulse_scales_with_damage_capped_at_80()
        {
            var d = new BarricadeDesk(Vec3.Zero, new SeededRandom(1));
            var h = d.BulletHit(new Vec3(0, 1, 0), new Vec3(0, 0, -10), 200f);
            Assert.Equal(80f * 0.12f, h.Impulse.Length, 3);
            Assert.Equal(8, h.Splinters);
            var d2 = new BarricadeDesk(Vec3.Zero, new SeededRandom(1));
            var h2 = d2.BulletHit(new Vec3(0, 1, 0), new Vec3(0, 0, -10), 10f);
            Assert.Equal(1.2f, h2.Impulse.Length, 3);
            Assert.Equal(8, h2.Splinters);
            Assert.Equal(320f, d2.Hp);
        }
    }

    public class BlastFieldTests
    {
        static (SchoolWall Wall, FakeHost Host) Wall(float x)
        {
            var host = new FakeHost();
            return (SchoolWall.Make(new Vec2(x, 0), new Vec2(x, 10), 0f, 3.5f, 0.2f, new Rect[0], null, host, new SeededRandom(2)), host);
        }

        [Fact]
        public void Blast_hits_only_walls_in_the_zone_and_windows_and_props_in_range()
        {
            var near = Wall(0).Wall; var far = Wall(40).Wall;
            var win1 = new WindowRef { Position = new Vec3(0, 2, 5), Glass = new GlassPane() };
            var win2 = new WindowRef { Position = new Vec3(0, 2, 5.9f), Glass = new GlassPane() };
            var win3 = new WindowRef { Position = new Vec3(0, 2, 12), Glass = new GlassPane() };
            var propNear = new PropRef { Position = new Vec3(1.0f, 0.5f, 5), Mass = 10, Frozen = true };
            var propFar = new PropRef { Position = new Vec3(9, 0.5f, 5), Mass = 10, Frozen = true };
            var res = BlastField.Blast(new Vec3(0, 1.5f, 5), 1.4f, 10f, new[] { near, far }, new[] { win1, win2, win3 },
                new[] { propNear, propFar }, new SeededRandom(1));
            Assert.True(res.Removed > 0 && res.Dust);
            Assert.True(near.Nu * near.Nv - near.AliveCount() >= res.Removed);   // unsupported pieces may fall alongside those knocked out
            Assert.Equal(far.Nu * far.Nv, far.AliveCount());
            Assert.True(win1.Glass.Broken && win2.Glass.Broken && !win3.Glass.Broken);   // window radius = 1.4 · 3 + 1 = 5.2 m
            Assert.Single(res.Kicks);
            Assert.False(propNear.Frozen); Assert.True(propFar.Frozen);
            // Object impulse points away from the blast and upward, magnitude power · mass · 0.6 / d.
            Assert.True(res.Kicks[0].Impulse.X > 0 && res.Kicks[0].Impulse.Y < 0);   // Away from the blast. The +0.3 lift cannot offset the height difference.
            float d = propNear.Position.DistanceTo(new Vec3(0, 1.5f, 5));
            Assert.Equal(10f * 10f * 0.6f / d, res.Kicks[0].Impulse.Length, 2);
        }

        [Fact]
        public void Close_props_use_the_half_metre_distance_floor()
        {
            var p = new PropRef { Position = new Vec3(0, 0.0f, 0.1f), Mass = 5 };
            var res = BlastField.Blast(new Vec3(0, 0.3f, 0), 1f, 4f, new SchoolWall[0], new WindowRef[0], new[] { p }, new SeededRandom(1));
            Assert.Equal(4f * 5f * 0.6f / 0.5f, res.Kicks[0].Impulse.Length, 2);
        }

        [Fact]
        public void ApplyBlast_maps_power_to_radius_and_waves_break_far_windows()
        {
            var (w, host) = Wall(0);
            var win = new WindowRef { Position = new Vec3(0, 2, 5 + 8.5f), Glass = new GlassPane() };   // 8.5 m < 7 · 1 + 2 = 9
            var out1 = new WindowRef { Position = new Vec3(0, 2, 5 + 9.5f), Glass = new GlassPane() };
            var res = BlastField.ApplyBlast(new Vec3(0, 1.5f, 5), 1.0f, new[] { w }, new[] { win, out1 }, new PropRef[0], new SeededRandom(3));
            Assert.True(res.Removed > 0);
            Assert.True(win.Glass.Broken); Assert.False(out1.Glass.Broken);
            // Power 1 gives radius clamp(1.4, 0.8, 2.2) = 1.4 and force 10. Remove cells within about 1.4·1.15 vertically.
            var removedRows = Enumerable.Range(0, w.Nv).Where(j => Enumerable.Range(0, w.Nu).Any(i => w.Alive[j * w.Nu + i] == 0)).ToList();
            Assert.NotEmpty(removedRows);
            var hi = BlastField.ApplyBlast(new Vec3(0, 1.5f, 5), 5.0f, new SchoolWall[0], new WindowRef[0], new PropRef[0], new SeededRandom(3));
            Assert.Equal(0, hi.Removed);
            Assert.Equal(0.8f, Mathf.Clamp(0.1f * 1.4f, 0.8f, 2.2f));
            Assert.Equal(2.2f, Mathf.Clamp(5f * 1.4f, 0.8f, 2.2f));
        }
    }

    public class WorldBreakerTests
    {
        static OrientedBox Box(float x, float y, float z, Vec3 half, float yaw = 0f) => new OrientedBox(new Vec3(x, y, z), Basis3.RotationY(yaw), half);

        [Fact]
        public void Kind_is_found_by_name_or_by_size()
        {
            Assert.Equal("Bench", WorldBreaker.KindOf("@Bench2", Vec3.Zero));
            Assert.Equal("RoofPallet", WorldBreaker.KindOf("RoofPallet_3", Vec3.Zero));
            Assert.Equal("Bench", WorldBreaker.KindOf("@StaticBody3D@7", new Vec3(2.24f, 1.04f, 0.62f)));
            Assert.Equal("Dugout", WorldBreaker.KindOf("x", new Vec3(4.2f, 1.15f, 1.0f)));
            Assert.Equal("Blocks", WorldBreaker.KindOf("x", new Vec3(2.4f, 1.2f, 0.6f)));
            Assert.Equal("RoofCrate", WorldBreaker.KindOf("x", new Vec3(0.8f, 0.8f, 0.8f)));
            Assert.Equal("", WorldBreaker.KindOf("x", new Vec3(3f, 3f, 3f)));
            Assert.Equal(0f, WorldBreaker.Kinds["Blocks"]);
        }

        [Fact]
        public void Bullets_wear_down_light_items_and_blocks_ignore_them()
        {
            var wb = new WorldBreaker(new SeededRandom(1));
            var crate = wb.AddTarget("RoofCrate", Box(0, 0, 0, new Vec3(.4f, .4f, .4f)));
            int rifle = 0;
            BreakEvent e = null;
            while (e == null && rifle < 100) { e = wb.OnBulletTarget(crate, "rifle", new Vec3(0, 0, 1), new Vec3(0, 0, -10)); rifle++; }
            Assert.Equal(4, rifle);                                          // withstands up to 4 rifle hits
            Assert.True(crate.Broken);
            Assert.Equal("stone", e.Sound); Assert.Equal(15f, e.Mass);
            Assert.True(e.Impulse.Y > 0);
            var blocks = wb.AddTarget("Blocks", Box(5, 0, 0, new Vec3(1.2f, .6f, .3f)));
            Assert.Null(wb.OnBulletTarget(blocks, "gunship", Vec3.Zero, Vec3.Zero));
            Assert.False(blocks.Broken);
            var bench = wb.AddTarget("Bench", Box(9, 0, 0, new Vec3(1.1f, .5f, .3f)));
            int mg = 0; BreakEvent be = null;
            while (be == null && mg < 100) { be = wb.OnBulletTarget(bench, "mg", Vec3.Zero, new Vec3(1, 0, 0)); mg++; }
            Assert.Equal(24, mg);                                            // 14 / 0.6 → 24 machine gun hits
            Assert.Equal("metal", be.Sound);
        }

        [Fact]
        public void Blast_breaks_items_in_radius_and_blocks_only_inside_045_of_it()
        {
            var wb = new WorldBreaker(new SeededRandom(1));
            var bench = wb.AddTarget("Bench", Box(6, 0.5f, 0, new Vec3(1.1f, .5f, .3f)));           // r = 5·1+1,5 = 6,5
            var farBench = wb.AddTarget("Bench", Box(20, 0.5f, 0, new Vec3(1.1f, .5f, .3f)));
            var block = wb.AddTarget("Blocks", Box(0, 0.6f, 4, new Vec3(1.2f, .6f, .3f)));            // d ≈ 3,4 > 0,45 · 6,5 = 2,9
            var nearBlock = wb.AddTarget("Blocks", Box(0, 0.6f, -2.5f, new Vec3(1.2f, .6f, .3f)));    // d ≈ 1,6 < 2,9
            var (ts, fs) = wb.ApplyBlast(new Vec3(0, 0.6f, 0), 1.0f);
            Assert.True(bench.Broken); Assert.False(farBench.Broken);
            Assert.False(block.Broken); Assert.True(nearBlock.Broken);
            Assert.Empty(fs);
            var split = ts.Single(t => t.Target == nearBlock);
            Assert.Equal(4, split.BlockPieceOffsets.Count);
            Assert.Equal(150f, split.BlockPieceMass);
            Assert.Equal(new Vec3(0.6f, 0.3f, 0.3f), split.BlockPieceHalf);
            Assert.Equal(4, split.BlockPieceImpulses.Count);
            Assert.All(split.BlockPieceImpulses, i => Assert.True(i.Y > 0));
            Assert.Empty(wb.ApplyBlast(new Vec3(0, 0.6f, 0), 1.0f).Targets);   // repeating does nothing
        }

        [Fact]
        public void Fence_collects_hits_per_section_and_opens_a_gap()
        {
            var wb = new WorldBreaker(new SeededRandom(1));
            var f = wb.AddFence(Box(0, 1, 0, new Vec3(10, 1, 0.1f)));
            FenceBreakEvent ev = null;
            int n = 0;
            while (ev == null && n < 100) { ev = wb.OnBulletFence("rifle", new Vec3(0.5f, 1, 0.05f), new Vec3(0, 0, -100)); n++; }
            Assert.Equal(6, n);                                              // FENCE_HP = 6 rifle hits
            Assert.Equal(new[] { (-10f, -1.6f), (1.6f, 10f) }, ev.Pieces);
            Assert.Equal((-1.6f, 1.6f), ev.Gap);                            // section at key·3.2 = 0 with a breach extending ±1.6
            Assert.Equal(new Vec3(0, 0, -2), ev.Push);                       // velocity · 0,02
            Assert.Null(wb.OnBulletFence("rifle", new Vec3(0.5f, 1, 0.05f), Vec3.Zero));   // already broken
            // Ignore bullets missing the fence by more than 0.6 m.
            Assert.Null(wb.OnBulletFence("rifle", new Vec3(0, 1, 5), Vec3.Zero));
        }

        [Fact]
        public void Blast_gaps_merge_and_do_not_repeat_over_existing_gap()
        {
            var wb = new WorldBreaker(new SeededRandom(1));
            var f = wb.AddFence(Box(0, 1, 0, new Vec3(10, 1, 0.1f)));
            var (_, fs) = wb.ApplyBlast(new Vec3(-3, 1, 0.5f), 0.5f);      // within r = 4, lx = −3
            Assert.Single(fs);
            Assert.Equal(-3f, fs[0].Lx);
            var (_, fs2) = wb.ApplyBlast(new Vec3(-3.5f, 1, 0.5f), 0.5f);  // overlaps existing damage
            Assert.Empty(fs2);
            var (_, fs3) = wb.ApplyBlast(new Vec3(3, 1, 0.5f), 0.5f);
            Assert.Single(fs3);
            Assert.Equal(3, fs3[0].Pieces.Count);                           // three pieces between two breaches
            Assert.Equal(new Vec3(0, 2, 0), fs3[0].Push);
        }

        [Fact]
        public void Distance_to_rotated_box_uses_local_axes()
        {
            var b = Box(0, 0, 0, new Vec3(2, 1, 0.5f), (float)(Math.PI / 2));   // rotated 90° with long side along z
            Assert.Equal(0f, b.DistanceTo(new Vec3(0, 0, 1.5f)), 3);
            Assert.True(b.DistanceTo(new Vec3(1.5f, 0, 0)) > 0.9f);
            Assert.Equal(1f, b.DistanceTo(new Vec3(0, 2f, 0)), 3);
        }
    }
}
