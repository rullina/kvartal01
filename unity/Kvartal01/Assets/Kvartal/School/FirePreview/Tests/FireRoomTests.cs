using System.Linq;
using Kvartal.School.FirePreview.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kvartal.School.FirePreview.Tests
{
    public sealed class FireRoomTests
    {
        Scene previous;
        Scene scene;
        FireRoomPreview preview;

        [SetUp]
        public void OpenRoom()
        {
            previous = SceneManager.GetActiveScene();
            scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            preview = FireRoomBuilder.Populate(scene);
            Physics.SyncTransforms();
        }

        [TearDown]
        public void CloseRoom()
        {
            if (previous.IsValid()) SceneManager.SetActiveScene(previous);
            if (scene.IsValid()) EditorSceneManager.CloseScene(scene, true);
        }

        [Test]
        public void FireMovesUpToTheCeilingAndOutTheWindowThenResets()
        {
            Assert.That(preview.pane.activeSelf, Is.True);
            Assert.That(Rate(preview.floor), Is.Zero);
            var tint = new MaterialPropertyBlock();
            var surface = preview.scorchSurfaces[0];
            surface.GetPropertyBlock(tint);
            Color clean = tint.GetColor("_BaseColor");

            preview.SetElapsed(2f);
            Assert.That(Rate(preview.floor), Is.GreaterThan(0));
            Assert.That(Rate(preview.ceiling), Is.Zero);
            Assert.That(Rate(preview.window), Is.Zero);

            preview.SetElapsed(FireRoomPreview.WindowBreakTime - .1f);
            Assert.That(Rate(preview.ceiling), Is.GreaterThan(Rate(preview.floor)));
            Assert.That(preview.pane.GetComponent<Collider>().gameObject.activeInHierarchy, Is.True);

            preview.SetElapsed(12f);
            Assert.That(Rate(preview.ceiling), Is.GreaterThan(3 * Rate(preview.floor)));
            Assert.That(Rate(preview.window), Is.GreaterThan(0));
            Assert.That(Rate(preview.smoke), Is.GreaterThan(0));
            Assert.That(preview.pane.activeInHierarchy, Is.False);
            Assert.That(preview.fireLight.intensity, Is.GreaterThan(1));
            surface.GetPropertyBlock(tint);
            Assert.That(tint.GetColor("_BaseColor").grayscale, Is.LessThan(clean.grayscale));

            preview.Restart();
            Assert.That(preview.pane.activeInHierarchy, Is.True);
            Assert.That(Rate(preview.window), Is.Zero);
            Assert.That(Rate(preview.smoke), Is.Zero);
            Assert.That(preview.fireLight.intensity, Is.Zero);
            surface.GetPropertyBlock(tint);
            Assert.That(tint.GetColor("_BaseColor"), Is.EqualTo(clean));
        }

        [Test]
        public void PropagationAndWindowBreakLeaveTheDoorwayOpenInBothDirections()
        {
            Assert.That(IsBlocked(0f, -1.8f, Vector3.forward), Is.True, "The wall blocks the same probe");
            foreach (float stage in new[] { 0f, 4f, 12f })
            {
                preview.SetElapsed(stage);
                Physics.SyncTransforms();
                Assert.That(IsBlocked(1.45f, -1.8f, Vector3.forward), Is.False, "Entering at t=" + stage);
                Assert.That(IsBlocked(1.45f, 1.8f, Vector3.back), Is.False, "Exiting at t=" + stage);
            }
            preview.Restart();
            Physics.SyncTransforms();
            Assert.That(IsBlocked(1.45f, -1.8f, Vector3.forward), Is.False, "Entering after reset");
        }

        [Test]
        public void ConfiguredUnityEmittersProduceParticlesAndResetClearsThem()
        {
            preview.SetElapsed(12f);
            var sources = new[] { preview.floor, preview.wall, preview.ceiling, preview.window, preview.smoke };
            foreach (var source in sources)
            {
                var material = source.GetComponent<ParticleSystemRenderer>().sharedMaterial;
                Assert.That(material.shader.name, Is.EqualTo("Kvartal/Fire Room Sprite"), source.name);
                Assert.That(ShaderUtil.ShaderHasError(material.shader), Is.False, source.name);
                Assert.That(material.GetTexture("_BaseMap"), Is.Not.Null, source.name);
                source.Simulate(1.2f, withChildren: false, restart: true);
                Assert.That(source.particleCount, Is.GreaterThan(0), source.name);
            }

            preview.Restart();
            foreach (var source in sources) Assert.That(source.particleCount, Is.Zero, source.name);
        }

        bool IsBlocked(float x, float z, Vector3 direction)
        {
            var low = new Vector3(x, .42f, z);
            var high = new Vector3(x, 1.48f, z);
            return Physics.CapsuleCastAll(low, high, .32f, direction, 3.6f, ~0, QueryTriggerInteraction.Ignore)
                .Any(hit => hit.collider.gameObject.scene == scene);
        }

        static float Rate(ParticleSystem source) => source.emission.rateOverTime.constant;
    }
}
