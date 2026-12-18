using Kvartal.Sandbox;
using NUnit.Framework;

namespace Kvartal.AdapterCheck
{
    public sealed class SandboxStanceProbeTests
    {
        SandboxStanceProbe probe;
        [SetUp] public void SetUp() => probe = new SandboxStanceProbe();
        string Pose(bool held = false, float eye = 1.59f, float capsule = 1.74f,
                    float feet = 2f, bool grounded = true) => probe.Observe(held, grounded, feet, eye, capsule);

        [Test]
        public void RequiresStandingOnGroundBeforeEitherCycle()
        {
            Assert.IsNull(Pose(grounded: false));
            Assert.IsNull(Pose(true));
            Assert.IsNull(Pose(eye: 1f, capsule: 1.16f));
            Assert.AreEqual("ready", Pose());
            Assert.IsNull(Pose());
        }

        [Test]
        public void BothBindingsMustLowerAndRestoreBothMeasurementsWithoutMovingTheFeet()
        {
            Assert.AreEqual("ready", Pose());
            for (int i = 1; i <= 2; i++)
            {
                Assert.IsNull(Pose(true, eye: 1.01f));                     // Camera only.
                Assert.IsNull(Pose(true, capsule: 1.16f));                  // Collider only.
                Assert.IsNull(Pose(true, 1.01f, 1.16f, feet: 1.8f));
                Assert.IsNull(Pose(false, 1.01f, 1.16f));                 // No held key.
                Assert.IsNull(Pose(true, 1.01f, 1.16f, grounded: false));
                Assert.AreEqual(i + " down", Pose(true, 1.01f, 1.16f));
                Assert.IsNull(Pose(true, 1.01f, 1.16f));                  // Held or stuck.
                Assert.IsNull(Pose(true));
                Assert.IsNull(Pose(false, 1.01f, 1.16f));
                Assert.IsNull(Pose(capsule: 1.16f));
                Assert.AreEqual(i + " up", Pose());
                Assert.IsNull(Pose());
            }
            Assert.IsNull(Pose(true, 1.01f, 1.16f));                      // No later noise.
        }
    }
}
