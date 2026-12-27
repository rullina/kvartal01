using System;
using Kvartal.Tavda;
using NUnit.Framework;
using Cell = Kvartal.Tavda.TavdaWindow.Cell;
using Focus = Kvartal.Tavda.TavdaWindow.Focus;

namespace Kvartal.Vehicles.Pilot.Tests
{
    public sealed class TavdaWindowTests
    {
        static readonly Cell West = new Cell("Q01", -20, -20, -10, -10);
        static readonly Cell East = new Cell("Q02", -10, -20, 0, -10);

        [Test]
        public void ExitRequiresTheKirovaApproachAndRejectsReversingAcrossTheBoundary()
        {
            Assert.IsTrue(TavdaGuide.ExitZone(new UnityEngine.Vector2(-1223.84f, -200.45f)));
            Assert.IsFalse(TavdaGuide.ExitZone(TavdaWorld.Parking));
            Assert.IsFalse(TavdaGuide.ExitZone(TavdaWorld.Crossing));
            Assert.IsFalse(TavdaGuide.ExitZone(TavdaGuide.East));
        }

        [Test]
        public void SharedEdgeKeepsBothCellsButOnlyOneOwnsThePoint()
        {
            var window = new TavdaWindow(new[] { East, West }, 0, 0, 0);
            var focus = new Focus(-10, -15, false);
            CollectionAssert.AreEqual(new[] { "Q01", "Q02" }, window.Select(new[] { focus }));
            var west = new TavdaPayload.Cell { bounds = new[] { -20f, -20f, -10f, -10f } };
            var east = new TavdaPayload.Cell { bounds = new[] { -10f, -20f, 0f, -10f } };
            var seam = new UnityEngine.Vector3(-10, 3, -15);
            Assert.IsFalse(west.Contains(seam));
            Assert.IsTrue(east.Contains(seam));
            Assert.AreEqual(0f, west.Distance(seam));
            Assert.IsFalse(east.Contains(new UnityEngine.Vector3(-10, 0, -10)));
        }

        [Test]
        public void OverlappingCellsAndMultipleFociReturnOneOrdinalSnapshot()
        {
            var overlap = new Cell("Q10", -16, -16, -14, -14);
            var window = new TavdaWindow(new[] { overlap, East, West }, 0, 5, 0);
            var feet = new Focus(-15, -15, false);
            var car = new Focus(5, -15, true);
            CollectionAssert.AreEqual(new[] { "Q01", "Q10" }, window.Select(new[] { feet }));
            var ids = window.Select(new[] { car, feet, feet });
            CollectionAssert.AreEqual(new[] { "Q01", "Q02", "Q10" }, ids);
            ids[0] = "changed";
            CollectionAssert.AreEqual(new[] { "Q01", "Q02", "Q10" }, window.Select(new[] { feet, car }));
        }

        [Test]
        public void CornerDistanceUsesClosedCircleAndVehicleRadius()
        {
            var window = new TavdaWindow(new[] { West }, 5, 6, 0);
            CollectionAssert.AreEqual(new[] { "Q01" }, window.Select(new[] { new Focus(-23, -24, false) }));
            CollectionAssert.IsEmpty(window.Select(new[] { new Focus(-24, -24, false) }));
            CollectionAssert.AreEqual(new[] { "Q01" }, window.Select(new[] { new Focus(-24, -24, true) }));
            CollectionAssert.IsEmpty(window.Select(new[] { new Focus(-25, -21, false) }));
        }

        [Test]
        public void RetentionRequiresPreviousCommitAndExpiresBeyondOuterEdge()
        {
            var window = new TavdaWindow(new[] { West }, 2, 4, 1);
            var ids = new[] { "Q01" };
            var edge = new[] { new Focus(-23, -15, false) };
            CollectionAssert.IsEmpty(window.Select(edge));
            CollectionAssert.AreEqual(ids, window.Select(edge, ids));
            CollectionAssert.IsEmpty(window.Select(new[] { new Focus(-23.001, -15, false) }, ids));
            CollectionAssert.AreEqual(ids, window.Select(new[] { new Focus(-25, -15, true) }, ids));
        }

        [Test]
        public void JumpDropsStaleCellsAndKeepsExplicitOccupants()
        {
            var far = new Cell("Q24", 900, 900, 910, 910);
            var window = new TavdaWindow(new[] { far, West, East });
            var jump = new[] { new Focus(905, 905, false) };
            var previous = new[] { "Q01", "Q02" };
            CollectionAssert.AreEqual(new[] { "Q02", "Q24" },
                window.Select(jump, previous, new[] { "Q02", "Q02" }));
            CollectionAssert.AreEqual(new[] { "Q24" }, window.Select(jump, previous));
        }

        [Test]
        public void InvalidCatalogAndRadiiFailBeforeSelection()
        {
            var cells = new[] { West };
            Assert.Throws<ArgumentNullException>(() => new TavdaWindow(null));
            Assert.Throws<ArgumentException>(() => new TavdaWindow(Array.Empty<Cell>()));
            Assert.Throws<ArgumentException>(() => new TavdaWindow(new[] { West, West }));
            Assert.Throws<ArgumentException>(() => new TavdaWindow(new[] { new Cell(" Q", 0, 0, 1, 1) }));
            Assert.Throws<ArgumentException>(() => new TavdaWindow(new[] { new Cell("Q", 1, 0, 1, 1) }));
            Assert.Throws<ArgumentException>(() => new TavdaWindow(new[] { new Cell("Q", 0, 0, 1, double.NaN) }));
            Assert.Throws<ArgumentOutOfRangeException>(() => new TavdaWindow(cells, -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new TavdaWindow(cells, 2, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new TavdaWindow(cells, 1, 2, -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new TavdaWindow(cells, 0, double.MaxValue, double.MaxValue));
        }

        [Test]
        public void InvalidFociAndUnknownIdsFailEvenWhenCellAlreadySelected()
        {
            var window = new TavdaWindow(new[] { West });
            var feet = new[] { new Focus(-15, -15, false) };
            Assert.Throws<ArgumentNullException>(() => window.Select(null));
            Assert.Throws<ArgumentException>(() => window.Select(Array.Empty<Focus>()));
            Assert.Throws<ArgumentException>(() => window.Select(new[] { feet[0], new Focus(double.NaN, 0, true) }));
            Assert.Throws<ArgumentException>(() => window.Select(feet, new[] { "q01" }));
            Assert.Throws<ArgumentException>(() => window.Select(feet, occupied: new[] { "Q01", "Q02" }));
            Assert.Throws<ArgumentException>(() => window.Select(feet, occupied: new string[] { null }));
        }
    }
}
