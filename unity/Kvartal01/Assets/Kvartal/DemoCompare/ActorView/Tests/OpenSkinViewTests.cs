using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Kvartal.DemoCompare.ActorView.Tests
{
    public sealed class OpenSkinViewTests
    {
        [Test]
        public void ProtectedSkinLimitsExtremeRotationsWithoutMovingNativeAnchors()
        {
            var parent = new GameObject("Open neck fixture");
            try
            {
                var prefab = Resources.Load<GameObject>("DemoCompareModels/Tactical");
                var rest = Enumerable.Range(0, NativePoseMap.Count(PoseSource.Open))
                    .Select(id => new PartPose(id, new Vector3(0f, .8f + .03f * id, 0f), Quaternion.identity))
                    .ToArray();
                var view = new ArsaModelView(prefab, parent.transform, PoseSource.Open, rest, default,
                    hasPlate: true, protectPose: true);
                var renderer = parent.GetComponentInChildren<SkinnedMeshRenderer>();
                var neck = renderer.bones.Single(bone => bone.name == "Arsa_Neck");
                var wrist = renderer.bones.Single(bone => bone.name == "Arsa_LeftHand");
                var neckNeutral = neck.rotation;
                var wristNeutral = wrist.rotation;
                const int nativeNeck = 11, nativeWrist = 16;
                var turn = Quaternion.Euler(150f, 0f, 0f);
                rest[nativeNeck] = new PartPose(nativeNeck, rest[nativeNeck].Position, turn);
                rest[nativeWrist] = new PartPose(nativeWrist, rest[nativeWrist].Position, turn);
                view.Present(rest);

                Assert.That(Quaternion.Angle(neck.rotation, neckNeutral), Is.InRange(38f, 41f));
                Assert.That(Quaternion.Angle(wrist.rotation, wristNeutral), Is.InRange(53f, 56f));
                Assert.That(Quaternion.Angle(view.Anchor(nativeNeck).rotation, turn), Is.LessThan(.01f));
                Assert.That(Quaternion.Angle(view.Anchor(nativeWrist).rotation, turn), Is.LessThan(.01f));
            }
            finally { Object.DestroyImmediate(parent); }
        }

        [TestCase("Tactical", 1)]
        [TestCase("Civilian", 1)]
        public void SharedSkinFollowsOpenBindOffsetsAndKeepsNativeAnchors(string modelName, int rendererCount)
        {
            var parent = new GameObject("Open skin fixture");
            try
            {
                var prefab = Resources.Load<GameObject>("DemoCompareModels/" + modelName);
                Assert.NotNull(prefab);
                var position = new Vector3(.74f, 0f, 0f);
                var rest = Enumerable.Range(0, NativePoseMap.Count(PoseSource.Open))
                    .Select(id => new PartPose(id, position + new Vector3(.01f * id, .8f + .03f * id, .03f),
                        Quaternion.Euler(0f, 5f * id, 0f))).ToArray();
                var view = new ArsaModelView(prefab, parent.transform, PoseSource.Open, rest, position, false);
                var renderers = parent.GetComponentsInChildren<SkinnedMeshRenderer>();
                Assert.That(renderers.Length, Is.EqualTo(rendererCount));
                foreach (var part in rest)
                    Assert.That(Vector3.Distance(view.Anchor(part.NativeId).position, part.Position), Is.LessThan(1e-5f));

                const int forearm = 15, clavicle = 13;
                var bone = renderers[0].bones.Single(t => t.name == "Arsa_LeftForearm");
                var otherBone = renderers[0].bones.Single(t => t.name == "Arsa_RightForearm");
                var local = view.Anchor(forearm).InverseTransformPoint(bone.position);
                var otherBefore = otherBone.position;
                var before = rest[forearm];
                Assert.That(Vector3.Distance(bone.position, before.Position), Is.GreaterThan(.01f));

                rest[forearm] = new PartPose(forearm, before.Position + Vector3.right * .13f,
                    before.Rotation * Quaternion.Euler(0f, 30f, 0f));
                rest[clavicle] = new PartPose(clavicle, rest[clavicle].Position + Vector3.up, Quaternion.identity);
                view.Present(rest);

                Assert.That(Vector3.Distance(view.Anchor(forearm).position, rest[forearm].Position), Is.LessThan(1e-5f));
                Assert.That(Vector3.Distance(bone.position, view.Anchor(forearm).TransformPoint(local)), Is.LessThan(1e-5f));
                Assert.That(Vector3.Distance(otherBone.position, otherBefore), Is.LessThan(1e-5f));
                Assert.That(Vector3.Distance(view.Anchor(clavicle).position, rest[clavicle].Position), Is.LessThan(1e-5f));
                Assert.That(view.Anchor(clavicle).childCount, Is.Zero);
            }
            finally { Object.DestroyImmediate(parent); }
        }
    }
}
