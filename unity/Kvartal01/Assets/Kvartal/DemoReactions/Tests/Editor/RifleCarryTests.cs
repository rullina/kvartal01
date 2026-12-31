using NUnit.Framework;
using UnityEngine;

namespace Kvartal.DemoReactions.Tests
{
    public sealed class RifleCarryTests
    {
        [Test]
        public void CarryTracksStrideAndTurnWithoutChangingFeetOrFiringPose()
        {
            var root = new GameObject("Carry comparison");
            try
            {
                root.transform.SetPositionAndRotation(new Vector3(2, 4, 5), Quaternion.Euler(0, 117, 0));
                var officer = SwatRig.Create(root.transform);
                var hidden = SwatRig.Create(root.transform);
                hidden.Rifle.gameObject.SetActive(false);
                var initial = officer.Muzzle.position;
                var grip = officer.Profile;
                var left = officer.Bone("Bip01 L Hand");
                var right = officer.Bone("Bip01 R Hand");
                float worstGap = 0;

                void Step(float speed, float turn, float crouch = 0, float aim = 0)
                {
                    officer.Pose(.02f, speed, turn, crouch, aim, aim * 15);
                    hidden.Pose(.02f, speed, turn, crouch, aim, aim * 15);
                    worstGap = Mathf.Max(worstGap, Vector3.Distance(left.position, officer.Rifle.TransformPoint(grip.leftWrist)));
                    worstGap = Mathf.Max(worstGap, Vector3.Distance(right.position, officer.Rifle.TransformPoint(grip.rightWrist)));
                    foreach (string slot in new[] { "Bip01 Pelvis", "Bip01 L Foot", "Bip01 R Foot" })
                        Assert.Less(Vector3.Distance(officer.Bone(slot).position, hidden.Bone(slot).position), .0001f);
                    if (aim >= .9f || crouch == 1)
                    {
                        Assert.Less(Vector3.Distance(officer.Muzzle.position, hidden.Muzzle.position), .0001f);
                        Assert.Less(Quaternion.Angle(officer.Muzzle.rotation, hidden.Muzzle.rotation), .1f);
                    }
                }

                for (int i = 0; i < 30; i++) Step(1.5f, 0);
                for (int i = 0; i < 30; i++) Step(3.3f, 230);
                Assert.Greater(Vector3.Angle(officer.Muzzle.forward, hidden.Muzzle.forward), 10);
                float Lean() => Vector3.Dot(root.transform.right,
                    officer.Bone("Bip01 Head").position - hidden.Bone("Bip01 Head").position);
                Assert.Greater(Lean(), .01f);
                for (int i = 0; i < 30; i++) Step(3.3f, -230);
                Assert.Less(Lean(), -.01f);
                for (int i = 1; i <= 20; i++) Step(3.3f, -90, 0, i / 20f);
                for (int i = 1; i <= 20; i++) Step(0, 0, i / 20f, 1 - i / 20f);
                Assert.Less(worstGap, .003f);
                officer.ResetPose();
                Assert.Less(Vector3.Distance(initial, officer.Muzzle.position), .0001f);
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
