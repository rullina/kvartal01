#if UNITY_EDITOR
using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Kvartal.Actors.Civilian.Tests
{
    sealed class CivilianEvidence : IDisposable
    {
        const int Width = 1100, Height = 720;
        readonly string directory;
        readonly Camera camera;
        readonly RenderTexture target;
        readonly Texture2D pixels;
        readonly Material floorMaterial;
        readonly RenderPipelineAsset previousPipeline;
        readonly UniversalRenderPipelineAsset pipeline;
        readonly UniversalRendererData renderer;

        public CivilianEvidence()
        {
            string[] args = Environment.GetCommandLineArgs();
            int flag = Array.IndexOf(args, "-kvCivilianCapture");
            if (flag < 0) return;
            Assert.That(flag + 1, Is.LessThan(args.Length), "Supply a capture directory.");
            Assert.That(SystemInfo.graphicsDeviceType, Is.Not.EqualTo(GraphicsDeviceType.Null),
                "The capture requires a graphics device. Run without -nographics.");
            directory = Path.GetFullPath(Path.Combine(Application.dataPath, "..", args[flag + 1]));
            Directory.CreateDirectory(directory);

            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset))
            {
                previousPipeline = QualitySettings.renderPipeline;
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                QualitySettings.renderPipeline = pipeline;
            }

            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Flat floor";
            floor.transform.SetPositionAndRotation(new Vector3(0f, -.06f, 3f), Quaternion.identity);
            floor.transform.localScale = new Vector3(20f, .12f, 20f);
            floorMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            {
                color = new Color(.26f, .29f, .31f)
            };
            floor.GetComponent<Renderer>().sharedMaterial = floorMaterial;

            var light = new GameObject("Daylight").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.5f;
            light.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.Euler(42f, -28f, 0f);
            RenderSettings.ambientLight = new Color(.55f, .58f, .62f);

            camera = new GameObject("I-21 evidence camera").AddComponent<Camera>();
            camera.enabled = false;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.25f, .31f, .38f);
            target = new RenderTexture(Width, Height, 24);
            pixels = new Texture2D(Width, Height, TextureFormat.RGB24, false);
        }

        public void Capture(string name, Transform first, Transform other)
        {
            if (directory == null) return;
            Vector3 focus = (first.position + other.position) * .5f + Vector3.up * .82f;
            camera.transform.position = focus + new Vector3(.7f, 1.35f, 5f).normalized * 8f;
            camera.transform.LookAt(focus);
            camera.orthographic = true;
            camera.orthographicSize = Mathf.Max(1.45f, Vector3.Distance(first.position, other.position) * .40f);

            var request = new RenderPipeline.StandardRequest { destination = target };
            if (RenderPipeline.SupportsRenderRequest(camera, request))
                RenderPipeline.SubmitRenderRequest(camera, request);
            else
            {
                camera.targetTexture = target;
                camera.Render();
                camera.targetTexture = null;
            }

            var active = RenderTexture.active;
            try
            {
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, Width, Height), 0, 0, false);
                File.WriteAllBytes(Path.Combine(directory, name + ".png"), pixels.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = active;
            }
        }

        public void Dispose()
        {
            Object.Destroy(pixels);
            Object.Destroy(target);
            Object.Destroy(floorMaterial);
            if (pipeline)
            {
                QualitySettings.renderPipeline = previousPipeline;
                Object.Destroy(pipeline);
                Object.Destroy(renderer);
            }
        }
    }
}
#endif
