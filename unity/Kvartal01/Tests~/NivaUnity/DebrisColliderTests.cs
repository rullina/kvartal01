using Kvartal.Vehicles.Niva.UnityAdapters;
using UnityEngine;
using Xunit;
using NumVec3 = System.Numerics.Vector3;

namespace Kvartal.Vehicles.Niva.Tests
{
    public class DebrisColliderTests
    {
        static BoxCollider Detach(Transform part, Renderer renderer)
        {
            var host = new UnityNivaDamageBehaviour();
            var rig = new NivaRig();
            var panel = new UnityNivaPanelPart(part, renderer);
            rig.Movables[part.gameObject.name] = panel;
            host.Bind(rig);
            var debris = (GameObject)host.SpawnDebris(part.gameObject.name, panel.GlobalTransform, NumVec3.UnitY, 1, 1);
            return debris.GetComponent<BoxCollider>();
        }

        [Theory]
        [InlineData("FrontBumper", 1.6355f, 0.1207f, 0.2881f, 0f, 0f)]
        [InlineData("MirrorL", 0.2326f, 0.2714f, 0.1159f, -0.1163f, 0.058f)]
        public void Quarter_turn_keeps_mesh_axes_and_center_relative_to_the_part_pivot(
            string name, float x, float y, float z, float cx, float cz)
        {
            var node = new GameObject(name);
            node.transform.position = new Vector3(12, 2, -4);
            node.transform.right = new Vector3(0, 0, -1);
            node.transform.forward = Vector3.right;
            var renderer = node.AddComponent<Renderer>();
            renderer.localBounds = new Bounds(new Vector3(cx, 0, cz), new Vector3(x, y, z));
            renderer.bounds = new Bounds(new Vector3(12 + cz, 2, -4 - cx), new Vector3(z, y, x));

            var box = Detach(node.transform, renderer);

            Assert.Equal(node.transform.position, box.transform.position);
            Assert.Equal(renderer.localBounds.center, box.center);
            Assert.Equal(renderer.localBounds.size, box.size);
        }

        [Fact]
        public void Detached_mesh_and_box_share_the_inherited_scale_once()
        {
            var node = new GameObject("MirrorR");
            node.transform.lossyScale = new Vector3(2, 1, 0.5f);
            var renderer = node.AddComponent<Renderer>();
            renderer.localBounds = new Bounds(new Vector3(0.1f, 0, 0), new Vector3(0.2f, 0.3f, 0.1f));
            renderer.bounds = new Bounds(new Vector3(0.2f, 0, 0), new Vector3(0.4f, 0.3f, 0.05f));

            var box = Detach(node.transform, renderer);

            Assert.Equal(node.transform.lossyScale, box.transform.localScale);
            Assert.Equal(renderer.localBounds.center, box.center);
            Assert.Equal(renderer.localBounds.size, box.size);
        }

        [Fact]
        public void Separate_renderer_bounds_are_relative_to_the_part()
        {
            var part = new GameObject("RearBumper").transform;
            part.position = new Vector3(10, 0, 4);
            part.right = new Vector3(0, 0, -1);
            part.forward = Vector3.right;
            var renderer = new GameObject("Mesh").AddComponent<Renderer>();
            renderer.transform.position = new Vector3(11, 1, 4);
            renderer.transform.lossyScale = new Vector3(2, 1, 1);
            renderer.localBounds = new Bounds(new Vector3(0.25f, 0, 0), new Vector3(1, 0.5f, 0.25f));
            renderer.bounds = new Bounds(new Vector3(11.5f, 1, 4), new Vector3(2, 0.5f, 0.25f));

            var box = Detach(part, renderer);

            Assert.Equal(new Vector3(0, 1, 1.5f), box.center);
            Assert.Equal(new Vector3(0.25f, 0.5f, 2), box.size);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Missing_or_tiny_renderer_keeps_the_centered_default_box(bool tiny)
        {
            var node = new GameObject("FrontBumper");
            Renderer renderer = null;
            if (tiny)
            {
                renderer = node.AddComponent<Renderer>();
                renderer.localBounds = renderer.bounds = new Bounds(Vector3.right, new Vector3(0.001f, 0.002f, 0.003f));
            }

            var box = Detach(node.transform, renderer);

            Assert.Equal(Vector3.zero, box.center);
            Assert.Equal(new Vector3(0.45f, 0.25f, 0.35f), box.size);
        }
    }
}
