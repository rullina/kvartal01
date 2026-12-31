using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using NUnit.Framework;
using UnityEngine;

namespace Kvartal.DemoPistol.Editor.Tests
{
    public sealed class D1KnifeImpactTests
    {
        [TestCase("arrow", SurfaceKinds.Wood)]
        [TestCase("bolt", SurfaceKinds.Wood)]
        [TestCase("arrow", SurfaceKinds.Metal)]
        [TestCase("pistol", SurfaceKinds.Wood)]
        public void MissingArcheryClipsKeepOneNormalSurfaceCue(string source, string surface)
        {
            var previous = Services.Sfx;
            var recorder = new GameObject("Impact recorder");
            try
            {
                recorder.SetActive(false);
                var audio = recorder.AddComponent<D1BenchAudio>();
                Services.Install(audio);
                D1Impact.PlayContact(new BulletHitInfo { Source = source }, surface);
                Assert.AreEqual(1, audio.Impacts);
                Assert.AreEqual(surface, audio.LastSurface);
            }
            finally
            {
                Services.Install(previous);
                Object.DestroyImmediate(recorder);
            }
        }

        [Test]
        public void KnifeContactPreservesHitsAndDamageWithoutBulletEffects()
        {
            var previous = Services.Sfx;
            var host = new GameObject("Knife impact test");
            var recorder = new GameObject("Impact recorder");
            try
            {
                recorder.SetActive(false);
                var audio = recorder.AddComponent<D1BenchAudio>();
                Services.Install(audio);
                var effects = host.AddComponent<D1Impact>();
                var simulation = new BulletSimulator();
                simulation.SurfaceImpact += effects.Show;
                BulletHitInfo contact = null;
                simulation.HitLanded += hit => contact = hit;

                simulation.Impact(default, Vec3.Zero, D1Loop.TargetDamage, "knife");
                Assert.IsNotNull(contact);
                Assert.AreEqual("knife", contact.Source);
                Assert.AreEqual(0, audio.Impacts);
                Assert.AreEqual(0, host.transform.childCount);

                // Handled range targets request effects directly instead of raising SurfaceImpact.
                var target = host.AddComponent<D1Target>();
                Assert.IsTrue(target.BulletHit(contact));
                Assert.AreEqual(1, target.Hits);
                Assert.AreEqual(D1Target.MaxHealth - D1Loop.TargetDamage, target.Health);
                effects.Show(contact, SurfaceKinds.Metal, false);
                Assert.AreEqual(0, audio.Impacts);
                Assert.AreEqual(0, host.transform.childCount);
            }
            finally
            {
                Services.Install(previous);
                Object.DestroyImmediate(recorder);
                Object.DestroyImmediate(host);
            }
        }
    }
}
