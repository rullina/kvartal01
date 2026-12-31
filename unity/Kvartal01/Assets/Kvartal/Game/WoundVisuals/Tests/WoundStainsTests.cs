using Kvartal.Core.Ballistics;
using Kvartal.Game.Injuries;
using NUnit.Framework;
using UnityEngine;

namespace Kvartal.Game.WoundVisuals.Tests
{
    public sealed class WoundStainsTests
    {
        GameObject game, body;
        Material fabric;
        Mesh mesh;
        SkinnedMeshRenderer skin;
        Transform bone;
        WoundStains stains;
        WoundSystem wounds;
        WoundTarget target;
        bool alive;

        [SetUp]
        public void SetUp()
        {
            game = new GameObject("Test game");
            body = new GameObject("Test skin");
            bone = new GameObject("Test joint").transform;
            bone.SetParent(body.transform, false);
            var weight = new BoneWeight { boneIndex0 = 0, weight0 = 1 };
            mesh = new Mesh
            {
                vertices = new[] { new Vector3(-.2f,-.2f), new Vector3(.2f,-.2f), new Vector3(0,.2f) },
                triangles = new[] { 0, 1, 2 },
                bindposes = new[] { Matrix4x4.identity },
                boneWeights = new[] { weight, weight, weight }
            };
            mesh.RecalculateNormals();
            skin = body.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh = mesh;
            skin.bones = new[] { bone };
            skin.rootBone = bone;
            skin.localBounds = new Bounds(Vector3.zero, Vector3.one);
            fabric = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Test fabric" };
            skin.sharedMaterial = fabric;
            alive = true;
            wounds = new WoundSystem(new PlayerHealth(), game.transform);
            target = wounds.RegisterAnimal(body.transform, () => alive, _ => { });
            stains = game.AddComponent<WoundStains>();
            stains.Bind(wounds);
        }

        [TearDown]
        public void TearDown()
        {
            wounds?.Dispose();
            Object.DestroyImmediate(game);
            Object.DestroyImmediate(body);
            Object.DestroyImmediate(mesh);
            Object.DestroyImmediate(fabric);
        }

        static Vector4 Dye(Renderer renderer)
        {
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            return block.GetVector("_Stain");
        }

        void Hit() => target.Hit(20, Vector3.forward * .02f, "torso");

        [Test]
        public void HitFollowsJointWhileBleedingWithoutChangingSource()
        {
            stains.Bind(wounds);
            Hit();
            Assert.AreEqual(1, stains.PatchCount);
            var mark = body.transform.Find("Wound stain").GetComponent<SkinnedMeshRenderer>();
            Assert.AreSame(fabric, skin.sharedMaterial);
            Assert.IsFalse(skin.HasPropertyBlock());
            Assert.AreNotSame(fabric, mark.sharedMaterial);
            Assert.LessOrEqual(mark.sharedMaterial.renderQueue, 2500);
            float initial = Dye(mark).x;
            Assert.Greater(initial, 0);
            bone.localPosition = new Vector3(.25f, .18f, -.14f);
            bone.localRotation = Quaternion.Euler(38, -17, 29);
            var sample = new Mesh();
            try
            {
                skin.BakeMesh(sample);
                Vector3[] expected = sample.vertices;
                mark.BakeMesh(sample);
                var actual = sample.vertices;
                Assert.AreEqual(3, actual.Length);
                for (int i = 0; i < 3; ++i)
                    Assert.Less(Vector3.Distance(expected[i], actual[i]), 1e-4f);
            }
            finally { Object.DestroyImmediate(sample); }
            wounds.Tick(1);
            Assert.Greater(Dye(mark).x, initial);
            Assert.AreEqual(1, stains.PatchCount);
            stains.Intensity = .5f;
            Assert.AreEqual(.5f, Dye(mark).y);
            stains.Intensity = 0;
            Assert.AreEqual(0, stains.PatchCount);
            Assert.IsTrue(!mark);
            Hit();
            Assert.AreEqual(0, stains.PatchCount);
            stains.Intensity = 1;
            Assert.AreEqual(0, stains.PatchCount);
        }

        [Test]
        public void CapLethalResetRemovalAndDetach()
        {
            for (int i = 0; i < WoundStains.MaxPerActor + 3; ++i) Hit();
            Assert.AreEqual(WoundStains.MaxPerActor, stains.PatchCount);
            Assert.AreEqual(WoundStains.MaxPerActor + 1, body.GetComponentsInChildren<Renderer>().Length);
            target.Reset();
            Assert.AreEqual(0, stains.PatchCount);
            alive = false;
            Hit();
            Assert.AreEqual(1, stains.PatchCount);
            target.Dispose();
            Assert.AreEqual(0, stains.PatchCount);
            wounds.Player.Hit(20, Vector3.zero, null);
            Assert.Greater(stains.PlayerStain, 0);
            stains.Intensity = 0;
            stains.Intensity = 1;
            wounds.Tick(1);
            Assert.AreEqual(0, stains.PlayerStain);
            wounds.Player.Hit(20, Vector3.zero, null);
            Assert.Greater(stains.PlayerStain, 0);
            wounds.ResetAll();
            Assert.AreEqual(0, stains.PlayerStain);
            stains.Unbind();
            wounds.Player.Hit(20, Vector3.zero, null);
            Assert.AreEqual(0, stains.PlayerStain);
        }

        [Test]
        public void NeverAttachToHiddenSkinOpacityOrRemotePoint()
        {
            skin.enabled = false;
            Hit();
            skin.enabled = true;
            fabric.name = "m158_opacity";
            Hit();
            fabric.name = "Test fabric";
            target.Hit(12, Vector3.right * 3, "torso");
            Assert.AreEqual(0, stains.PatchCount);
            Assert.AreEqual(3, stains.MissedHits);
            Hit();
            Assert.AreEqual(1, stains.PatchCount);
            var mark = body.transform.Find("Wound stain").GetComponent<Renderer>();
            float before = Dye(mark).x;
            target.Hit(12, Vector3.left * 5, "torso");
            wounds.Tick(1);
            Assert.AreEqual(before, Dye(mark).x);
        }

        [Test]
        public void NonReadableSkinUsesPoseSnapshot()
        {
            mesh.UploadMeshData(true);
            Hit();
            Assert.AreEqual(1, stains.PatchCount);
            Assert.IsNotNull(body.transform.Find("Wound stain").GetComponent<MeshFilter>());
            Assert.IsFalse(mesh.isReadable);
        }
    }
}
