using System.Collections.Generic;
using System.Numerics;

namespace Kvartal.Actors.Bodies.Tests
{
    public sealed class FakeDecal
    {
        public bool Alive = true;
        public int Id;
    }

    public static class GoreTests
    {
        public static void Run(TestContext t)
        {
            var removed = new List<int>();
            var wounds = new DecalLimiter<FakeDecal>(Gore.WoundMax, d => d.Alive, d => { d.Alive = false; removed.Add(d.Id); });
            for (int i = 0; i < 200; i++) wounds.Track(new FakeDecal { Id = i });
            t.Check(wounds.Count == 160 && removed.Count == 40, "gore: wounds capped at 160, oldest removed (" + wounds.Count + ")");
            t.Check(removed[0] == 0 && removed[39] == 39, "gore: oldest first");

            var pools = new DecalLimiter<FakeDecal>(Gore.PoolMax, d => d.Alive, d => d.Alive = false);
            var list = new List<FakeDecal>();
            for (int i = 0; i < 50; i++)
            {
                var d = new FakeDecal { Id = i };
                list.Add(d);
                pools.Track(d);
                if (i == 10) list[3].Alive = false; // кто-то освободил сам
            }
            int alive = 0;
            foreach (var d in list) if (d.Alive) alive++;
            t.Check(pools.Count <= 40 && alive == pools.Count, "gore: pools capped at 40 and freed ones forgotten (" + pools.Count + ")");

            t.Near(Gore.PoolGrowth(0, 1.1), 0.1, 1e-9, "gore: pool starts at 10 cm");
            t.Near(Gore.PoolGrowth(7.0, 1.1), 1.1, 1e-9, "gore: pool reaches full size after 7 s");
            t.Near(Gore.PoolGrowth(20.0, 1.1), 1.1, 1e-9, "gore: pool stops growing");
            double half = Gore.PoolGrowth(3.5, 1.1);
            t.Check(half > 0.1 + 0.5 * 1.0, "gore: cubic ease-out grows fast first (" + half + ")");

            var (bx, by, bz) = Gore.BasisUp(new Vector3(0, 2, 0));
            t.Check(by == Vector3.UnitY && System.Math.Abs(Vector3.Dot(bx, by)) < 1e-6 && System.Math.Abs(Vector3.Dot(bz, by)) < 1e-6, "gore: decal basis follows the normal");
            var (wx, wy, wz) = Gore.BasisUp(new Vector3(1, 0, 0));
            t.Check(System.Math.Abs(Vector3.Dot(wx, wy)) < 1e-6 && System.Math.Abs(wx.Length() - 1) < 1e-5, "gore: side axis switches near the right vector");
            t.Check(Gore.WoundLayer == 2 && Gore.WorldLayer == 1 && Gore.SprayAmount == 14, "gore: layers and spray constants");
        }
    }
}
