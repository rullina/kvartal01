using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Kvartal.DemoRange.Tests
{
    public sealed class LocalCrossbowTests
    {
        [Test]
        public void MissingArtResolvesOnlyOnceAndOnlyForSlotFive()
        {
            var camera = new GameObject("Host").AddComponent<Camera>();
            int loads = 0;
            var view = new ArcheryView(camera, () => { loads++; return null; });
            try
            {
                view.Present(false, false, 0, true, -1, false);
                Assert.AreEqual(0, loads);
                view.Present(true, false, 0, false, -1, false);
                view.Hide();
                view.Present(true, true, 0, true, -1, false);
                Assert.AreEqual(1, loads);
                Assert.IsTrue(camera.transform.Find("Archery/Grip/Crossbow").gameObject.activeInHierarchy);
            }
            finally
            {
                view.Dispose();
                Object.DestroyImmediate(camera.gameObject);
            }
        }

        [Test]
        public void StagedModelUsesOneBoltAndExcludesFallbackAndForeignComponents()
        {
            var art = Resources.Load<LocalCrossbowArt>(LocalCrossbowArt.Key);
            if (!art) Assert.Ignore("Requires the optional local crossbow staging command.");
            Assert.IsTrue(art.Valid());
            Assert.IsTrue(art.clips.All(pair => pair.weapon.legacy && pair.arms.legacy));
            var camera = new GameObject("Host").AddComponent<Camera>();
            var view = new ArcheryView(camera);
            try
            {
                view.Present(true, false, 0, false, -1, false, .1f);
                var root = camera.transform.Find("Local crossbow");
                Assert.IsTrue(root && view.Visible);
                Assert.AreEqual(1, camera.transform.childCount);
                Assert.AreEqual(1, camera.GetComponentsInChildren<Camera>(true).Length);
                Assert.IsEmpty(root.GetComponentsInChildren<Collider>(true));
                Assert.IsEmpty(root.GetComponentsInChildren<AudioListener>(true));
                Assert.IsEmpty(root.GetComponentsInChildren<MonoBehaviour>(true));
                var renderers = root.GetComponentsInChildren<Renderer>(true);
                var bolt = renderers.Single(r => r.name == "Crossbow_Arrow");
                Assert.AreEqual(4, renderers.Length);
                Assert.IsTrue(renderers.All(r => r is SkinnedMeshRenderer));
                Assert.IsTrue(root.GetComponentsInChildren<Animator>(true).All(a => !a.enabled));
                Assert.IsFalse(bolt.enabled);
                Assert.AreEqual(2, renderers.Count(r => r.sharedMaterial == art.fabric));
                view.Present(true, false, 0, false, art.reveal, false, .1f);
                Assert.IsTrue(bolt.enabled);
                view.Present(true, true, 0, true, -1, false, .2f);
                Assert.IsTrue(bolt.enabled);
                view.Present(true, true, 0, false, -1, true, .01f);
                Assert.IsFalse(bolt.enabled);
                view.Present(false, false, 0, true, -1, false, .1f);
                Assert.IsFalse(root.gameObject.activeSelf);
                view.Present(true, false, 0, false, -1, false, .1f);
                Assert.IsFalse(camera.transform.Find("Archery").gameObject.activeSelf);
                view.Hide();
                Assert.IsFalse(view.Visible);
                view.Dispose();
                Assert.AreEqual(0, camera.transform.childCount);
            }
            finally
            {
                view.Dispose();
                Object.DestroyImmediate(camera.gameObject);
            }
        }
    }
}
