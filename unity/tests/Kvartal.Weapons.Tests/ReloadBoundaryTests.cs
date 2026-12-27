using Xunit;

namespace Kvartal.Weapons.Tests
{
    public class ReloadBoundaryTests
    {
        [Fact]
        public void Partial_reserve_reload_preserves_rounds_and_blocks_shots()
        {
            var ammo = new AmmoMagazine(4) { Mag = 3, Reserve = 1 };
            int totalBeforeShot = ammo.Mag + ammo.Reserve;

            Assert.True(ammo.Take());
            int totalAfterShot = ammo.Mag + ammo.Reserve;
            Assert.Equal(totalBeforeShot - 1, totalAfterShot);

            ammo.Start(1.0);
            Assert.False(ammo.Step(0.5));
            Assert.True(ammo.Reloading);
            Assert.Equal((2, 1), (ammo.Mag, ammo.Reserve));

            Assert.False(ammo.Take());
            Assert.Equal((2, 1), (ammo.Mag, ammo.Reserve));

            Assert.True(ammo.Step(0.5));
            Assert.False(ammo.Reloading);
            Assert.Equal((3, 0), (ammo.Mag, ammo.Reserve));
            Assert.Equal(totalAfterShot, ammo.Mag + ammo.Reserve);
        }

        [Fact]
        public void Cancelled_reload_preserves_rounds_and_next_reload_starts_fresh()
        {
            var ammo = new AmmoMagazine(4) { Mag = 2, Reserve = 4 };
            ammo.Start(1.0);
            Assert.False(ammo.Step(0.75));

            ammo.Cancel();
            Assert.False(ammo.Reloading);
            Assert.True(ammo.CanReload);
            Assert.Equal((2, 4), (ammo.Mag, ammo.Reserve));
            Assert.False(ammo.Step(1.0));
            Assert.Equal((2, 4), (ammo.Mag, ammo.Reserve));

            ammo.Start(1.0);
            Assert.False(ammo.Step(0.25));
            Assert.True(ammo.Reloading);
            Assert.Equal((2, 4), (ammo.Mag, ammo.Reserve));
            Assert.True(ammo.Step(0.75));
            Assert.False(ammo.Reloading);
            Assert.Equal((4, 2), (ammo.Mag, ammo.Reserve));
        }

        [Fact]
        public void Large_and_split_steps_complete_once_with_the_same_round_counts()
        {
            var singleStep = new AmmoMagazine(4) { Mag = 2, Reserve = 6 };
            var splitSteps = new AmmoMagazine(4) { Mag = 2, Reserve = 6 };
            singleStep.Start(1.0);
            splitSteps.Start(1.0);

            Assert.True(singleStep.Step(1.25));
            Assert.False(splitSteps.Step(0.5));
            Assert.True(splitSteps.Reloading);
            Assert.Equal((2, 6), (splitSteps.Mag, splitSteps.Reserve));
            Assert.True(splitSteps.Step(0.75));

            Assert.False(singleStep.Reloading);
            Assert.False(splitSteps.Reloading);
            Assert.Equal((4, 4), (singleStep.Mag, singleStep.Reserve));
            Assert.Equal((4, 4), (splitSteps.Mag, splitSteps.Reserve));

            // Leave room for an extra transfer if the completed reload runs again.
            Assert.True(singleStep.Take());
            Assert.True(splitSteps.Take());
            Assert.False(singleStep.Step(1.0));
            Assert.False(splitSteps.Step(1.0));
            Assert.Equal((3, 4), (singleStep.Mag, singleStep.Reserve));
            Assert.Equal((3, 4), (splitSteps.Mag, splitSteps.Reserve));
        }
    }
}
