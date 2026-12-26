using System.Collections.Generic;
using System.Numerics;

namespace Kvartal.School.Fire.Tests
{
    public static class DamageTests
    {
        public static void Run(TestContext t)
        {
            var wood = new FireGrid().Add(Vector3.Zero, FireKind.Wood);
            t.Near(FireDamage.Loss(wood), 0.0, 1e-12, "damage: whole wood has no loss");
            t.Near(FireDamage.ScorchPerStep(wood), 1.0 * 0.2 / 16.0, 1e-12, "damage: scorch per step");
            wood.Fuel = 4.0;
            t.Near(FireDamage.Loss(wood), 0.75, 1e-12, "damage: loss follows fuel");
            t.Near(FireDamage.FloorMarkAlpha(0.0), 0.0, 1e-12, "damage: no mark on whole floor");
            t.Near(FireDamage.FloorMarkAlpha(0.75), 1.0, 1e-12, "damage: full mark at 0.75");

            // Miniature school with a second-floor classroom, door and adjacent corridor.
            double f2 = 4.43, c1 = 4.0;
            var classroom = new FireRoom { Name = "203", Rect = new Rect2(0, 0, 12, 14), Y0 = f2, Y1 = 7.9, Floor = 1 };
            var corridor = new FireRoom { Name = "Corridor on floor 2", Rect = new Rect2(12, 0, 20, 3), Y0 = f2, Y1 = 7.9, Floor = 2 };
            var info = new FireSchoolInfo
            {
                F2 = f2,
                C1 = c1,
                FindRoom = name => name.StartsWith("203") ? classroom : (name.StartsWith("Corridor") ? corridor : null),
                Doors = new List<Vector3> { new Vector3(12, (float)f2, 2f) },
            };
            var floor = new FireFloor();
            floor.Track(new Rect2(-1, -1, 31, 10), "slab", true);
            floor.Track(new Rect2(0, 0, 12, 14), "cover", false);
            var damage = new FireDamage(info, floor);
            var grid = new FireGrid();

            // Protect the tile by the wall but leave the middle tile on the side opposite the door exposed.
            var edge = grid.Add(new Vector3(0.6f, (float)f2 + 0.07f, 7f), FireKind.Parquet);
            edge.Room = "203";
            var inner = grid.Add(new Vector3(6.5f, (float)f2 + 0.07f, 2.5f), FireKind.Parquet);
            inner.Room = "203";
            var edgeTile = new Rect2(0, 6.375f, 1.25f, 1.25f);
            var innerTile = new Rect2(5.875f, 1.875f, 1.25f, 1.25f);
            t.Check(damage.Protected(edge, edgeTile), "damage: perimeter tile is protected");
            var lane = grid.Add(new Vector3(6.5f, (float)f2 + 0.07f, 7f), FireKind.Parquet);
            lane.Room = "203";
            t.Check(damage.Protected(lane, new Rect2(5.875f, 6.375f, 1.25f, 1.25f)), "damage: mid-room lane is protected");
            var corridorTile = grid.Add(new Vector3(20, (float)f2 + 0.07f, 1.5f), FireKind.Parquet);
            corridorTile.Room = "Corridor on floor 2";
            t.Check(damage.Protected(corridorTile, new Rect2(19, 0.9f, 1.25f, 1.25f)), "damage: corridor is protected");

            bool innerProtected = damage.Protected(inner, innerTile);
            // Slab must collapse between 29 s and 29 s + one step, inclusive.
            double firstHole = -1.0;
            var tile = innerProtected ? edgeTile : innerTile;
            var cell = innerProtected ? edge : inner;
            if (!innerProtected)
            {
                bool Collapse(Rect2 cut, string room) => floor.Collapse(cut, room, null, (p, r) => "part");
                for (int i = 1; i <= 200; i++)
                {
                    if (damage.UpdateSlab(cell, tile, Collapse)) { firstHole = i * FireGrid.Step; break; }
                }
                t.Check(firstHole >= 28.9 && firstHole <= 29.3, "damage: slab holds 29 s of heat (" + firstHole + ")");
                t.Check(floor.Holes == 1 && floor.RoomHoles.ContainsKey("203"), "damage: one hole per room");
                t.Check(cell.Fuel == 0.0, "damage: fallen tile is spent");
                bool second = damage.UpdateSlab(cell, tile, Collapse);
                t.Check(!second, "damage: no second hole in the same room");
                bool coverSplit = false;
                foreach (var p in floor.Pieces) coverSplit |= (p.Handle as string) == "part";
                t.Check(coverSplit && floor.Pieces.Count > 2, "damage: pieces around the hole remain");
                double area = 0.0;
                foreach (var p in floor.Pieces) if (p.HasShape) area += p.Rect.Area;
                t.Near(area, 31 * 10 - FireDamage.HoleSize * FireDamage.HoleSize, 1e-3, "damage: hole removes exactly its area from slab");
            }
            else
            {
                t.Check(false, "damage: test tile should be unprotected");
            }

            // Budget forbids collapse outside support or next to another collapse.
            var floor2 = new FireFloor();
            floor2.Track(new Rect2(0, 0, 10, 10), null, true);
            t.Check(floor2.Collapse(new Rect2(1, 1, 0.8f, 0.8f), "A", null, null), "floor: first hole accepted");
            t.Check(!floor2.Collapse(new Rect2(1.2f, 1.2f, 0.8f, 0.8f), "B", null, null), "floor: neighbouring hole refused");
            t.Check(!floor2.Collapse(new Rect2(5, 5, 0.8f, 0.8f), "A", null, null), "floor: second hole in a room refused");
            t.Check(!floor2.Collapse(new Rect2(30, 30, 0.8f, 0.8f), "C", null, null), "floor: no support, no hole");
        }
    }
}
