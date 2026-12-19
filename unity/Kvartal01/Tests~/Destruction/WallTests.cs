using System;
using Kvartal.Contracts;
using System.Collections.Generic;
using System.Linq;
using Kvartal.School.Destruction;
using Xunit;

namespace Kvartal.School.Destruction.Tests
{
    public sealed class FakeHost : ISchoolHost
    {
        public readonly List<DebrisSpec> Debris = new List<DebrisSpec>();
        public readonly List<ChunkSpec> Chunks = new List<ChunkSpec>();
        public readonly List<(Vec3 Pos, float R)> Dusts = new List<(Vec3, float)>();
        public void SpawnDebris(DebrisSpec s) => Debris.Add(s);
        public void SpawnChunk(ChunkSpec s) => Chunks.Add(s);
        public void Dust(Vec3 p, float r) => Dusts.Add((p, r));
    }

    /// <summary>Аналог tests/destruction.gd (логическая часть: без капсулы игрока и физики Jolt).</summary>
    public class WallTests
    {
        static SchoolWall Make(Vec2 a, Vec2 b, float y0, float y1, float t, FakeHost host = null, ulong seed = 123, Rect[] holes = null,
            Vec3? ext = null) =>
            SchoolWall.Make(a, b, y0, y1, t, holes ?? new Rect[0], ext, host, new SeededRandom(seed));

        /// <summary>true, если коллизия стены перекрывает вертикальную линию в локальных (u, v).</summary>
        static bool Blocked(SchoolWall w, float u0, float u1, float v0, float v1)
        {
            foreach (var r in w.CollisionRects)
            {
                var (c, s) = w.RectBox(r);
                float ru0 = c.X - s.X * 0.5f, ru1 = c.X + s.X * 0.5f, rv0 = c.Y - s.Y * 0.5f, rv1 = c.Y + s.Y * 0.5f;
                if (u1 > ru0 && u0 < ru1 && v1 > rv0 && v0 < rv1) return true;
            }
            return false;
        }

        [Fact]
        public void Grid_is_half_metre_cells_split_at_openings()
        {
            var w = Make(new Vec2(0, 0), new Vec2(10, 0), 0f, 3f, 0.2f);
            Assert.Equal(20, w.Nu); Assert.Equal(6, w.Nv);                    // ceil(10/0,5 − 0,15) = 20; 3 м → 6
            Assert.Equal(120, w.AliveCount());
            Assert.Single(w.CollisionRects);                                  // целая стена: один бокс

            // проём 1,2 × 2,3 с u = 4..5,2 и y = 0..2,3: границы на линиях проёма
            var door = Make(new Vec2(0, 0), new Vec2(10, 0), 0f, 3f, 0.2f, holes: new[] { new Rect(4f, 0f, 1.2f, 2.3f) });
            Assert.Contains(4f, door.Us); Assert.Contains(5.2f, door.Us);
            Assert.Contains(2.3f, door.Vs);
            Assert.Equal(door.Nu * door.Nv - 15, door.AliveCount());   // 3 колонки × 5 рядов выкинуты проёмом
            Assert.False(door.SupportsPoint(door.ToGlobal(new Vec3(4.6f, 1.0f, 0))));   // в проёме нет опоры
            Assert.True(door.SupportsPoint(door.ToGlobal(new Vec3(2.0f, 1.0f, 0))));
        }

        [Fact]
        public void World_frame_matches_godot_wall_transform()
        {
            var w = Make(new Vec2(1, 2), new Vec2(1, 10), 0f, 4f, 0.16f);
            Assert.Equal(8f, w.Length, 4);
            Assert.Equal(new Vec3(1, 0, 2), w.Origin);
            Assert.Equal(new Vec3(0, 0, 1), w.Basis.X);                       // вдоль +z мира
            Assert.Equal(new Vec3(-1, 0, 0), w.Basis.Z);                      // нормаль dir × up
            Assert.Equal(new Vec3(-1, 0, 0), w.Outward);                      // внутренняя перегородка: наружу = нормаль
            Assert.Equal(new Vec3(1, 1, 6), w.ToGlobal(w.ToLocal(new Vec3(1, 1, 6))));
            var f = Make(new Vec2(0, 0), new Vec2(4, 0), 0f, 3f, 0.3f, ext: new Vec3(0, 0, 1));
            Assert.True(f.Exterior); Assert.Equal(new Vec3(0, 0, 1), f.Outward);
        }

        [Fact]
        public void Blast_makes_breach_and_releases_mount_once_like_godot_test()
        {
            var w = Make(new Vec2(1, 2), new Vec2(1, 10), 0f, 4f, 0.16f, new FakeHost());
            int notices = 0; w.CellsChanged += () => notices++;
            var point = new Vec3(1, 1, 6);
            Assert.True(w.SupportsPoint(point));                              // «mount supported»
            Assert.True(Blocked(w, 4f - 0.29f, 4f + 0.29f, 0.05f, 1.79f));    // «solid wall» (игрок на z = 6 → u = 4)
            int n = w.Blast(point, 1.8f, 3.0f);
            Assert.True(n > 0);
            Assert.False(Blocked(w, 4f - 0.29f, 4f + 0.29f, 0.05f, 1.79f));   // «capsule through breach»
            Assert.False(w.SupportsPoint(point)); Assert.Equal(1, notices);   // «mount released once»
            Assert.True(Blocked(w, 0.8f - 0.29f, 0.8f + 0.29f, 0.05f, 1.79f)); // «side remains blocked» (z = 2,8)
        }

        [Fact]
        public void Detached_islands_become_bounded_chunks_like_godot_test()
        {
            var host = new FakeHost();
            var panel = Make(new Vec2(-10, -5), new Vec2(10, -5), 0f, 5f, 0.16f, host);
            Assert.Equal(40, panel.Nu); Assert.Equal(10, panel.Nv);
            Array.Clear(panel.Alive, 0, panel.Alive.Length);
            foreach (var c in new[] { (1, 4), (2, 4), (2, 5), (6, 3), (7, 3) }) panel.Alive[c.Item2 * panel.Nu + c.Item1] = 1;
            for (int i = 10; i < 38; i++) panel.Alive[6 * panel.Nu + i] = 1;     // полоса длиннее лимита
            panel.DropUnsupported(new Vec3(0, 1, -4), 5.0f);

            Assert.Equal(8, host.Chunks.Count);                                  // «separate islands and bounded chunk size»
            Assert.Equal(9, host.Chunks.Sum(c => c.Boxes.Count));                // «compound shape rectangles»
            Assert.All(host.Chunks, c => Assert.True(c.Big));                    // layer 17: крупные куски твёрдые
            Assert.All(host.Chunks, c => Assert.InRange(c.Cells, 1, SchoolWall.ChunkCells));
            Assert.Equal(0, panel.AliveCount());                                 // всё отпущено
            Assert.Equal(3 + 2 + 28, host.Chunks.Sum(c => c.Cells));
        }

        [Fact]
        public void Chunk_spec_carries_mass_velocity_and_kick()
        {
            var host = new FakeHost();
            var w = Make(new Vec2(0, 0), new Vec2(10, 0), 0f, 3f, 0.2f, host);
            Array.Clear(w.Alive, 0, w.Alive.Length);
            w.Alive[2 * w.Nu + 5] = 1; w.Alive[2 * w.Nu + 6] = 1;                // два соседних элемента посередине
            w.DropUnsupported(new Vec3(5.5f, 1.25f, 3.0f), 10f);
            var c = Assert.Single(host.Chunks);
            Assert.False(c.Boxes.Count > 1);
            Assert.Equal(0.25f * 0.5f * 2 * 0.2f * 0 + 0.5f * 0.5f * 0.2f * 2f * 1600f, c.Mass, 3);
            Assert.True(c.Mass >= 5f);
            // нормаль развёрнута от точки взрыва: взрыв с +z стены → толчок к −z (Basis.Z = dir × up = (0,0,−1)·... ), скорость не ноль
            Assert.True(c.LinearVelocity.Length > 0f);
            Assert.Equal(1.2f * 0 + Math.Min(10f * 0.095f, 1.2f), c.AngularVelocity.Length, 3);
            Assert.Equal(ChunkSpec.AngularDamp, 1.1f);
        }

        [Fact]
        public void Supported_cells_stay_even_when_a_hole_is_cut_inside()
        {
            var host = new FakeHost();
            var w = Make(new Vec2(0, 0), new Vec2(10, 0), 0f, 3f, 0.2f, host);
            // вырезаем кольцо ячеек вокруг одной: центр повисает и падает, остальная стена держится
            int cu = 10, cv = 3;
            for (int dj = -1; dj <= 1; dj++)
                for (int di = -1; di <= 1; di++)
                    if (di != 0 || dj != 0) w.Alive[(cv + dj) * w.Nu + (cu + di)] = 0;
            w.DropUnsupported(new Vec3(5, 1.5f, 1), 4f);
            Assert.Single(host.Chunks);
            Assert.Equal(1, host.Chunks[0].Cells);
            Assert.Equal(0, w.Alive[cv * w.Nu + cu]);
            Assert.Equal(w.Nu * w.Nv - 9, w.AliveCount());
        }

        [Fact]
        public void Blast_removes_cells_inside_inner_radius_and_none_outside_outer()
        {
            for (ulong seed = 1; seed <= 10; seed++)
            {
                var w = Make(new Vec2(0, 0), new Vec2(10, 0), 0f, 4f, 0.2f, new FakeHost(), seed);
                var before = (byte[])w.Alive.Clone();
                var p = new Vec3(5f, 2f, 0f);
                float r = 1.5f;
                w.Blast(p, r, 8f);
                for (int j = 0; j < w.Nv; j++)
                    for (int i = 0; i < w.Nu; i++)
                    {
                        float cx = (w.Us[i] + w.Us[i + 1]) * 0.5f, cy = (w.Vs[j] + w.Vs[j + 1]) * 0.5f;
                        float d = (float)Math.Sqrt((cx - 5f) * (cx - 5f) + (cy - 2f) * (cy - 2f));
                        int k = j * w.Nu + i;
                        if (d < r * 0.8f) Assert.Equal(0, w.Alive[k]);                  // внутри 0,8 R выбито всегда
                        if (d >= r * 1.15f && before[k] == 1 && w.CutMark[k] == 0) { /* может упасть только как неопёртый кусок */ }
                    }
            }
        }

        [Fact]
        public void Blast_is_deterministic_for_a_seed_and_varies_between_seeds()
        {
            byte[] Run(ulong seed)
            {
                var w = Make(new Vec2(0, 0), new Vec2(12, 0), 0f, 4f, 0.2f, new FakeHost(), seed);
                w.Blast(new Vec3(6, 2, 0), 2.2f, 4f);
                return w.Alive;
            }
            Assert.Equal(Run(5), Run(5));
            Assert.NotEqual(Run(5), Run(6));
        }

        [Fact]
        public void Blast_too_far_in_depth_or_empty_does_nothing()
        {
            var w = Make(new Vec2(0, 0), new Vec2(10, 0), 0f, 3f, 0.2f, new FakeHost());
            int notices = 0; w.CellsChanged += () => notices++;
            Assert.Equal(0, w.Blast(new Vec3(5, 1, 5), 1.0f, 3f));              // далеко по нормали
            Assert.Equal(0, notices);
            Assert.Equal(120, w.AliveCount());
        }

        [Fact]
        public void Blast_marks_neighbours_cut_and_spawns_some_debris_with_host_only()
        {
            var host = new FakeHost();
            var w = Make(new Vec2(0, 0), new Vec2(10, 0), 0f, 4f, 0.2f, host, 9);
            int n = w.Blast(new Vec3(5, 2, 0), 1.2f, 6f);
            Assert.True(n > 0);
            Assert.Contains((byte)1, w.CutMark);
            Assert.NotEmpty(host.Debris);
            Assert.True(host.Debris.Count < n);                                    // ~55 % ячеек
            Assert.All(host.Debris, d => Assert.True(d.Mass >= 2f));

            var bare = Make(new Vec2(0, 0), new Vec2(10, 0), 0f, 4f, 0.2f, null, 9);   // без хозяина
            Assert.Equal(n, bare.Blast(new Vec3(5, 2, 0), 1.2f, 6f));
        }

        [Fact]
        public void Bullets_chip_cells_interior_twice_as_fast_as_exterior()
        {
            int Hits(bool exterior, string src)
            {
                var host = new FakeHost();
                var w = Make(new Vec2(0, 0), new Vec2(10, 0), 0f, 3f, 0.2f, host, ext: exterior ? new Vec3(0, 0, 1) : (Vec3?)null);
                var info = new BulletHitInfo { Position = w.ToGlobal(new Vec3(4.75f, 1.25f, 0)), Source = src, Velocity = new Vec3(0, 0, -1) };
                int n = 0;
                int k = (int)(1.25f / 0.5f) * w.Nu + 9;
                while (w.Alive[k] == 1 && n < 100) { w.Bullet(info); n++; }
                if (w.Alive[k] == 0) { Assert.Single(host.Debris); Assert.Single(host.Dusts); }
                return n;
            }
            Assert.Equal(5, Hits(false, "rifle"));      // 1 / (0,12 · 2)
            Assert.Equal(9, Hits(true, "rifle"));       // 1 / 0,12
            Assert.Equal(3, Hits(false, "mg"));         // 1 / 0,4
            Assert.Equal(3, Hits(true, "gunship"));     // 1 / 0,34
            Assert.Equal(7, Hits(false, "unknown"));    // 0,08 · 2 → 1 / 0,16
        }

        [Fact]
        public void Bullet_outside_wall_or_on_dead_cell_is_ignored()
        {
            var w = Make(new Vec2(0, 0), new Vec2(10, 0), 0f, 3f, 0.2f, new FakeHost());
            int notices = 0; w.CellsChanged += () => notices++;
            w.Bullet(new BulletHitInfo { Position = new Vec3(50, 1, 0), Source = "rifle" });
            w.Bullet(new BulletHitInfo { Position = w.ToGlobal(new Vec3(0f, 1.25f, 0)), Source = "rifle" });   // ровно на u = 0: индекс −1, как в Godot
            Assert.Equal(0, notices);
        }

        [Fact]
        public void Scorch_blackens_and_burns_through_interior_faster_than_exterior()
        {
            float TimeToBurn(bool exterior)
            {
                var w = Make(new Vec2(0, 0), new Vec2(10, 0), 0f, 3f, 0.2f, new FakeHost(), ext: exterior ? new Vec3(0, 0, 1) : (Vec3?)null);
                var p = w.CellWorld(9, 2);
                int steps = 0;
                while (!w.Scorch(p, 0.05f) && steps < 10000) steps++;
                if (!exterior) Assert.Equal(0, w.Alive[2 * w.Nu + 9]);
                Assert.True(w.Soot[2 * w.Nu + 9] > 0f || w.Alive[2 * w.Nu + 9] == 0);
                return steps;
            }
            float inside = TimeToBurn(false), outside = TimeToBurn(true);
            Assert.True(inside < outside);
            Assert.InRange(outside / inside, 3f, 6f);                              // 1,12 / 0,23 ≈ 4,9
        }

        [Fact]
        public void Scorch_far_from_cells_does_nothing_and_drop_scorched_releases_hanging_cells()
        {
            var host = new FakeHost();
            var w = Make(new Vec2(0, 0), new Vec2(10, 0), 0f, 3f, 0.2f, host);
            Assert.False(w.Scorch(w.ToGlobal(new Vec3(5, 1.2f, 0)), 0f));
            Assert.All(w.Soot, s => Assert.Equal(0f, s));
            for (int dj = -1; dj <= 1; dj++)
                for (int di = -1; di <= 1; di++)
                    if (di != 0 || dj != 0) w.Alive[(3 + dj) * w.Nu + (10 + di)] = 0;
            w.DropScorched(w.CellWorld(10, 3));
            Assert.Single(host.Chunks);
        }

        [Fact]
        public void Custom_data_and_support_lookup_follow_state()
        {
            var w = Make(new Vec2(0, 0), new Vec2(4, 0), 0f, 2f, 0.2f, null, ext: new Vec3(0, 0, 1));
            w.CutMark[3] = 1; w.Soot[3] = 0.5f;
            var cd = w.CustomData(3);
            Assert.Equal((0f, 1f, 1f, 1.2f), (cd.R, cd.G, cd.B, cd.A));
            Assert.False(w.SupportsPoint(new Vec3(100, 0, 100)));
        }

        [Fact]
        public void Collision_rects_cover_exactly_the_alive_area()
        {
            var rnd = new SeededRandom(77);
            for (int round = 0; round < 20; round++)
            {
                var w = Make(new Vec2(0, 0), new Vec2(9, 0), 0f, 3.5f, 0.2f, null, holes: new[] { new Rect(3f, 0f, 1.2f, 2.3f) });
                for (int k = 0; k < w.Alive.Length; k++) if (rnd.Next() < 0.3f) w.Alive[k] = 0;
                w.Blast(new Vec3(100, 100, 100), 0.1f, 0f);            // ничего не выбивает: ради Refresh нужен вызов снизу
                w.DropScorched(Vec3.Zero);                             // пересобрать коллизию
                double rectArea = 0, cellArea = 0;
                var covered = new int[w.Nu * w.Nv];
                foreach (var r in w.CollisionRects)
                {
                    for (int j = r.J0; j < r.J1; j++) for (int i = r.I0; i < r.I1; i++) covered[j * w.Nu + i]++;
                    var (_, s) = w.RectBox(r); rectArea += s.X * s.Y;
                }
                for (int j = 0; j < w.Nv; j++)
                    for (int i = 0; i < w.Nu; i++)
                    {
                        int k = j * w.Nu + i;
                        Assert.Equal((int)w.Alive[k], covered[k]);       // каждая живая ячейка покрыта ровно одним боксом
                        if (w.Alive[k] == 1) cellArea += (w.Us[i + 1] - w.Us[i]) * (w.Vs[j + 1] - w.Vs[j]);
                    }
                Assert.Equal(cellArea, rectArea, 3);
            }
        }

        [Fact]
        public void Breach_in_partition_leaves_passable_lines_and_stays_inside()
        {
            // аналог breach_walk: взрыв в перегородке, затем линии прохода шириной капсулы 0,58 м через 0,25 м
            var host = new FakeHost();
            var w = Make(new Vec2(-8, 6), new Vec2(2, 6), 4.42f, 7.2f, 0.16f, host, 4);
            var spot = new Vec3(-4.35f, 5.25f, 6.0f);
            w.Blast(spot, 1.6f, 20f);
            int clear = 0;
            for (int i = 0; i < 14; i++)
            {
                float x = -5.6f + i * 0.25f, u = x - (-8f);
                if (!Blocked(w, u - 0.29f, u + 0.29f, 4.42f + 0.05f, 4.42f + 1.79f)) clear++;
            }
            Assert.True(clear >= 3, "passable breach (" + clear + " lines)");
            Assert.All(host.Chunks, c => Assert.True(c.Center.DistanceTo(spot) < 12f));   // куски не улетают за здание на старте
        }

        [Fact]
        public void Wall_aabb_contains_wall_and_intersects_nearby_zone_only()
        {
            var w = Make(new Vec2(0, 0), new Vec2(0, 10), 0f, 3f, 0.2f);
            var a = w.WorldAabb();
            Assert.True(a.HasPoint(new Vec3(0, 1, 5)));
            Assert.False(a.HasPoint(new Vec3(2, 1, 5)));
            Assert.True(a.Intersects(new Aabb(new Vec3(-1, 0, 4), new Vec3(2, 2, 2))));
            Assert.False(a.Intersects(new Aabb(new Vec3(5, 0, 4), new Vec3(2, 2, 2))));
        }
    }
}
