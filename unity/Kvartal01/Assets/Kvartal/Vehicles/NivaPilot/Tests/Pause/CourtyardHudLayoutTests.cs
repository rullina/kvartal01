using NUnit.Framework;
using UnityEngine;

namespace Kvartal.Vehicles.Pilot.Tests
{
    public sealed class CourtyardHudLayoutTests
    {
        [TestCase(640, 480)]
        [TestCase(800, 600)]
        [TestCase(1024, 768)]
        [TestCase(1280, 720)]
        [TestCase(1366, 768)]
        [TestCase(1920, 1080)]
        [TestCase(2560, 1440)]
        [TestCase(3440, 1440)]
        [TestCase(3840, 2160)]
        [TestCase(7680, 4320)]
        public void AllRegionsFitAndRemainDisjoint(int width, int height)
        {
            var hud = new CourtyardHudLayout(width, height);
            var regions = new[] { hud.HealthOrSpeed, hud.Treatment, hud.Objective, hud.Companion, hud.Subtitle,
                hud.Note, hud.Help, hud.Weapon, new Rect(hud.Width / 2 - 2, hud.Height / 2 - 2, 4, 4) };
            Assert.GreaterOrEqual(hud.Objective.width, 439);
            Assert.GreaterOrEqual(hud.Help.width, 619);
            Assert.AreEqual(width, hud.Width * hud.Factor, .01);
            Assert.AreEqual(height, hud.Height * hud.Factor, .01);
            for (int i = 0; i < regions.Length; i++)
            {
                Rect r = regions[i];
                Assert.Greater(r.xMin, 0);
                Assert.Greater(r.yMin, 0);
                Assert.Less(r.xMax, hud.Width);
                Assert.Less(r.yMax, hud.Height);
                for (int j = 0; j < i; j++)
                    Assert.IsFalse(r.Overlaps(regions[j]), $"Regions {i} and {j} overlap.");
            }
        }
    }
}
