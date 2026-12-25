using System;
using System.Numerics;
using Kvartal.Contracts;

namespace Kvartal.School.Fire.Tests
{
    public static class ContractTests
    {
        sealed class DummyFlammable : IFlammable
        {
            public double LastAmount;
            public bool ApplyFire(double amount)
            {
                LastAmount = amount;
                return amount >= 10.0;
            }
        }

        public static void Run(TestContext t)
        {
            // 1. Round-trip conversion between System.Numerics.Vector3 and Kvartal.Contracts.Vec3.
            var orig = new Vector3(1.5f, 4.35f, -6.2f);
            Vec3 c = Geo.ToContract(orig);
            Vector3 back = Geo.FromContract(c);
            t.Check(orig == back, "Geo.ToContract/FromContract round-trip");

            // 2. FireSim implements IBlastable.
            var room = new FireRoom { Name = "203", Rect = new Rect2(-5f, -5f, 10f, 10f), Y0 = 4.35, Y1 = 7.35, Floor = 1 };
            var sim = new FireSim(new[] { room }, Array.Empty<SmokeOpening>());
            FireCell cell = sim.AddCell(new Vector3(0f, 4.35f, 0f), FireKind.Wood, "203");
            IBlastable blastable = sim;
            blastable.ApplyBlast(new Vec3(0.2f, 4.35f, 0f), 1.5);
            sim.Step();
            t.Check(sim.Grid.Warm.Contains(cell) || sim.Grid.Burning.Contains(cell), "FireSim.ApplyBlast heats nearby cell");

            // 3. FireExposure.PlayerDamageInfo returns DamageInfo with DamageKind.Fire.
            DamageInfo info = FireExposure<object>.PlayerDamageInfo(0.8, new Vec3(1f, 4.35f, 2f));
            t.Check(info.Kind == DamageKind.Fire, "PlayerDamageInfo uses DamageKind.Fire");
            t.Check(info.Source == "fire", "PlayerDamageInfo source is fire");
            t.Check(info.HasOrigin, "PlayerDamageInfo preserves finite origin");
            t.Near(info.Amount, FireExposure<object>.PlayerDamage(0.8), 1e-9, "PlayerDamageInfo matches PlayerDamage");

            // 4. FireExposure.ApplyActorFire works with IFlammable.
            var actor = new DummyFlammable();
            bool killed = FireExposure<object>.ApplyActorFire(actor, 1.0);
            t.Near(actor.LastAmount, FireExposure<object>.ActorDamage(1.0), 1e-9, "ApplyActorFire forwards ActorDamage");
            t.Check(killed == (actor.LastAmount >= 10.0), "ApplyActorFire returns IFlammable result");
        }
    }
}
