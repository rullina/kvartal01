using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Kvartal.Game.Tests
{
    public sealed class CourtyardSurfacesTests
    {
        readonly List<Material> sources = new();
        Transform root, yard;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("Course").transform;
            yard = Child(root, "DemoYard");
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(root.gameObject);
            foreach (var source in sources) Object.DestroyImmediate(source);
            sources.Clear();
        }

        static Transform Child(Transform parent, string name)
        {
            Transform child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        Material Source(string name)
        {
            var source = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            source.SetColor("_BaseColor", new Color(.8f, .75f, .7f, .9f));
            source.SetFloat("_Smoothness", .7f);
            sources.Add(source);
            return source;
        }

        static MeshRenderer Surface(Transform parent, string name, params Material[] slots)
        {
            var renderer = Child(parent, name).gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = slots;
            return renderer;
        }

        [Test]
        public void RoadAndPathShareOneCopyAcrossSwitchesAndRestoreOnTeardown()
        {
            var asphalt = Source("asphalt");
            var paving = Source("Paving");
            asphalt.SetTexture("_BaseMap", Texture2D.whiteTexture);
            Color original = asphalt.GetColor("_BaseColor");
            var road = Surface(root, "Courtyard", asphalt);
            var path = Surface(yard, "Entrance path and driveway", paving, asphalt);
            var school = Child(yard, "School");
            var wall = Surface(school, "Walls and floor", paving);
            using var surfaces = new CourtyardSurfaces(yard);
            surfaces.Apply(false);
            var copy = road.sharedMaterial;
            Assert.AreNotSame(asphalt, copy);
            Assert.AreSame(copy, path.sharedMaterials[1]);
            Assert.AreNotSame(paving, wall.sharedMaterial);
            Assert.AreSame(path.sharedMaterials[0], wall.sharedMaterial);
            Assert.AreSame(Texture2D.whiteTexture, copy.GetTexture("_BaseMap"));
            Assert.Less(copy.GetFloat("_Smoothness"), asphalt.GetFloat("_Smoothness"));
            Color day = copy.GetColor("_BaseColor");
            Assert.AreEqual(original.a, day.a);
            for (int i = 0; i < 10; i++)
            {
                surfaces.Apply(true);
                Assert.AreNotEqual(day, copy.GetColor("_BaseColor"));
                surfaces.Apply(false);
                Assert.AreEqual(day, copy.GetColor("_BaseColor"));
                Assert.AreSame(copy, road.sharedMaterial);
            }
            Assert.AreEqual(original, asphalt.GetColor("_BaseColor"));
            Assert.AreEqual(.7f, asphalt.GetFloat("_Smoothness"));
            surfaces.Dispose();
            Assert.IsTrue(copy == null);
            Assert.AreSame(asphalt, road.sharedMaterial);
            CollectionAssert.AreEqual(new[] { paving, asphalt }, path.sharedMaterials);
            Assert.AreSame(paving, wall.sharedMaterial);
        }

        [Test]
        public void DoorAndApartmentsKeepSignGlassCutoutsAndOtherRenderersIntact()
        {
            var school = Child(yard, "School");
            var door = Child(school, "Door 203");
            var frame = Source("Classroom frame");
            var sign = Source("Classroom plaque");
            var entry = Surface(door, "Frame and sign", frame, sign);
            var paint = Source("Old paint");
            var crate = Surface(school, "Movable crate", paint);
            var curtains = Source("Curtains");
            var other = Surface(root, "Panels, balconies and roof", curtains);
            var glass = Source("Glass");
            var transparent = Source("Curtains");
            transparent.SetFloat("_Surface", 1);
            var cutout = Source("Warm panels");
            cutout.SetFloat("_AlphaClip", 1);
            var wing = Child(Child(yard, "District"), "North wing");
            var facade = Surface(wing, "Panels, balconies and roof", curtains, glass, transparent, cutout);
            using var surfaces = new CourtyardSurfaces(yard);
            surfaces.Apply(false);
            Color day = facade.sharedMaterial.GetColor("_BaseColor");
            surfaces.Apply(true);
            Assert.Greater(facade.sharedMaterial.GetColor("_BaseColor").r, day.r);
            Assert.AreSame(glass, facade.sharedMaterials[1]);
            Assert.AreSame(transparent, facade.sharedMaterials[2]);
            Assert.AreSame(cutout, facade.sharedMaterials[3]);
            Assert.AreSame(curtains, other.sharedMaterial);
            Assert.AreNotSame(frame, entry.sharedMaterial);
            Assert.AreSame(sign, entry.sharedMaterials[1]);
            Assert.AreSame(paint, crate.sharedMaterial);
        }

        [Test]
        public void ReplacedSlotsAndDestroyedRenderersSurviveSwitchAndDispose()
        {
            var brick = Source("Brick");
            var paint = Source("Old paint");
            var school = Child(yard, "School");
            var wall = Surface(school, "Walls and floor", brick, paint);
            var sections = Child(school, "Marked sections");
            var pier = Surface(Child(sections, "Entrance bay 1"), "Brickwork", brick);
            var mark = Surface(sections, "Mark", paint);
            pier.gameObject.SetActive(false);
            var road = Surface(root, "Courtyard", Source("asphalt"));
            using var surfaces = new CourtyardSurfaces(yard);
            surfaces.Apply(false);
            Assert.AreNotSame(brick, wall.sharedMaterial);
            Assert.AreSame(wall.sharedMaterial, pier.sharedMaterial);
            Assert.AreSame(paint, mark.sharedMaterial);
            var replacement = Source("Replacement");
            wall.sharedMaterials = new[] { replacement, wall.sharedMaterials[1] };
            Object.DestroyImmediate(road.gameObject);
            surfaces.Apply(true);
            surfaces.Dispose();
            surfaces.Dispose();
            Assert.AreSame(brick, pier.sharedMaterial);
            CollectionAssert.AreEqual(new[] { replacement, paint }, wall.sharedMaterials);
        }
    }
}
