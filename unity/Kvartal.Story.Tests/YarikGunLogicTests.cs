using Kvartal.Story.Yarik;
using Xunit;

namespace Kvartal.Story.Tests
{
    /// <summary>Burst, rest and reload rules of yarik_gun.gd.</summary>
    public class YarikGunLogicTests
    {
        const float Dt = 1f / 60f;

        static int Shots(YarikGunLogic gun, float seconds, bool target = true, float yawError = 0f, bool bodyTurn = true)
        {
            int shots = 0;
            for (float t = 0f; t < seconds; t += Dt)
                if (gun.Tick(Dt, target, 0f, yawError, bodyTurn)) shots++;
            return shots;
        }

        [Fact]
        public void HoldsFireWithoutTarget()
        {
            var gun = new YarikGunLogic(new FakeRandom(0.5f));
            Assert.Equal(0, Shots(gun, 3f, target: false));
            Assert.Equal(0f, gun.ArmAim);
        }

        [Fact]
        public void RaisesThePistolBeforeTheFirstShot()
        {
            var gun = new YarikGunLogic(new FakeRandom(0.5f));
            Assert.False(gun.Tick(Dt, true));
            Assert.Equal(1, Shots(gun, 0.4f));
            Assert.True(gun.ArmAim >= 0.9f);
        }

        [Fact]
        public void EmptiesTheMagazineThenReloads()
        {
            var gun = new YarikGunLogic(new FakeRandom(0.5f));
            int shots = 0;
            float t = 0f;
            while (!gun.Reloading && t < 30f) { if (gun.Tick(Dt, true)) shots++; t += Dt; }
            Assert.Equal(YarikGunLogic.Magazine, shots);
            Assert.Equal(0, gun.Ammo);
            Assert.Equal(0, Shots(gun, YarikGunLogic.ReloadTime - 0.1f));
            Shots(gun, 0.2f);
            Assert.False(gun.Reloading);
            Assert.True(gun.Ammo > 0);
        }

        [Fact]
        public void WaitsForTheBodyToTurnUnlessOnlyTheWingAims()
        {
            Assert.Equal(0, Shots(new YarikGunLogic(new FakeRandom(0.5f)), 2f, yawError: 0.5f));
            Assert.True(Shots(new YarikGunLogic(new FakeRandom(0.5f)), 2f, yawError: 0.5f, bodyTurn: false) > 0);
        }

        [Fact]
        public void LowersAfterTheTargetIsGone()
        {
            var gun = new YarikGunLogic(new FakeRandom(0.5f));
            Shots(gun, 1f);
            Shots(gun, 1f, target: false);
            Assert.Equal(0.55f, gun.ArmAim, 2);
            Shots(gun, 3f, target: false);
            Assert.Equal(0f, gun.ArmAim);
        }
    }
}
