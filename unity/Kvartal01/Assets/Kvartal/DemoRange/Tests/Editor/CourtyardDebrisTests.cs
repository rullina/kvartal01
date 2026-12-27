using System.Linq;
using Kvartal.Contracts;
using NUnit.Framework;
using UnityEngine;

namespace Kvartal.DemoRange.Tests
{
    public sealed class CourtyardDebrisTests
    {
        CourtyardDebris debris;
        GameObject root;
        Material surface;

        [SetUp]
        public void Create()
        {
            root = new GameObject("Debris test");
            debris = root.AddComponent<CourtyardDebris>();
            surface = new Material(Shader.Find("Hidden/Internal-Colored"));
        }

        [TearDown]
        public void Dispose()
        {
            // EditMode can skip OnDestroy for a component that never entered play.
            var mesh = root.GetComponentInChildren<ParticleSystemRenderer>()?.mesh;
            Object.DestroyImmediate(root);
            if (mesh) Object.DestroyImmediate(mesh);
            Object.DestroyImmediate(surface);
        }

        [Test]
        public void RecyclesOldestWithoutAddingBlockingBodiesOrCloningMaterials()
        {
            for (int i = 0; i < 24; i++)
                debris.Burst(Vector3.right * i, Vector3.forward, surface, true);

            var bursts = root.GetComponentsInChildren<ParticleSystem>();
            Assert.AreEqual(4, bursts.Length);
            Assert.AreEqual(48, bursts.Sum(b => b.particleCount));
            CollectionAssert.AreEquivalent(new[] { 20f, 21f, 22f, 23f }, bursts.Select(b => b.transform.position.x));
            Assert.IsEmpty(root.GetComponentsInChildren<Collider>());
            Assert.IsEmpty(root.GetComponentsInChildren<Rigidbody>());
            foreach (var burst in bursts)
            {
                Assert.AreSame(surface, burst.GetComponent<ParticleSystemRenderer>().sharedMaterial);
                Assert.AreEqual(CollisionLayers.ToUnityMask(LayerMasks.WorldOnly), burst.collision.collidesWith.value);
                Assert.AreEqual(0f, burst.collision.colliderForce);
                Assert.Less(burst.main.startSizeZ.constantMax, .02f);
            }
        }

        [Test]
        public void ClearReusesTheFirstBurstAndChipsExpireInScaledTime()
        {
            debris.Burst(Vector3.zero, Vector3.zero, surface, true);
            var first = root.GetComponentInChildren<ParticleSystem>();
            Assert.AreEqual(12, first.particleCount);
            debris.Clear();
            Assert.AreEqual(0, first.particleCount);

            debris.Burst(Vector3.up, Vector3.down, surface, false);
            Assert.AreEqual(8, first.particleCount);
            Assert.Greater(first.main.startSizeZ.constantMin, .02f);
            Assert.False(first.main.useUnscaledTime);
            Assert.AreEqual(ParticleSystemCullingMode.AlwaysSimulate, first.main.cullingMode);
            first.Simulate(1.3f, false, false);
            Assert.AreEqual(0, first.particleCount);
        }
    }
}
