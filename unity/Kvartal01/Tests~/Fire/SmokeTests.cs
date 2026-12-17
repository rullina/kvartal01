using System.Collections.Generic;
using System.Numerics;

namespace Kvartal.School.Fire.Tests
{
    public static class SmokeTests
    {
        private static FireRoom Room(string name, float x, float z, float w, float d, double y0 = 4.0, double y1 = 7.8) =>
            new FireRoom { Name = name, Rect = new Rect2(x, z, w, d), Y0 = y0, Y1 = y1, Floor = 1 };

        private static SmokeOpening Door(string a, string b, double aperture) =>
            new SmokeOpening { A = a, B = b, Top = 4.0 + 2.3, Height = 2.3, Width = 1.2, Aperture = () => aperture };

        public static void Run(TestContext t)
        {
            // Дым накапливается только от горящих ячеек и не выше предела комнаты.
            var rooms = new[] { Room("203", 0, 0, 4, 3), Room("Коридор", 4, 0, 20, 3) };
            var sim = new FireSim(rooms, new[] { Door("203", "Коридор", 1.0) });
            t.Check(sim.Smoke.Depth.Count == 0, "smoke: none without fire");
            for (int i = 0; i < 6; i++)
                sim.Grid.Heat(sim.AddCell(new Vector3(1 + i * 0.4f, 4.6f, 1.5f), FireKind.Fuel, "203"), 1000);
            for (int i = 0; i < 20; i++) sim.Step();
            t.Check(sim.Smoke.Depth.ContainsKey("203") && sim.Smoke.Depth["203"] > 0.0, "smoke: layer forms in burning room");
            t.Check(sim.Smoke.Depth["203"] <= SmokeModel.Cap(rooms[0]) + 1e-9, "smoke: layer below cap");
            t.Near(SmokeModel.Cap(rooms[0]), 3.8 - 0.9, 1e-9, "smoke: cap leaves the clear zone");
            t.Check(sim.Smoke.Density("203") == 0.0 || sim.Smoke.Density("203") <= 1.15, "smoke: density bounded");

            // Через открытый проём дым уходит в коридор; через закрытый нет.
            var open = Flow(1.0);
            var shut = Flow(0.0);
            t.Check(open.TryGetValue("Коридор", out double cor) && cor > 0.0, "smoke: open door lets smoke through");
            t.Check(!shut.ContainsKey("Коридор") || shut["Коридор"] == 0.0, "smoke: shut door keeps smoke in");
            t.Near(SmokeOpening.LeafAperture(0.0, false), 0.0, 1e-12, "smoke: leaf aperture closed");
            t.Near(SmokeOpening.LeafAperture(-3.0, false), 1.0, 1e-12, "smoke: leaf aperture clamps to 90 deg");
            t.Near(SmokeOpening.LeafAperture(0.1, true), 1.0, 1e-12, "smoke: knocked leaf is fully open");

            // Закон сохранения объёма при обмене, пока ничего не упёрлось в предел.
            var a = Room("A", 0, 0, 5, 5);
            var b = Room("B", 5, 0, 5, 5);
            var rm = new Dictionary<string, FireRoom> { { "A", a }, { "B", b } };
            var flow = new SmokeFlow(rm, new[] { new SmokeOpening { A = "A", B = "B", Top = 6.3, Height = 2.3, Width = 1.2 } });
            var smoke = new Dictionary<string, double> { { "A", 2.0 } };
            double before = 2.0 * a.Rect.Area;
            flow.Exchange(smoke);
            double after = smoke["A"] * a.Rect.Area + smoke["B"] * b.Rect.Area;
            t.Near(after, before, 1e-9, "smoke: exchange conserves volume");
            t.Check(smoke["A"] < 2.0 && smoke["B"] > 0.0, "smoke: flows from deeper layer to shallower");

            // Сквозняк от разбитого окна тянет дым быстрее.
            var calm = new SmokeModel(rooms, new SmokeOpening[0]);
            var windy = new SmokeModel(rooms, new SmokeOpening[0]);
            calm.Depth["203"] = 1.5;
            windy.Depth["203"] = 1.5;
            var grid = new FireGrid();
            var drafts = new Dictionary<string, Vector3> { { "203", new Vector3(0, 0, 1.3f) } };
            for (int i = 0; i < 20; i++)
            {
                calm.Update(grid, null);
                windy.Update(grid, drafts);
            }
            t.Check(windy.Depth["203"] < calm.Depth["203"], "smoke: window draft clears faster");
            // Без источника слой угасает до нуля и удаляется.
            for (int i = 0; i < 2000; i++) calm.Update(grid, null);
            t.Check(!calm.Depth.ContainsKey("203"), "smoke: layer fades away");
        }

        private static Dictionary<string, double> Flow(double aperture)
        {
            var rooms = new[] { Room("203", 0, 0, 8, 7), Room("Коридор", 8, 0, 20, 3) };
            var model = new SmokeModel(rooms, new[] { Door("203", "Коридор", aperture) });
            model.Depth["203"] = 2.0;
            var grid = new FireGrid();
            for (int i = 0; i < 25; i++) model.Update(grid, null);
            return model.Depth;
        }
    }
}
