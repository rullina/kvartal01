using System.Collections;
using System.Linq;
using Kvartal.School.FirePreview.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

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

        [UnityTest]
        public IEnumerator FireChangesTheRenderedWindowFromBothSides()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("The visual comparison requires a graphics device.");

            var previousPipeline = GraphicsSettings.defaultRenderPipeline;
            var previousQualityPipeline = QualitySettings.renderPipeline;
            var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
            var pipeline = UniversalRenderPipelineAsset.Create(renderer);
            var camera = preview.player.cam;
            camera.enabled = false;
            using var target = new RenderTarget(320, 180);
            try
            {
                GraphicsSettings.defaultRenderPipeline = pipeline;
                QualitySettings.renderPipeline = pipeline;
                yield return null;

                var request = new RenderPipeline.StandardRequest { destination = target.Texture };
                Assert.That(RenderPipeline.SupportsRenderRequest(camera, request), Is.True);
                var outside = new Vector3(-1.55f, 1.61f, -3.3f);
                var inside = new Vector3(.45f, 1.62f, 2.88f);
                var focus = new Vector3(-1.54f, 1.98f, .10f);
                var outsideBefore = target.Capture(camera, request, outside, focus);

                preview.SetElapsed(12f);
                foreach (var source in new[] { preview.floor, preview.wall, preview.ceiling, preview.window, preview.smoke })
                    source.Simulate(1.2f, withChildren: false, restart: true);

                var outsideAfter = target.Capture(camera, request, outside, focus);
                var smokeRenderer = preview.smoke.GetComponent<Renderer>();
                smokeRenderer.enabled = false;
                var outsideWithoutSmoke = target.Capture(camera, request, outside, focus);
                smokeRenderer.enabled = true;
                preview.window.GetComponent<Renderer>().enabled = false;
                var outsideWithoutWindowFlames = target.Capture(camera, request, outside, focus);
                var insideAfter = target.Capture(camera, request, inside, focus);
                smokeRenderer.enabled = false;
                var insideWithoutSmoke = target.Capture(camera, request, inside, focus);
                smokeRenderer.enabled = true;
                foreach (var source in new[] { preview.floor, preview.wall, preview.ceiling })
                    source.GetComponent<Renderer>().enabled = false;
                var insideWithoutRoomFlames = target.Capture(camera, request, inside, focus);
                int outsideWarm = WarmChanges(outsideWithoutWindowFlames, outsideAfter);
                int insideWarm = WarmChanges(insideWithoutRoomFlames, insideAfter);
                int smokePixels = DarkenedPixels(outsideWithoutSmoke, outsideAfter);
                int insideSmokePixels = DarkenedPixels(insideWithoutSmoke, insideAfter);
                Debug.Log($"KV-FIRE RENDER exteriorWarmPixels={outsideWarm} interiorWarmPixels={insideWarm} " +
                    $"smokePixels={smokePixels} interiorSmokePixels={insideSmokePixels}");
                Assert.That(outsideWarm, Is.GreaterThan(95), "Flames at the window from the courtyard");
                Assert.That(insideWarm, Is.GreaterThan(95), "Fire against the wall and ceiling indoors");
                Assert.That(smokePixels, Is.GreaterThan(30), "Smoke visible from the courtyard");
                Assert.That(insideSmokePixels, Is.GreaterThan(30), "Smoke visible from inside the room");

                preview.Restart();
                var outsideReset = target.Capture(camera, request, outside, focus);
                Assert.That(WarmChanges(outsideBefore, outsideReset), Is.LessThan(24), "Reset restores the starting frame");
            }
            finally
            {
                QualitySettings.renderPipeline = previousQualityPipeline;
                GraphicsSettings.defaultRenderPipeline = previousPipeline;
                Object.DestroyImmediate(pipeline);
                Object.DestroyImmediate(renderer);
            }
        }

        static int WarmChanges(Color32[] before, Color32[] after)
        {
            int count = 0;
            for (int i = 0; i < before.Length; ++i)
            {
                var pixel = after[i];
                if (pixel.r > before[i].r + 22 && pixel.r > pixel.b + 30 && pixel.g > pixel.b + 8)
                    ++count;
            }
            return count;
        }

        static int DarkenedPixels(Color32[] before, Color32[] after)
        {
            int count = 0;
            for (int i = 0; i < before.Length; ++i)
            {
                if (before[i].r > after[i].r + 10 && before[i].g > after[i].g + 10 && before[i].b > after[i].b + 10)
                    ++count;
            }
            return count;
        }

        sealed class RenderTarget : System.IDisposable
        {
            public RenderTexture Texture { get; }
            readonly Texture2D pixels;

            public RenderTarget(int width, int height)
            {
                Texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
                Texture.Create();
                pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
            }

            public Color32[] Capture(Camera camera, RenderPipeline.StandardRequest request, Vector3 eye, Vector3 focus)
            {
                camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(focus - eye));
                RenderTexture previousTarget = RenderTexture.active;
                try
                {
                    RenderPipeline.SubmitRenderRequest(camera, request);
                    RenderTexture.active = Texture;
                    pixels.ReadPixels(new Rect(0, 0, pixels.width, pixels.height), 0, 0);
                    return pixels.GetPixels32();
                }
                finally { RenderTexture.active = previousTarget; }
            }

            public void Dispose()
            {
                Object.DestroyImmediate(pixels);
                Object.DestroyImmediate(Texture);
            }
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
