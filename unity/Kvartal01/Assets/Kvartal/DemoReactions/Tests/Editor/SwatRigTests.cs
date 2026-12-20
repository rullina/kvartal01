using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Kvartal.DemoReactions.Tests
{
    public sealed class SwatRigTests
    {
        [Test]
        public void ImportedProfileKeepsBothWristsOnRifle()
        {
            const string path = "Assets/Kvartal/DemoReactions/Rig/Resources/D2Swat.d2swat";
            var p = AssetDatabase.LoadAssetAtPath<SwatProfile>(path);
            Assert.IsNotNull(p, "D2Swat must import from a clean checkout");
            Assert.AreSame(p, Resources.Load<SwatProfile>("D2Swat"));
            Assert.AreEqual(81, p.body.bindposes.Length);
            Assert.AreEqual(p.body.vertexCount, p.body.boneWeights.Length);
            Assert.That(p.body.bounds.size.y, Is.InRange(1.80f, 1.90f));
            Assert.That(p.rifle.bounds.size.z, Is.EqualTo(.86f).Within(.002f));
            Assert.AreEqual(6, p.body.subMeshCount);
            Assert.AreEqual(2, p.rifle.subMeshCount);
            CollectionAssert.AreEqual(new[] { "fabric", "skin", "gear", "gear", "gear", "none" }, p.impactSurfaces);
            foreach (var group in new[] { p.uniform, p.weapon })
                foreach (var material in group)
                {
                    Assert.AreEqual("Universal Render Pipeline/Lit", material.shader.name);
                    Assert.IsNotNull(material.GetTexture("_BaseMap"));
                    Assert.IsNotNull(material.GetTexture("_BumpMap"));
                }
            foreach (var clip in new[] { p.idle, p.walk, p.run, p.crouch, p.aim })
            {
                Assert.Greater(clip.length, 0);
                Assert.IsFalse(clip.legacy);
                Assert.GreaterOrEqual(AnimationUtility.GetCurveBindings(clip).Length, p.names.Length);
            }
            Assert.Greater(p.walkStride, 0);
            Assert.Greater(p.runStride, p.walkStride);
            var root = new GameObject("D2 grip test");
            try
            {
                root.transform.SetPositionAndRotation(new Vector3(-7, 2, 9), Quaternion.Euler(0, 112, 0));
                var rig = SwatRig.Create(root.transform, p);
                Assert.AreEqual(ShadowCastingMode.On, rig.Skins[0].shadowCastingMode);
                var head = rig.Bone("Bip01 Head");
                var right = rig.Bone("Bip01 R Hand");
                var left = rig.Bone("Bip01 L Hand");
                float standing = head.position.y, gap = 0;
                void Sample(float speed, float turn, float crouch, float aim, float pitch)
                {
                    rig.Pose(1f / 60f, speed, turn, crouch, aim, pitch);
                    gap = Mathf.Max(gap, Vector3.Distance(left.position, rig.Rifle.TransformPoint(p.leftWrist)));
                    gap = Mathf.Max(gap, Vector3.Distance(right.position, rig.Rifle.TransformPoint(p.rightWrist)));
                }
                for (int i = 0; i < 90; i++) Sample(1.6f, 0, 0, 0, 0);
                for (int i = 0; i < 60; i++) Sample(3.3f, 65, 0, 0, 0);
                for (int i = 0; i < 30; i++) Sample(0, 0, (i + 1) / 30f, 0, 0);
                Assert.Greater(standing - head.position.y, .35f);
                for (int i = 0; i <= 30; i++) Sample(0, 0, 1 - i / 30f, i / 30f, 0);
                for (int i = -32; i <= 32; i++) Sample(0, 0, 0, 1, i);
                Assert.Less(gap, .003f, "wrist-to-grip separation in metres");
                Assert.Less(Vector3.Angle(rig.Muzzle.forward, root.transform.rotation *
                    Quaternion.Euler(-32, 0, 0) * Vector3.forward), .1f);
                rig.ResetPose();
                Assert.That(head.position.y, Is.EqualTo(standing).Within(.001f));
                Debug.Log($"KV-D2 RIG PASS bones={p.names.Length} clips=5 maxGrip={gap * 1000:F3}mm");
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
