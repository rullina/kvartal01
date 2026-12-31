using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Kvartal.DemoRange.Tests
{
    public sealed class ArcheryViewTests
    {
        Camera camera;
        ArcheryView view;
        Transform Grip => camera.transform.Find("Archery/Grip");

        [SetUp]
        public void SetUp()
        {
            camera = new GameObject("Archery test").AddComponent<Camera>();
            camera.enabled = false;
            camera.nearClipPlane = .015f;
            view = new ArcheryView(camera, () => null);
        }

        [TearDown]
        public void TearDown()
        {
            view.Dispose();
            Object.DestroyImmediate(camera.gameObject);
        }

        [Test]
        public void OneRigOwnsTheMeshesAndReleasesThemOnDispose()
        {
            Assert.IsFalse(view.Visible);
            view.Present(false, false, 0, true, -1, false);
            Assert.IsTrue(view.Visible);
            Assert.AreEqual(1, camera.GetComponentsInChildren<Camera>(true).Length);
            Assert.IsEmpty(camera.GetComponentsInChildren<AudioListener>(true));
            Assert.IsEmpty(camera.GetComponentsInChildren<Collider>(true));
            var parts = Grip.GetComponentsInChildren<MeshFilter>(true);
            var materials = Grip.GetComponentsInChildren<Renderer>(true).Select(r => r.sharedMaterial).Distinct().ToArray();
            Assert.AreEqual(1, materials.Length);
            Assert.AreEqual("Kvartal/ArcherySurface", materials[0].shader.name);
            var initial = parts.Select(p => p.sharedMesh).Distinct().ToArray();
            Assert.Less(initial.Sum(mesh => mesh.vertexCount), 16000);
            view.Hide();
            Assert.IsFalse(view.Visible);
            view.Present(true, false, 0, false, -1, false);
            Assert.AreEqual(1, camera.transform.childCount);
            var limb = Grip.Find("Limb A").GetComponent<MeshFilter>().sharedMesh;
            view.Dispose();
            Assert.IsFalse(view.Visible);
            Assert.AreEqual(0, camera.transform.childCount);
            Assert.IsTrue(initial.All(mesh => !mesh) && !limb && !materials[0]);
        }

        [Test]
        public void BowFinishSticksToTheLimbAndLeavesCrossbowUnchanged()
        {
            view.Present(false, false, 0, true, -1, false, .16f);
            var material = Grip.Find("Recurve").GetComponent<Renderer>().sharedMaterial;
            Assert.AreEqual("wood_birch_worn_albedo", material.GetTexture("_Birch").name);
            Assert.AreEqual("wood_birch_worn_roughness", material.GetTexture("_Roughness").name);
            Assert.AreEqual(1f, material.GetFloat("_BowFinish"));
            Vector4[] Finish(string part)
            {
                var mesh = Grip.Find(part).GetComponent<MeshFilter>().sharedMesh;
                var values = new System.Collections.Generic.List<Vector4>();
                mesh.GetUVs(0, values);
                Assert.AreEqual(mesh.vertexCount, values.Count);
                return values.ToArray();
            }
            Assert.IsTrue(Finish("Recurve").Any(v => v.z > .5f));
            foreach (string part in new[] { "Draw", "Support", "Left sleeve", "Right sleeve" })
                Assert.IsTrue(Finish(part).Any(v => v.w > 0), part);
            var relaxed = Finish("Limb A");
            Assert.IsTrue(relaxed.Any(v => v.z > 0));
            view.Present(false, true, 1, true, -1, false, .16f);
            CollectionAssert.AreEqual(relaxed, Finish("Limb A"));
            view.Present(true, false, 0, true, -1, false, .16f);
            Assert.AreEqual(0f, material.GetFloat("_BowFinish"));
            view.Present(false, false, 0, true, -1, false, .16f);
            Assert.AreEqual(1f, material.GetFloat("_BowFinish"));
            Assert.AreEqual(0f, Resources.Load<Material>("ArcheryFinish").GetFloat("_BowFinish"));
        }

        [Test]
        public void StringClearsReticleAndDrawingHandStaysBeyondNearPlane()
        {
            foreach (bool aiming in new[] { false, true })
            {
                view.Hide();
                for (int step = 0; step <= 20; step++)
                {
                    view.Present(false, aiming, step / 20f, true, -1, false, .16f);
                    var cord = Grip.Find("String A");
                    var start = camera.WorldToViewportPoint(cord.position);
                    var end = camera.WorldToViewportPoint(cord.TransformPoint(Vector3.forward));
                    float fraction = Mathf.InverseLerp(start.y, end.y, .5f);
                    Assert.Greater(Mathf.Lerp(start.x, end.x, fraction), .5f);
                }
                var hand = Grip.Find("Draw");
                var vertices = hand.GetComponent<MeshFilter>().sharedMesh.vertices;
                for (int i = 0; i <= 35; i++)
                {
                    view.Present(false, aiming, 0, true, -1, i == 0, .01f);
                    foreach (var v in vertices)
                        if (hand.TransformPoint(v).z <= camera.nearClipPlane)
                            Assert.Fail($"Hand clipped at {i * 10} ms after release.");
                }
            }
        }

        [Test]
        public void StringEndpointsTrackLimbAndNockAcrossSlots()
        {
            foreach (bool bolt in new[] { false, true })
            {
                view.Present(bolt, false, 0, false, -1, false);
                Assert.IsFalse(Grip.Find("Arrow").gameObject.activeSelf);
                Assert.IsFalse(Grip.Find("Bolt").gameObject.activeSelf);
                var leaf = Grip.Find("Limb A").GetComponent<MeshFilter>().sharedMesh;
                float span = leaf.bounds.max.y;
                view.Present(bolt, true, 1, true, -1, false);
                Assert.AreEqual(bolt, Grip.Find("Crossbow").gameObject.activeSelf);
                Assert.AreEqual(!bolt, Grip.Find("Recurve").gameObject.activeSelf);
                Assert.Less(leaf.bounds.max.y, span);
                var shaft = Grip.Find(bolt ? "Bolt" : "Arrow");
                Assert.IsTrue(shaft.gameObject.activeSelf);
                Assert.IsFalse(Grip.Find(bolt ? "Arrow" : "Bolt").gameObject.activeSelf);
                foreach (string suffix in new[] { " A", " B" })
                {
                    var cord = Grip.Find("String" + suffix);
                    var tip = Grip.Find("Limb" + suffix).TransformPoint(bolt ?
                        new Vector3(0,305,-205) : new Vector3(0,590,-325));
                    Assert.AreEqual(shaft.localPosition, cord.localPosition);
                    Assert.Less(Vector3.Distance(tip, cord.TransformPoint(Vector3.forward)), .0001f);
                }
                view.Present(bolt, true, 0, false, -1, true);
                Assert.IsFalse(shaft.gameObject.activeSelf);
                view.Hide();
            }
        }
    }
}
