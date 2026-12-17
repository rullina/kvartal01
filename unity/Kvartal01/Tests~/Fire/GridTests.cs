using System.Numerics;

namespace Kvartal.School.Fire.Tests
{
    /// <summary>Порт tests/fire_sim.gd один в один.</summary>
    public static class GridTests
    {
        public static void Run(TestContext t)
        {
            var coverings = new FireGrid();
            var wood = coverings.Add(Vector3.Zero, FireKind.Wood);
            var lino = coverings.Add(new Vector3(10, 0, 0), FireKind.Lino);
            var parquet = coverings.Add(new Vector3(20, 0, 0), FireKind.Parquet);
            t.Check(wood.Material.Rate == 1.0 && wood.Material.Capacity == 16.0 && wood.Material.Ignition == 285.0, "furniture parameters unchanged");
            t.Check(lino.IsCovering && parquet.IsCovering && !wood.IsCovering, "separate floor materials");
            t.Check(lino.Intensity < wood.Intensity && parquet.Intensity < wood.Intensity, "low covering intensity");
            foreach (var cell in new[] { wood, lino, parquet }) coverings.Heat(cell, 1000);
            coverings.Tick();
            for (int i = 0; i < 85; i++) coverings.Tick();
            t.Check(wood.Fuel == 0 && lino.Fuel > 0 && parquet.Fuel > 0, "covering lasts longer than wood");

            var ceiling = new FireGrid();
            var board = ceiling.Add(new Vector3(0, 3.8f, 0), FireKind.Ceiling);
            t.Check(board.IsCeiling && !board.IsCovering, "ceiling finish is its own kind");
            ceiling.Heat(board, 1000);
            ceiling.Tick();
            int burnSteps = 0;
            while (board.Fuel > 0.0 && burnSteps < 400)
            {
                ceiling.Tick();
                burnSteps++;
            }
            double burnSeconds = (burnSteps + 1) * FireGrid.Step;
            t.Check(burnSeconds >= 8.0 && burnSeconds <= 12.0, "ceiling section burns 8-12 s (" + burnSeconds.ToString("0.0") + ")");
            ceiling.Heat(board, 5000);
            for (int i = 0; i < 10; i++) ceiling.Tick();
            t.Check(!ceiling.Burning.Contains(board) && board.Fuel == 0.0, "burnt-out ceiling never reignites");

            var overhead = new FireGrid();
            for (int i = 0; i < 40; i++) overhead.Heat(overhead.Add(new Vector3(i * 4, 1, 0), FireKind.Wood), 500);
            for (int i = 0; i < 40; i++) overhead.Heat(overhead.Add(new Vector3(i * 4, 3.8f, 9), FireKind.Ceiling), 500);
            overhead.Tick();
            int ceilings = 0;
            foreach (var cell in overhead.Burning) ceilings += cell.IsCeiling ? 1 : 0;
            t.Check(ceilings == FireGrid.MaxCeiling && overhead.Burning.Count - ceilings == FireGrid.MaxBurning,
                "ceiling has its own fire cap and does not crowd out furniture");

            var grid = new FireGrid();
            var origin = grid.Add(Vector3.Zero, FireKind.Fuel);
            origin.Draft = Vector3.UnitX;
            var up = grid.Add(Vector3.UnitY, FireKind.Wood);
            var down = grid.Add(-Vector3.UnitY, FireKind.Wood);
            var left = grid.Add(-Vector3.UnitX, FireKind.Wood);
            var right = grid.Add(Vector3.UnitX, FireKind.Wood);
            var far = grid.Add(Vector3.UnitX * 1.7f, FireKind.Wood);
            var behind = grid.Add(Vector3.UnitZ, FireKind.Wood);
            var stone = grid.Add(-Vector3.UnitZ, FireKind.Stone);
            grid.Heat(stone, 10000.0);
            grid.Heat(origin, 300.0);
            grid.Advance(0.1, () => grid.Tick());
            t.Check(grid.Burning.IsEmpty, "fixed step");
            grid.Advance(0.1, () => grid.Tick());
            t.Check(grid.Burning.Count == 1 && up.Temperature == FireGrid.Ambient, "no same-tick cascade");
            for (int i = 0; i < 10; i++) grid.Tick((a, b) => b != behind);
            t.Check(up.Temperature > down.Temperature && right.Temperature > left.Temperature, "buoyancy and draft");
            t.Check(right.Temperature > far.Temperature && behind.Temperature == FireGrid.Ambient, "falloff and barrier");
            t.Check(grid.Burning.Contains(up) && !grid.Burning.Contains(down), "neighbour ignites above first");
            t.Check(!grid.Burning.Contains(stone), "inert");
            grid.Move(behind, new Vector3(-12, 1, 4));
            t.Check(!grid.Nearby(Vector3.Zero).Contains(behind) && grid.Nearby(behind.Pos).Contains(behind), "move");
            grid.Remove(up);
            t.Check(!grid.Burning.Contains(up) && !grid.Nearby(up.Pos).Contains(up), "remove");
            for (int i = 0; i < 600; i++) grid.Tick();
            grid.Heat(origin, 2000);
            grid.Tick();
            t.Check(origin.Fuel == 0 && grid.Burning.IsEmpty && grid.Warm.IsEmpty, "burnout and cooling");
            for (int i = 0; i < 500; i++) grid.Heat(grid.Add(new Vector3(i * 4, 30, 0), FireKind.Cloth), 500);
            t.Check(grid.Warm.Count == FireGrid.MaxWarm, "warm cap");
            grid.Advance(10.0, () => grid.Tick());
            t.Check(grid.Burning.Count == FireGrid.MaxBurning && grid.Burning.First.Fraction > 0.9, "fire cap and backlog");
        }
    }
}
