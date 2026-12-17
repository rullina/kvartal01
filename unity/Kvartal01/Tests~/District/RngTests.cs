using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Kvartal.World.District.Tests
{
    /// <summary>
    /// Случайные числа района: арифметика генератора, порядок этапов, расход чисел на каждый дом. Эталон (JSON)
    /// записал настоящий district.gd в Godot: состояние rnd() после каждого этапа и после выбора цвета каждого дома.
    /// </summary>
    public class RngTests
    {
        static uint Mark(string stage) => Repo.Golden.GetProperty("rng_marks").GetProperty(stage).GetUInt32();

        [Fact]
        public void Lcg_matches_godot_arithmetic()
        {
            var rng = Repo.Golden.GetProperty("rng");
            Assert.Equal("lcg32", rng.GetProperty("kind").GetString());
            Assert.Equal(DistrictRng.DefaultSeed, rng.GetProperty("seed").GetUInt32());
            Assert.Equal((long)DistrictRng.Multiplier, rng.GetProperty("mul").GetInt64());
            Assert.Equal((long)DistrictRng.Increment, rng.GetProperty("add").GetInt64());
            var r = new DistrictRng();
            var states = rng.GetProperty("first_states").EnumerateArray().ToArray();
            var values = rng.GetProperty("first_values").EnumerateArray().ToArray();
            Assert.Equal(16, states.Length);
            for (int i = 0; i < 16; i++)
            {
                double v = r.Next();
                Assert.Equal(states[i].GetUInt32(), r.State);
                Assert.Equal(values[i].GetDouble(), v, 12);
                Assert.InRange(v, 0.0, 1.0);
            }
            Assert.Equal(16, r.Draws);
        }

        [Fact]
        public void Lcg_does_not_overflow_near_the_top_of_the_range()
        {
            // 0xffffffff * 1664525 + 1013904223 не помещается в 32 бита: должно отсекаться маской, как в GDScript.
            uint next = DistrictRng.Advance(0xffffffffu, 1);
            Assert.Equal((uint)((0xffffffffUL * 1664525UL + 1013904223UL) & 0xffffffffUL), next);
        }

        [Fact]
        public void Pick_and_range_use_exactly_one_step()
        {
            var a = new DistrictRng();
            var b = new DistrictRng();
            double v = b.Next();
            Assert.Equal((int)Math.Floor(v * 9), a.PickIndex(9));
            Assert.Equal(b.State, a.State);
            double w = b.Next();
            Assert.Equal(-3.0 + 5.0 * w, new DistrictRng(a.State).RangeF(-3.0, 2.0), 12);
            Assert.Throws<ArgumentOutOfRangeException>(() => a.PickIndex(0));
        }

        [Fact]
        public void Stages_are_in_the_same_order_and_start_with_the_seed()
        {
            var keys = Repo.Golden.GetProperty("rng_marks").EnumerateObject().Select(p => p.Name).ToArray();
            Assert.Equal(DistrictStages.Order, keys);
            Assert.Equal(DistrictRng.DefaultSeed, Mark("start"));
        }

        [Fact]
        public void Only_known_stages_consume_random_numbers()
        {
            // Какие этапы района тратят rnd(), сейчас: окна школы, участок Б, двор, дома, столбы, машины, деревья.
            // Новый вызов rnd() в другом этапе (или пропажа старого) сдвинет всё, что строится после него.
            var consuming = new List<string>();
            uint prev = Mark("start");
            foreach (var s in DistrictStages.Order.Skip(1))
            {
                uint m = Mark(s);
                if (m != prev) consuming.Add(s);
                prev = m;
            }
            Assert.Equal(new[] { "school", "block_b", "yard", "houses", "poles", "cars", "trees" }, consuming);
        }

        static HouseBlock[] Blocks => DistrictBlocksData.All;

        [Fact]
        public void Houses_replay_gives_the_same_colors_and_states_as_godot()
        {
            var rng = new DistrictRng(Mark(DistrictStages.BeforeHouses));
            var plan = HousePlanner.PlanAll(rng, Blocks);
            var gold = Repo.Golden.GetProperty("houses").EnumerateArray().ToArray();
            Assert.Equal(132, gold.Length);
            for (int i = 0; i < plan.Length; i++)
            {
                var g = gold[i];
                Assert.Equal(i, g.GetProperty("i").GetInt32());
                Assert.True(Rgb8.Parse(g.GetProperty("wall").GetString()).Equals(plan[i].Wall), "дом " + i + ": цвет стены");
                Assert.True(Rgb8.Parse(g.GetProperty("roof").GetString()).Equals(plan[i].Roof), "дом " + i + ": цвет крыши");
                Assert.Equal(g.GetProperty("state").GetUInt32(), plan[i].StateAfterSeed);
                Assert.Equal(g.GetProperty("seed").GetDouble(), plan[i].Seed, 9);
            }
            Assert.Equal(Mark(DistrictStages.AfterHouses), rng.State);
        }

        [Fact]
        public void Houses_consume_exactly_the_expected_number_of_draws()
        {
            uint start = Mark(DistrictStages.BeforeHouses);
            var rng = new DistrictRng(start);
            HousePlanner.PlanAll(rng, Blocks);
            long expected = Blocks.Sum(b => (long)HousePlanner.ExpectedDraws(b));
            Assert.Equal(expected, rng.Draws);
            // Независимая проверка: столько шагов арифметики от входного состояния дают выходное состояние Godot.
            Assert.Equal(Mark(DistrictStages.AfterHouses), DistrictRng.Advance(start, expected));
        }

        [Fact]
        public void Paint_changes_colors_but_not_the_random_sequence()
        {
            var painted = new DistrictRng(Mark(DistrictStages.BeforeHouses));
            var plain = new DistrictRng(Mark(DistrictStages.BeforeHouses));
            var a = HousePlanner.PlanAll(painted, Blocks, colorsMatch: true);
            var b = HousePlanner.PlanAll(plain, Blocks, colorsMatch: false);
            Assert.Equal(painted.State, plain.State);
            Assert.Equal(painted.Draws, plain.Draws);
            for (int i = 0; i < a.Length; i++)
            {
                Assert.Equal(a[i].Seed, b[i].Seed);
                Assert.Equal(a[i].StateAfterSeed, b[i].StateAfterSeed);
                Assert.True(Rgb8.Parse(Blocks[i].Wall).Equals(a[i].Wall));
            }
            Assert.Contains(Enumerable.Range(0, a.Length), i => !a[i].Wall.Equals(b[i].Wall));
        }

        [Fact]
        public void Empty_roof_and_panel_houses_keep_the_generated_roof()
        {
            var blocks = new[]
            {
                new HouseBlock(0, 0, 10, 10, 0, 1, "#112233", ""),         // низкий, крыша пустая: своя
                new HouseBlock(0, 0, 10, 10, 0, 1, "#112233", "#445566"),  // низкий, крыша задана
                new HouseBlock(0, 0, 10, 10, 0, 5, "#112233", "#445566"),  // панельный: крыша не красится
            };
            var p = HousePlanner.PlanAll(new DistrictRng(), blocks);
            var raw = HousePlanner.PlanAll(new DistrictRng(), blocks, colorsMatch: false);
            Assert.True(p[0].Roof.Equals(raw[0].Roof));
            Assert.True(p[1].Roof.Equals(new Rgb8(0x44, 0x55, 0x66)));
            Assert.True(p[2].Roof.Equals(raw[2].Roof));
            Assert.True(p[2].Wall.Equals(new Rgb8(0x11, 0x22, 0x33)));
            Assert.Equal(WallKind.Panel, p[2].Material);
        }

        [Fact]
        public void Balcony_count_and_draws_follow_house_geometry()
        {
            Assert.Equal(1, HousePlanner.BalconyColumns(0.5));
            Assert.Equal(1, HousePlanner.BalconyColumns(3.8));
            Assert.Equal(2, HousePlanner.BalconyColumns(7.0));
            Assert.Equal(3, HousePlanner.BalconyColumns(9.9));
            Assert.Equal(3, HousePlanner.ExpectedDraws(new HouseBlock(0, 0, 20, 8, 0, 1, "", "")));
            // Панельный 7 м, 5 этажей: 2 колонки, из них чётная одна; 2 стороны × 1 × 4 этажа = 8 балконов + 4.
            var b = new HouseBlock(0, 0, 7, 8, 0, 5, "", "");
            Assert.Equal(12, HousePlanner.ExpectedDraws(b));
            var rng = new DistrictRng();
            var st = HousePlanner.Plan(rng, b, 0, false);
            Assert.Equal(8, st.BalconyRails.Length);
            Assert.Equal(12, rng.Draws);
        }

        [Fact]
        public void Changing_the_order_of_houses_changes_the_result()
        {
            // Если порядок BLOCKS изменится, цвета и конечное состояние сдвинутся: тест фиксирует эту чувствительность.
            var swapped = (HouseBlock[])Blocks.Clone();
            int a = Array.FindIndex(Blocks, b => b.Panel);
            int c = Array.FindIndex(Blocks, a + 1, b => !b.Panel);
            (swapped[a], swapped[c]) = (swapped[c], swapped[a]);
            var r1 = new DistrictRng(Mark(DistrictStages.BeforeHouses));
            var r2 = new DistrictRng(Mark(DistrictStages.BeforeHouses));
            var p1 = HousePlanner.PlanAll(r1, Blocks);
            var p2 = HousePlanner.PlanAll(r2, swapped);
            // Всего вызовов поровну, поэтому конец ряда тот же; сдвигается середина.
            Assert.Equal(r1.State, r2.State);
            Assert.Equal(r1.Draws, r2.Draws);
            Assert.NotEqual(p1[a].StateAfterSeed, p2[a].StateAfterSeed);
            Assert.False(p1[a].Wall.Equals(p2[a].Wall) && p1[c].Wall.Equals(p2[c].Wall));
        }

        [Fact]
        public void Replay_is_deterministic()
        {
            var x = HousePlanner.PlanAll(new DistrictRng(Mark("yard")), Blocks);
            var y = HousePlanner.PlanAll(new DistrictRng(Mark("yard")), Blocks);
            for (int i = 0; i < x.Length; i++)
            {
                Assert.True(x[i].Wall.Equals(y[i].Wall) && x[i].Roof.Equals(y[i].Roof));
                Assert.Equal(x[i].Seed, y[i].Seed);
                Assert.Equal(x[i].BalconyRails.Length, y[i].BalconyRails.Length);
            }
        }

        [Fact]
        public void Brick_is_chosen_by_seed_below_30_for_low_houses_only()
        {
            var plan = HousePlanner.PlanAll(new DistrictRng(Mark("yard")), Blocks);
            for (int i = 0; i < plan.Length; i++)
            {
                WallKind want = Blocks[i].Panel ? WallKind.Panel : (plan[i].Seed < 30.0 ? WallKind.Brick : WallKind.Facade);
                Assert.Equal(want, plan[i].Material);
            }
            Assert.Contains(plan, p => p.Material == WallKind.Brick);
            Assert.Contains(plan, p => p.Material == WallKind.Facade);
        }
    }
}
