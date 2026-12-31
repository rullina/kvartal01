using Kvartal.Game.Editor;
using Kvartal.Game.PredatorArt;
using NUnit.Framework;
using UnityEngine;
using Motion = Kvartal.Game.PredatorArt.ShepherdPresentation.Motion;

namespace Kvartal.Game.Tests
{
    public sealed class LocalShepherdTests
    {
        [TestCase(Motion.Idle, "Arm_Shepherd|Idle_1")]
        [TestCase(Motion.Walk, "Arm_Shepherd|Walk_F_IP")]
        [TestCase(Motion.Run, "Arm_Shepherd|Run_F_IP")]
        [TestCase(Motion.Bark, "Arm_Shepherd|Bark")]
        [TestCase(Motion.Bite, "Arm_Shepherd|Attack_Bite_IP")]
        [TestCase(Motion.Hit, "Arm_Shepherd|Hit_F")]
        [TestCase(Motion.Death, "Arm_Shepherd|Death_L")]
        public void SelectsInPlaceTakes(Motion motion, string name)
        {
            Assert.IsTrue(LocalShepherdBuilder.Matches(motion, name));
            Assert.IsFalse(LocalShepherdBuilder.Matches(motion, "Arm_Shepherd|Idle_5_end"));
            Assert.IsFalse(LocalShepherdBuilder.Matches(motion, "Arm_Shepherd|Run_F_RM"));
            Assert.IsFalse(LocalShepherdBuilder.Matches(motion, "Arm_Shepherd|Attack_Bite_RM"));
        }

        [TestCase(0f, false, false, false, false, Motion.Idle)]
        [TestCase(.9f, false, false, false, false, Motion.Walk)]
        [TestCase(4.6f, true, false, false, false, Motion.Run)]
        [TestCase(0f, true, false, false, false, Motion.Bark)]
        [TestCase(4f, false, false, true, false, Motion.Hit)]
        [TestCase(7f, true, true, true, false, Motion.Bite)]
        [TestCase(7f, true, true, true, true, Motion.Death)]
        public void MotionPriority(float speed, bool bark, bool bite, bool hit, bool down, Motion expected) =>
            Assert.AreEqual(expected, ShepherdPresentation.Choose(speed, bark, bite, hit, down));

        [Test]
        public void LocalDogRetainsCombatAnchorsAndWolfAlwaysUsesOriginalSkin()
        {
            var root = new GameObject("Shepherd test");
            try
            {
                var original = PredatorVisual.Create(root.transform, false, false);
                var dog = PredatorVisual.Create(root.transform, false);
                var wolf = PredatorVisual.Create(root.transform, true);
                Assert.IsFalse(wolf.UsesShepherd);
                Assert.IsNotNull(wolf.GetComponent<SkinnedMeshRenderer>());
                bool staged = Resources.Load<GameObject>(ShepherdPresentation.Key) != null;
                Assert.AreEqual(staged, dog.UsesShepherd);
                var jaw = dog.Jaw;
                var animator = dog.GetComponentInChildren<Animator>();
                var bones = staged ? dog.GetComponentInChildren<SkinnedMeshRenderer>().bones : null;
                Quaternion[] rest = staged ? System.Array.ConvertAll(bones, b => b.localRotation) : null;
                for (int frame = 0; frame < 80; frame++)
                {
                    float speed = frame < 20 ? 4.6f : 0;
                    foreach (var art in new[] { original, dog })
                        art.Pose(speed, frame >= 20 && frame < 40, frame >= 40 && frame < 60,
                            frame == 60 ? 1 : 0, frame > 60, .02f);
                    if (staged)
                    {
                        animator.Update(.02f);
                        if (frame % 20 == 14)
                        {
                            string state = frame < 20 ? "Run" : frame < 40 ? "Bark" : frame < 60 ? "Bite" : "Death";
                            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName("Base Layer." + state), state);
                            float maxAngle = 0;
                            for (int i = 0; i < bones.Length; ++i)
                            {
                                maxAngle = Mathf.Max(maxAngle, Quaternion.Angle(rest[i], bones[i].localRotation));
                                rest[i] = bones[i].localRotation;
                            }
                            Assert.Greater(maxAngle, 1f, "No skin motion in " + state);
                        }
                    }
                    Assert.AreEqual(original.Jaw.position, jaw.position);
                    Assert.AreEqual(original.Head.position, dog.Head.position);
                    Assert.AreEqual(original.Body.position, dog.Body.position);
                }
                dog.ResetPose();
                Assert.AreSame(jaw, dog.Jaw);
                Assert.IsEmpty(dog.GetComponentsInChildren<Collider>());
                if (!staged)
                {
                    Assert.IsNotNull(dog.GetComponent<SkinnedMeshRenderer>());
                    return;
                }
                Assert.IsNull(dog.GetComponent<SkinnedMeshRenderer>());
                Assert.IsTrue(animator.avatar.isValid);
                Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName("Base Layer.Idle"));
                Assert.IsFalse(animator.applyRootMotion);
                foreach (Motion motion in System.Enum.GetValues(typeof(Motion)))
                    Assert.IsTrue(animator.HasState(0, Animator.StringToHash("Base Layer." + motion)));
                var coat = dog.GetComponentInChildren<SkinnedMeshRenderer>().sharedMaterial;
                Assert.IsTrue(coat.IsKeywordEnabled("_ALPHATEST_ON"));
                Assert.AreEqual(.35f, coat.GetFloat("_Cutoff"), .001f);
                Assert.AreEqual("K01 Shepherd coat", coat.name);
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
