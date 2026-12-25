using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Kvartal.DemoCompare.ActorView.Tests
{
    public sealed class SkinHitTests
    {
        GameObject parent;
        ArsaModelView view;
        SkinnedMeshRenderer renderer;

        [SetUp]
        public void Fit()
        {
            parent = new GameObject("Skin hit fixture");
            var prefab = Resources.Load<GameObject>("DemoCompareModels/Tactical");
            Assert.NotNull(prefab);
            var rest = Enumerable.Range(0, NativePoseMap.Count(PoseSource.Open))
                .Select(id => new PartPose(id, new Vector3(0f, .1f * id, 0f), Quaternion.identity)).ToArray();
            view = new ArsaModelView(prefab, parent.transform, PoseSource.Open, rest, Vector3.zero, true);
            renderer = parent.GetComponentInChildren<SkinnedMeshRenderer>();
        }

        [TearDown]
        public void Destroy() => Object.DestroyImmediate(parent);

        Vector3 Bone(string name) => renderer.bones.Single(t => t.name == "Arsa_" + name).position;

        bool Front(Vector3 target, out SkinHit hit) =>
            view.TrySkin(new Vector3(target.x, target.y, 3f), Vector3.back, 6f, out hit);

        [Test]
        public void ChestIsPlateFromTheFrontAndSoftArmorFromBehind()
        {
            var chest = Bone("Chest");
            Assert.True(Front(chest, out var front));
            Assert.That(front.Zone, Is.EqualTo(HitZone.Plate));
            Assert.That(front.Part, Is.EqualTo(view.PlatePart));
            Assert.True(view.TrySkin(new Vector3(chest.x, chest.y, -3f), Vector3.forward, 6f, out var back));
            Assert.That(back.Zone, Is.EqualTo(HitZone.SoftArmor));
        }

        [Test]
        public void ABadgeOnTheArmourIsNotAnOpenPart()
        {
            var mesh = renderer.sharedMesh;
            int badge = System.Array.FindIndex(renderer.sharedMaterials, m => m.name.Contains("_Decals"));
            Assert.That(badge, Is.GreaterThanOrEqualTo(0));
            var baked = new Mesh();
            try
            {
                renderer.BakeMesh(baked, true);
                var vertices = baked.vertices.Select(renderer.transform.TransformPoint).ToArray();
                var triangles = mesh.GetTriangles(badge);
                // The front-most badge triangle is the lettering on the chest.
                var centre = Enumerable.Range(0, triangles.Length / 3)
                    .Select(t => (vertices[triangles[t * 3]] + vertices[triangles[t * 3 + 1]] + vertices[triangles[t * 3 + 2]]) / 3f)
                    .OrderByDescending(p => p.z).First();
                Assert.True(Front(centre, out var hit));
                Assert.That(hit.Zone, Is.Not.EqualTo(HitZone.Open));
            }
            finally { Object.DestroyImmediate(baked); }
        }

        [Test]
        public void ShirtUsesFilledTextureCoordinates()
        {
            var mesh = renderer.sharedMesh;
            int shirt = System.Array.FindIndex(renderer.sharedMaterials, m => m.name.Contains("_Shirt6"));
            Assert.That(shirt, Is.GreaterThanOrEqualTo(0));
            var uv = mesh.uv;
            Assert.True(mesh.GetTriangles(shirt).Any(i => uv[i] != Vector2.zero),
                "The shirt would draw as one flat colour.");
        }

        [Test]
        public void WoundPatchSitsOnTheStruckSkin()
        {
            var chest = Bone("Chest");
            Assert.True(view.TrySkin(new Vector3(chest.x, chest.y, -3f), Vector3.forward, 6f, out var hit));
            var material = WoundArt.Material(WoundArt.Texture());
            var patch = view.Patch(hit, hit.Normal, .08f, material);
            Assert.NotNull(patch);
            var baked = new Mesh();
            try
            {
                patch.BakeMesh(baked, true);
                float nearest = baked.vertices.Min(v => Vector3.Distance(patch.transform.TransformPoint(v), hit.Point));
                Assert.That(nearest, Is.LessThan(.08f));
                Assert.That(baked.vertices.All(v => Vector3.Distance(patch.transform.TransformPoint(v), hit.Point) < .35f), Is.True);
            }
            finally
            {
                Object.DestroyImmediate(baked);
                Object.DestroyImmediate(patch.sharedMesh);
                Object.DestroyImmediate(material);
            }
        }

        [Test]
        public void ShotRegistersAtTheVisibleEdgeAndMissesBesideIt()
        {
            var baked = new Mesh();
            try
            {
                renderer.BakeMesh(baked, true);
                var vertices = baked.vertices.Select(renderer.transform.TransformPoint).ToArray();
                var triangles = baked.triangles;
                int widest = Enumerable.Range(0, vertices.Length).OrderByDescending(i => vertices[i].x).First();
                int corner = System.Array.IndexOf(triangles, widest);
                int first = corner - corner % 3;
                var centre = (vertices[triangles[first]] + vertices[triangles[first + 1]] + vertices[triangles[first + 2]]) / 3f;
                var edge = Vector3.Lerp(vertices[widest], centre, .05f);
                Assert.True(Front(edge, out _), "A ray just inside the outermost visible point must register.");
                Assert.False(Front(vertices[widest] + Vector3.right * .01f, out _), "A ray beside the body must miss.");
            }
            finally { Object.DestroyImmediate(baked); }
        }
    }
}
