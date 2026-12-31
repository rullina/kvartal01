using NUnit.Framework;
using UnityEngine;

namespace Kvartal.DemoReactions.Tests
{
    public sealed class SquadRulesTests
    {
        [Test]
        public void NormalGameAndFullReplayOnly()
        {
            Assert.IsTrue(SquadRules.UseSquad(new[] { "Game.exe" }, false));
            Assert.IsTrue(SquadRules.UseSquad(new[] { "Game.exe", "-kvGameReplay" }, true));
            Assert.IsFalse(SquadRules.UseSquad(new[] { "Game.exe" }, true));
            Assert.IsFalse(SquadRules.UseSquad(new[] { "-nivaCheck", "drive" }, false));
            Assert.IsFalse(SquadRules.UseSquad(new[] { "-kvYarikCheck", "walk" }, false));
            Assert.IsFalse(SquadRules.UseSquad(new[] { "-kvGameReplay", "-nivaCheck" }, true));
        }

        [Test]
        public void WholeShotLaneAndBothEndsMustBeClear()
        {
            var muzzle = new Vector3(3, 1.5f, -7);
            var goal = new Vector3(3, 1.3f, 3);
            bool Open(float x, float z) => SquadRules.Clear(muzzle, goal, new Vector3(x, 0, z), .52f, false);
            Assert.IsFalse(Open(3, -7));
            Assert.IsFalse(Open(3, 3));
            Assert.IsFalse(Open(3.51f, 0));
            Assert.IsTrue(Open(3.53f, 0));
            Assert.IsTrue(Open(3, -8));
            Assert.IsTrue(Open(3, 4));
            Assert.IsFalse(Open(3, -7.2f));
        }

        [Test]
        public void MovementMaySeparateButNeverCrossOrApproachFromOverlap()
        {
            var at = new Vector3(0, 0, .5f);
            bool Step(Vector3 to) => SquadRules.Clear(at, to, Vector3.zero, .82f, true);
            Assert.IsTrue(Step(Vector3.forward));
            Assert.IsFalse(Step(at));
            Assert.IsFalse(Step(at * .9f));
            Assert.IsFalse(Step(Vector3.back * 2));
            Assert.IsFalse(SquadRules.Clear(Vector3.forward, Vector3.back, Vector3.zero, .82f, true));
            Assert.IsTrue(SquadRules.Clear(Vector3.forward, Vector3.forward * .9f, Vector3.zero, .82f, true));
        }

        [Test]
        public void AtMostTwoShootersRenewAcrossTheBurst()
        {
            var fire = new SquadFireControl();
            const int all = 15;
            Assert.AreEqual(4, SquadFireControl.Capacity);
            Assert.IsTrue(fire.TryReserve(0, 0, all, out bool send));
            Assert.IsTrue(send);
            Assert.IsTrue(fire.TryReserve(1, 0, all, out _));
            Assert.IsFalse(fire.TryReserve(2, 0, all, out send));
            Assert.IsFalse(send);
            Assert.IsFalse(fire.TryReserve(3, 0, all, out _));
            Assert.IsTrue(fire.TryReserve(0, .13, all, out send));
            Assert.IsFalse(send);
            Assert.IsFalse(fire.TryReserve(2, .24, all, out _));
            Assert.IsTrue(fire.TryReserve(2, .25, all, out send));
            Assert.IsTrue(send);
            Assert.IsFalse(fire.TryReserve(3, .26, all, out _));
            Assert.IsTrue(fire.TryReserve(3, .39, all, out _));
        }

        [Test]
        public void IncapacityReleasesAPermitAndResetClearsReportDelay()
        {
            var fire = new SquadFireControl();
            Assert.IsTrue(fire.TryReserve(0, 0, 15, out _));
            Assert.IsTrue(fire.TryReserve(1, 0, 15, out _));
            Assert.IsTrue(fire.TryReserve(2, .01, 14, out _));
            Assert.IsFalse(fire.TryReserve(0, .02, 14, out _));
            Assert.IsFalse(fire.TryReserve(3, .03, 14, out _));
            Assert.IsTrue(fire.TryReserve(0, .59, 15, out bool send));
            Assert.IsFalse(send);
            Assert.IsTrue(fire.TryReserve(0, .6, 15, out send));
            Assert.IsTrue(send);
            Assert.IsTrue(fire.TryReserve(1, .6, 15, out _));
            fire.Reset();
            Assert.IsTrue(fire.TryReserve(3, .6, 15, out _));
            Assert.IsTrue(fire.TryReserve(0, .6, 15, out send));
            Assert.IsTrue(send);
            Assert.IsFalse(fire.TryReserve(-1, .7, 15, out _));
            Assert.IsFalse(fire.TryReserve(4, .7, 255, out _));
            Assert.IsFalse(fire.TryReserve(1, double.NaN, 15, out _));
        }
    }
}
