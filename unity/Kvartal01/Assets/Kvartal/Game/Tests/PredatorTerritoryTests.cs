using Kvartal.Game.Predators;
using NUnit.Framework;

namespace Kvartal.Game.Tests
{
    public sealed class PredatorTerritoryTests
    {
        [TestCase(-5.6f, -8.95f)] // spawn
        [TestCase(0f, -9f)] // Niva
        [TestCase(-13f, -5f)] // school
        [TestCase(1.394f, 6.358f)] // stop
        [TestCase(-1.9f, 9.1f)] // firing line
        [TestCase(-5f, 15f)] // beyond retaining wall
        [TestCase(6f, -31f)] // outside turning area
        public void NoAcquisitionOnOpeningRouteOrOutsideYard(float x, float z)
        {
            Assert.IsFalse(PredatorTerritory.Contains(false, x, z, false));
            Assert.IsFalse(PredatorTerritory.Contains(true, x, z, false));
        }

        [TestCase(false, -5f, 5f, -1f, 3f, -5f, -1f)]
        [TestCase(true, 0f, -19f, 0f, -14f, 0f, -12f)]
        public void EachRouteHasAnExclusiveEncounterAndEscape(bool wolf, float x, float z,
            float edgeX, float edgeZ, float safeX, float safeZ)
        {
            Assert.IsTrue(PredatorTerritory.Contains(wolf, x, z, false));
            Assert.IsFalse(PredatorTerritory.Contains(!wolf, x, z, true));
            Assert.IsFalse(PredatorTerritory.Contains(wolf, edgeX, edgeZ, false));
            Assert.IsTrue(PredatorTerritory.Contains(wolf, edgeX, edgeZ, true));
            Assert.IsFalse(PredatorTerritory.Contains(wolf, safeX, safeZ, true));
        }

        [Test]
        public void ConeChecksDirectionRangeAndNearField()
        {
            Assert.IsTrue(PredatorTerritory.InView(0, 15, 0, 1, 15, .17f));
            Assert.IsFalse(PredatorTerritory.InView(0, 15.1f, 0, 1, 15, .17f));
            Assert.IsFalse(PredatorTerritory.InView(0, -2, 0, 1, 15, .17f));
            Assert.IsTrue(PredatorTerritory.InView(0, -1, 0, 1, 15, .17f));
            Assert.IsFalse(PredatorTerritory.InView(4, 1, 0, 1, 21, .34f));
            Assert.IsTrue(PredatorTerritory.InView(4, 1, 0, 1, 15, .17f));
        }
    }
}
