using NUnit.Framework;
using UnityEngine;

namespace Kvartal.I13.Tests
{
    public class DuoArsaContactTests
    {
        [Test]
        public void OfficerSlotsMapToNativeBodyIndices()
        {
            CollectionAssert.AreEqual(new[] { 0, 11, 12, 13, 14, 15, 16, 1, 1, 2, 2, 3,
                4, 2, 5, 6, 7, 2, 8, 9, 10 }, NativeBody.MapA);
        }

        // Standard EditMode CI deliberately has no native plugins in Assets.
        [Test, Explicit("Requires ARSA f93b0d8 with impulse.rs and duo-arsa/contact.rs")]
        public void CheckBoneBeforeMutatingWorld()
        {
            using (var body = new NativeBody(false, 1301))
            {
                Vector3 target = body.P[10];
                Vector3 from = target - Vector3.forward * .7f;
                Assert.False(body.DuoArsaShot(8, from, target, Vector3.forward, out string status));
                StringAssert.Contains("mismatch part=2 expected=1", status);
                Assert.True(body.DuoArsaShot(10, from, target, Vector3.forward, out status), status);
                StringAssert.Contains("part=2 hits=1", status);
            }
            using (var body = new NativeBody(false, 1301))
            {
                Vector3 target = body.P[10];
                Assert.True(body.DuoArsaPunch(10, target - Vector3.forward * .7f, target,
                    Vector3.forward, out string status), status);
                StringAssert.Contains("part=2", status);
            }
        }
    }
}
