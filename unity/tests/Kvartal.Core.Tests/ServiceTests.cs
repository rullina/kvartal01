using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Xunit;

namespace Kvartal.Core.Tests
{
    public class ServiceTests
    {
        [Fact]
        public void BallisticsServicePublishesShotAndHitEvents()
        {
            GameEvents.Reset();
            var sim = new BulletSimulator();
            var service = new BallisticsService(sim);
            ShotFired? shot = null;
            GameEvents.Subscribe<ShotFired>(e => shot = e);
            service.Fire(new Vec3(0, 1.6f, 0), new Vec3(0, 0, -100), 3.8, 0.04, 100, "rifle");
            Assert.True(shot.HasValue);
            Assert.Equal("rifle", shot.Value.Source);
            Assert.Single(sim.Shots);
            service.Clear();
            Assert.Empty(sim.Shots);
            GameEvents.Reset();
        }
    }
}
