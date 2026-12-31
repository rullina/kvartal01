using NUnit.Framework;
using UnityEngine;

namespace Kvartal.DemoRange.Tests
{
    public sealed class DriverReceiverTests
    {
        static readonly Vector3 Niva = new Vector3(-.411f, 1.28f, -.065f);
        static readonly Vector3 Patrol = new Vector3(-.415f, 1.525f, -.095f);

        [TestCase(false, -.79f, 1.28f, -.065f, true)]
        [TestCase(false, -.79f, 1.11f, -.065f, true)]
        [TestCase(false, -.79f, 1.03f, -.065f, false)]
        [TestCase(false, -.79f, 1.28f, -.49f, false)]
        [TestCase(false, -.79f, 1.28f, .27f, false)]
        [TestCase(false, -.79f, 1.43f, -.065f, false)]
        [TestCase(true, -.825f, 1.525f, -.095f, true)]
        [TestCase(true, -.825f, 1.16f, -.095f, false)]
        [TestCase(true, -.825f, 1.525f, -.339f, false)]
        [TestCase(true, -.825f, 1.525f, .61f, false)]
        [TestCase(true, -.825f, 1.87f, -.095f, false)]
        public void SideShotAimedAtDriverRequiresAnOpening(bool patrol, float x, float y, float z, bool reaches)
        {
            var point = new Vector3(x, y, z);
            Vector3 eye = patrol ? Patrol : Niva;
            Assert.AreEqual(reaches, DriverReceiver.ReachesDriver(point, Vector3.left, eye - point, eye, patrol));
        }

        [TestCase(false, 1.765f)]
        [TestCase(true, .63f)]
        public void DirectShotMustCrossTheSeat(bool patrol, float front)
        {
            Vector3 eye = patrol ? Patrol : Niva;
            var point = new Vector3(eye.x, eye.y, front);
            bool Shot(Vector3 p, Vector3 v) => DriverReceiver.ReachesDriver(p, Vector3.forward, v, eye, patrol);
            Assert.True(Shot(point, Vector3.back * 84));
            Assert.False(Shot(point, Vector3.forward));
            Assert.False(Shot(point, Vector3.zero));
            Assert.False(Shot(point + Vector3.right * .82f, Vector3.back));
            Assert.False(Shot(point - Vector3.up * .5f, eye - point + Vector3.up * .5f));
            Assert.False(DriverReceiver.ReachesDriver(eye + Vector3.up, Vector3.up, Vector3.down, eye, patrol));
            Assert.False(DriverReceiver.ReachesDriver(new Vector3(eye.x, eye.y, -1.765f),
                Vector3.back, Vector3.forward, eye, patrol));
        }

        [Test]
        public void NivaRejectsRayThatWouldCrossSolidTrimAboveTheWindshield()
        {
            var point = new Vector3(Niva.x, 1.30f, 1.765f);
            Assert.False(DriverReceiver.ReachesDriver(point, Vector3.forward,
                Niva + Vector3.up * .08f - point, Niva, false));
        }
    }
}
