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
        public void SplintersUseTheCurrentCratePoseAndTheSameBoundedPool()
        {
            var crate = new GameObject("Moved crate").AddComponent<BoxCollider>();
            crate.transform.SetParent(root.transform, false);
            crate.transform.SetPositionAndRotation(new Vector3(8, 3, -5), Quaternion.Euler(10, 90, 15));
            crate.center = new Vector3(.1f, 0, .03f);
            crate.size = new Vector3(.54f, .52f, .42f);
            for (int i = 0; i < 9; i++)
                debris.Splinter(crate, Vector3.right, Vector3.forward, surface);
            var pool = root.GetComponentsInChildren<ParticleSystem>();
            Assert.AreEqual(4, pool.Length);
            Assert.AreEqual(24, pool.Sum(b => b.particleCount));
            Assert.AreEqual(1, root.GetComponentsInChildren<Collider>().Length);
            var pieces = new ParticleSystem.Particle[6];
            Assert.AreEqual(6, pool[0].GetParticles(pieces));
            var mean = Vector3.zero;
            foreach (var piece in pieces)
            {
                var local = crate.transform.InverseTransformPoint(piece.position) - crate.center;
                Assert.That(Mathf.Abs(local.x), Is.EqualTo(crate.size.x * .23f).Within(.001f));
                Assert.That(piece.startSize3D.x, Is.GreaterThan(piece.startSize3D.y * 3));
                mean += piece.velocity;
            }
            Assert.Less(Vector3.Distance(mean / 6, new Vector3(1, 1, 1.5f)), .001f);
            debris.Clear();
            Assert.AreEqual(0, pool.Sum(b => b.particleCount));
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
