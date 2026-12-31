using NUnit.Framework;
using UnityEngine;

namespace Kvartal.Vehicles.Pilot.Tests
{
    public sealed class CourtyardHudLayoutTests
    {
        // Yarik draws measured IMGUI text in screen pixels, outside the scaled HUD.
        [TestCase(480, 54, 288)]
        [TestCase(600, 54, 408)]
        [TestCase(600, 76, 386)]
        [TestCase(720, 54, 504)]
        public void DistrictCommandsClearSubtitlesAndKeepTheirPreferredTopWhenPossible(
            int height, int hintHeight, int expectedTop)
        {
            float subtitleTop = CourtyardHudLayout.CompanionSubtitlePixels(1280, height, true).yMin;
            float top = CourtyardHudLayout.DistrictHintTop(height, hintHeight, subtitleTop);
            Assert.AreEqual(expectedTop, top, .01f);
            Assert.LessOrEqual(top + hintHeight, subtitleTop - 8);
        }

        [TestCase(1024, 768)]
        [TestCase(1366, 768)]
        [TestCase(1280, 960)]
        [TestCase(1440, 1080)]
        [TestCase(1920, 1080)]
        public void DistrictSubtitleClearsScaledWeaponPanel(int width, int height)
        {
            var hud = new CourtyardHudLayout(width, height);
            var caption = CourtyardHudLayout.CompanionSubtitlePixels(width, height, true);
            Assert.LessOrEqual(caption.yMax + 6, hud.Weapon.yMin * hud.Factor);
            Assert.AreEqual(width / 2f, caption.center.x);
            Assert.AreEqual(44, caption.height);
        }

        [Test]
        public void CourtyardAndDistrictAt720pKeepOriginalSubtitleBounds()
        {
            Assert.AreEqual(new Rect(260, 590, 760, 44), CourtyardHudLayout.CompanionSubtitlePixels(1280, 720, true));
            Assert.AreEqual(new Rect(260, 830, 760, 44), CourtyardHudLayout.CompanionSubtitlePixels(1280, 960, false));
        }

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
