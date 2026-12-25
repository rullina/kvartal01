using NUnit.Framework;
using UnityEngine;

namespace Kvartal.I13.Tests
{
    public class P7DuelSweepTests
    {
        [Test]
        public void ContactBetweenSamples()
        {
            float time = P7DuelSweep.ContactTime(Vector3.left, Vector3.right,
                Vector3.forward, Vector3.back, .2f);

            Assert.That(time, Is.EqualTo(.5f - .2f / Mathf.Sqrt(8f)).Within(1e-5f));
        }

        [Test]
        public void TargetMovingWithFistStaysOutOfReach()
        {
            float time = P7DuelSweep.ContactTime(Vector3.zero, Vector3.right,
                Vector3.right, Vector3.right * 2f, .2f);

            Assert.That(time, Is.EqualTo(float.PositiveInfinity));
        }

        [Test]
        public void MovingAwayDoesNotExtendReach()
        {
            float time = P7DuelSweep.ContactTime(Vector3.zero, Vector3.left,
                Vector3.right, Vector3.right, .2f);

            Assert.That(time, Is.EqualTo(float.PositiveInfinity));
        }

        [Test]
        public void FirstContactUsesEntryRatherThanClosestApproach()
        {
            float time = P7DuelSweep.ContactTime(Vector3.zero, Vector3.right,
                Vector3.right * .8f, Vector3.right * .8f, .2f);

            Assert.That(time, Is.EqualTo(.6f).Within(1e-5f));
        }

        [Test]
        public void AlreadyOverlappingHasContactAtStart()
        {
            float time = P7DuelSweep.ContactTime(Vector3.zero, Vector3.right,
                Vector3.right * .1f, Vector3.right * .1f, .2f);

            Assert.That(time, Is.Zero);
        }
    }
}
