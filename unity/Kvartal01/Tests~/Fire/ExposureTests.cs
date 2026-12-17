using System.Numerics;

namespace Kvartal.School.Fire.Tests
{
    public static class ExposureTests
    {
        public static void Run(TestContext t)
        {
            var grid = new FireGrid();
            var wood = grid.Add(new Vector3(0, 1, 0), FireKind.Wood);
            grid.Heat(wood, 1000);
            grid.Tick();
            t.Check(grid.Burning.Contains(wood), "exposure: fixture burns");
            bool blocked = false;
            var exposure = new FireExposure<object>(grid, (a, b) => !blocked);
            double near = exposure.Strength(new Vector3(0, 1, 0.3f));
            double mid = exposure.Strength(new Vector3(0, 1, 1.0f));
            double far = exposure.Strength(new Vector3(0, 1, 2.0f));
            t.Check(near > mid && mid > 0.0 && far == 0.0, "exposure: strength falls with distance");
            t.Check(near <= 1.35, "exposure: strength capped");
            blocked = true;
            t.Check(exposure.Strength(new Vector3(0, 1, 0.3f)) == 0.0, "exposure: wall blocks contact");
            blocked = false;
            t.Near(FireExposure<object>.PlayerDamage(1.0), 22.0 * 0.6, 1e-9, "exposure: player damage per check");
            t.Near(FireExposure<object>.ActorDamage(1.0), 30.0 * 0.6, 1e-9, "exposure: actor damage per check");

            // Горящее тело: забывается, когда выгорело, и не загорается снова.
            var body = new object();
            var cell = exposure.AddBody(body, new Vector3(5, 1, 5), "203");
            t.Check(cell != null && exposure.Bodies.ContainsKey(body), "exposure: dead actor becomes a body");
            for (int i = 0; i < 300; i++)
            {
                grid.Tick();
                exposure.FollowBodies(a => (true, false, new Vector3(5, 1, 5), "203"));
            }
            t.Check(!exposure.Bodies.ContainsKey(body) && exposure.IsBurned(body), "exposure: body burns out once");
            t.Check(exposure.AddBody(body, new Vector3(5, 1, 5), "203") == null, "exposure: burned body never reignites");
            var alive = new object();
            exposure.AddBody(alive, new Vector3(9, 1, 9), "203");
            exposure.FollowBodies(a => (true, true, new Vector3(9, 1, 9), "203"));
            t.Check(!exposure.Bodies.ContainsKey(alive), "exposure: revived actor leaves the grid");

            // Дымная завеса: у пола ничего, у потолка плотная.
            t.Near(FireExposure<object>.VeilAlpha(1.7, 7.8, 0.5), 0.0, 1e-12, "veil: clear below layer");
            t.Near(FireExposure<object>.VeilAlpha(7.7, 7.8, 2.0), 0.74, 1e-12, "veil: full inside layer");
        }
    }
}
