using NUnit.Framework;
using UnityEngine;

namespace Kvartal.Game.PredatorArt.Tests
{
    public sealed class PredatorVisualTests
    {
        GameObject yard;

        [SetUp]
        public void SetUp() => yard = new GameObject("Ground");

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(yard);

        [Test]
        public void DistinctReadableSkinsShareOneCoat()
        {
            var wolf = PredatorVisual.Create(yard.transform,true);
            var dog = PredatorVisual.Create(yard.transform,false,localArt: false);
            var a = wolf.GetComponent<SkinnedMeshRenderer>();
            var b = dog.GetComponent<SkinnedMeshRenderer>();
            Assert.That(a.sharedMaterial, Is.SameAs(b.sharedMaterial));
            Assert.That(a.sharedMaterial.shader.name, Is.EqualTo("Kvartal/Game/CanineCoat"));
            Assert.That(a.sharedMesh.bounds.size.y-b.sharedMesh.bounds.size.y, Is.GreaterThan(.18f));
            Assert.That(wolf.Jaw.position.z-dog.Jaw.position.z, Is.GreaterThan(.1f));
            foreach (var renderer in new[] {a,b})
            {
                var mesh = renderer.sharedMesh;
                Assert.That(mesh.isReadable);
                Assert.That(mesh.subMeshCount, Is.EqualTo(1));
                Assert.That(mesh.vertexCount, Is.InRange(3000,4500));
                Assert.That(mesh.triangles.Length/3, Is.LessThan(8000));
                Assert.That(mesh.colors32.Length, Is.EqualTo(mesh.vertexCount));
                Assert.That(renderer.bones.Length, Is.EqualTo(25));
                Assert.That(mesh.bindposes.Length, Is.EqualTo(renderer.bones.Length));
                Assert.That(mesh.boneWeights.Length, Is.EqualTo(mesh.vertexCount));
                foreach (var w in mesh.boneWeights)
                    if (Mathf.Abs(1-w.weight0-w.weight1)>.00001f ||
                        w.boneIndex0<0 || w.boneIndex0>=25 || w.boneIndex1<0 || w.boneIndex1>=25)
                        Assert.Fail("Invalid two-bone weights");
            }
            var coat = b.sharedMaterial;
            Object.DestroyImmediate(wolf.gameObject);
            Assert.That(coat != null);
            Object.DestroyImmediate(dog.gameObject);
            Assert.That(coat == null);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void GaitBiteFlinchCollapseAndResetKeepStableAnchors(bool wolf)
        {
            var art = PredatorVisual.Create(yard.transform,wolf,localArt: false);
            var renderer = art.GetComponent<SkinnedMeshRenderer>();
            var mesh = renderer.sharedMesh;
            var jaw = art.Jaw;
            var start = jaw.position;
            var head = art.Head.position;
            var feet = new[] {12,16,20,24};
            var bones = renderer.bones;
            var planted = new bool[4];
            var lifted = new bool[4];
            for (int tick=0;tick<60;tick++)
            {
                art.Pose(1.8f,false,false,0,false,1f/60);
                for (int i=0;i<feet.Length;i++)
                {
                    float y = bones[feet[i]].position.y;
                    planted[i] |= y<.049f;
                    lifted[i] |= y>.09f;
                }
            }
            CollectionAssert.DoesNotContain(planted,false);
            CollectionAssert.DoesNotContain(lifted,false);
            art.ResetPose();
            for (int i=0;i<10;i++) art.Pose(0,true,false,0,false,.02f);
            Assert.That(art.Head.position.y, Is.LessThan(head.y-.085f));
            for (int i=0;i<6;i++) art.Pose(6,false,true,0,false,.02f);
            var reach = jaw.position;
            Assert.That(reach.z, Is.GreaterThan(start.z+.04f));
            art.Pose(0,false,false,1,true,0);
            Assert.That(jaw.position, Is.EqualTo(reach));
            art.Pose(0,false,false,1,false,.1f);
            Assert.That(art.Head.position.z, Is.LessThan(head.z));
            for (int i=0;i<30;i++) art.Pose(0,false,false,0,true,.02f);
            Assert.That(art.Body.position.y, Is.LessThan(.2f));
            var baked = new Mesh();
            try
            {
                renderer.BakeMesh(baked);
                baked.RecalculateBounds();
                Assert.That(baked.bounds.min.y, Is.InRange(-.012f,.015f));
                Assert.That(baked.bounds.max.y, Is.LessThan(.43f));
            }
            finally { Object.DestroyImmediate(baked); }
            art.ResetPose();
            Assert.That(art.Jaw, Is.SameAs(jaw));
            Assert.That((jaw.position-start).magnitude, Is.LessThan(.0001f));
            Assert.That(renderer.sharedMesh, Is.SameAs(mesh));
        }
    }
}
