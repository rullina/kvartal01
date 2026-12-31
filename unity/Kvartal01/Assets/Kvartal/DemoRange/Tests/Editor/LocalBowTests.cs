using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Kvartal.DemoRange.Tests
{
    public sealed class LocalBowTests
    {
        [Test]
        public void MissingBowLooksUpOnceAndUsesFallback()
        {
            var camera = new GameObject("Bow fixture").AddComponent<Camera>();
            int count = 0;
            var view = new ArcheryView(camera, () => null, () => { count++; return null; });
            try
            {
                view.Present(true, false, 0, false, -1, false);
                Assert.AreEqual(0, count);
                view.Present(false, false, 0, true, -1, false);
                view.Hide();
                view.Present(false, true, 1, true, -1, false);
                Assert.AreEqual(1, count);
                Assert.IsTrue(camera.transform.Find("Archery/Grip/Recurve").gameObject.activeInHierarchy);
            }
            finally
            {
                view.Dispose();
                Object.DestroyImmediate(camera.gameObject);
            }
        }

        [Test]
        public void StagedRigBendsWithOneHeldArrowAndExcludesCrossbow()
        {
            var art = Resources.Load<LocalBowArt>(LocalBowArt.Key);
            if (!art) Assert.Ignore("Requires LocalBowBuilder.Build after Survival staging.");
            Assert.IsTrue(art.Valid());
            var camera = new GameObject("Bow fixture").AddComponent<Camera>();
            camera.enabled = false;
            camera.nearClipPlane = .015f;
            var view = new ArcheryView(camera);
            try
            {
                view.Present(false, false, 0, true, -1, false, .1f);
                var pivot = camera.transform.Find("Archery/Survival bow");
                Assert.IsTrue(pivot && view.Visible);
                var children = pivot.GetComponentsInChildren<Transform>(true);
                var cord = children.Single(t => t.name == "String");
                var bow = children.Single(t => t.name == "BowBase");
                var held = children.Single(t => t.name == "Held wooden arrow");
                Assert.AreEqual("Arrow", held.parent.name);
                var skins = pivot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                Assert.AreEqual(4, skins.Length);
                Assert.AreEqual(2, skins.Count(s => s.enabled && s.sharedMaterial == art.arms));
                Assert.IsFalse(skins.Single(s => s.name == "ArrowProxy").enabled);
                Assert.AreEqual(1, pivot.GetComponentsInChildren<MeshRenderer>(true).Length);
                Assert.AreEqual(1, camera.GetComponentsInChildren<Camera>(true).Length);
                Assert.IsEmpty(pivot.GetComponentsInChildren<AudioListener>(true));
                Assert.IsEmpty(pivot.GetComponentsInChildren<Collider>(true));
                Assert.IsEmpty(pivot.GetComponentsInChildren<MonoBehaviour>(true));
                Assert.IsTrue(pivot.GetComponentsInChildren<Animator>(true).All(a => !a.enabled));
                float Span() => Vector3.Distance(pivot.InverseTransformPoint(cord.position),
                    pivot.InverseTransformPoint(bow.position));
                float rest = Span();
                view.Present(false, true, .5f, true, -1, false, .02f);
                view.Present(false, true, .5f, true, -1, false, .1f);
                float half = Span();
                view.Present(false, true, 1, true, -1, false, .1f);
                Assert.Greater(half, rest + .05f);
                Assert.Greater(Span(), half + .05f);
                Assert.IsTrue(held.GetComponent<MeshRenderer>().enabled);
                view.Present(false, true, 0, true, -1, true, .01f);
                Assert.IsFalse(held.GetComponent<MeshRenderer>().enabled);
                view.Present(true, false, 0, true, -1, false, .1f);
                Assert.IsFalse(pivot.gameObject.activeInHierarchy);
                view.Present(false, false, 0, false, -1, false, .1f);
                Assert.IsFalse(held.GetComponent<MeshRenderer>().enabled);
                var other = camera.transform.Find("Local crossbow");
                if (other) Assert.IsFalse(other.gameObject.activeSelf);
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
