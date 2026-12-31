using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Kvartal.DemoPistol
{
    // Call on Unity's main thread outside any render callback, after presenting the view.
    // Save only the real full frame; isolation buffers stay in memory.
    public static class D1FrameProbe
    {
        public readonly struct Result
        {
            public readonly int Width, Height, HandsPixels, PistolPixels, ControlPixels;
            public readonly string Sha256, Pipeline, RequestType;

            public Result(int width, int height, int handsPixels, int pistolPixels, int controlPixels, string sha256, string pipeline, string requestType)
            {
                Width = width;
                Height = height;
                HandsPixels = handsPixels;
                PistolPixels = pistolPixels;
                ControlPixels = controlPixels;
                Sha256 = sha256;
                Pipeline = pipeline;
                RequestType = requestType;
            }
        }

        internal static void RequireGraphicsDevice(GraphicsDeviceType device)
        {
            // URP can accept a render request on the null device and crash in native code.
            if (device == GraphicsDeviceType.Null)
                throw new InvalidOperationException("Frame capture requires a graphics device. Run Unity without -nographics.");
        }

        public static Result Capture(Camera camera, D1View view, string pathStem, bool measureParts = true)
        {
            if (camera == null || view == null) throw new ArgumentNullException(camera == null ? nameof(camera) : nameof(view));
            if (string.IsNullOrWhiteSpace(pathStem)) throw new ArgumentException("Local output path required.", nameof(pathStem));
            RequireGraphicsDevice(SystemInfo.graphicsDeviceType);
            var output = Path.GetFullPath(pathStem + ".png");
            var tiny = camera.pixelWidth < 64 || camera.pixelHeight < 64;
            var width = tiny ? 320 : Mathf.Min(camera.pixelWidth, 320);
            var height = tiny ? 180 : Mathf.Max(1, Mathf.RoundToInt((float)camera.pixelHeight * width / camera.pixelWidth));
            var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            Texture2D buffer = null;
            try
            {
                var single = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
                var standard = new RenderPipeline.StandardRequest { destination = target };
                var pipeline = GraphicsSettings.currentRenderPipeline;
                string pipelineName = pipeline != null ? pipeline.GetType().Name : "BuiltIn";
                Action submit;
                string requestType;
                if (pipeline is UniversalRenderPipelineAsset && RenderPipeline.SupportsRenderRequest(camera, single))
                {
                    submit = () => RenderPipeline.SubmitRenderRequest(camera, single);
                    requestType = "SingleCameraRequest";
                }
                else if (RenderPipeline.SupportsRenderRequest(camera, standard))
                {
                    submit = () => RenderPipeline.SubmitRenderRequest(camera, standard);
                    requestType = "StandardRequest";
                }
                else
                {
                    submit = () =>
                    {
                        var oldTarget = camera.targetTexture;
                        try
                        {
                            camera.targetTexture = target;
                            camera.Render();
                        }
                        finally { camera.targetTexture = oldTarget; }
                    };
                    requestType = "Camera.Render";
                }
                buffer = new Texture2D(width, height, TextureFormat.RGBA32, false);
                Render(submit, target, buffer);
                byte[] png;
                int handsPixels = -1, pistolPixels = -1, controlPixels = -1;
                if (measureParts)
                {
                    // On the first real render URP can establish its camera history and
                    // shader state. Do not compare the cold image to hidden meshes or
                    // encode it as the reference. Require an unchanged repeat instead.
                    Color32[] reference = buffer.GetPixels32(), control = null;
                    for (int attempt = 0; attempt < 6; attempt++)
                    {
                        Render(submit, target, buffer);
                        control = buffer.GetPixels32();
                        controlPixels = Difference(reference, control, null);
                        if (controlPixels == 0) break;
                        if (attempt < 5) reference = control;
                    }
                    png = buffer.EncodeToPNG(); // last FULL render, never an isolation buffer
                    var hands = view.HandsArt;
                    var pistol = view.PistolArt;
                    var noHands = Without(hands, pistol, submit, target, buffer);
                    var noPistol = Without(pistol, null, submit, target, buffer);
                    handsPixels = Difference(control, noHands, reference);
                    pistolPixels = Difference(control, noPistol, reference);
                }
                else png = buffer.EncodeToPNG();
                Directory.CreateDirectory(Path.GetDirectoryName(output));
                File.WriteAllBytes(output, png);
                using (var sha = SHA256.Create())
                {
                    var digest = BitConverter.ToString(sha.ComputeHash(png)).Replace("-", "").ToLowerInvariant();
                    return new Result(width, height, handsPixels, pistolPixels, controlPixels, digest, pipelineName, requestType);
                }
            }
            finally
            {
                RenderTexture.active = previous;
                if (buffer != null) Object.Destroy(buffer);
                RenderTexture.ReleaseTemporary(target);
            }
        }

        static Color32[] Without(GameObject model, GameObject exclude, Action submit, RenderTexture target, Texture2D buffer)
        {
            if (model == null) return null;
            var disabled = new List<Renderer>();
            try
            {
                foreach (var renderer in model.GetComponentsInChildren<Renderer>(false))
                {
                    if (!renderer.enabled || (exclude != null && renderer.transform.IsChildOf(exclude.transform))) continue;
                    disabled.Add(renderer);
                    renderer.enabled = false;
                }
                Render(submit, target, buffer);
                return buffer.GetPixels32();
            }
            finally
            {
                foreach (var renderer in disabled)
                    if (renderer != null) renderer.enabled = true;
            }
        }

        static void Render(Action submit, RenderTexture target, Texture2D buffer)
        {
            // Initialize the temporary target so an unsupported fallback cannot expose stale pixels.
            var oldActive = RenderTexture.active;
            try
            {
                RenderTexture.active = target;
                GL.Clear(true, true, Color.black);
            }
            finally { RenderTexture.active = oldActive; }
            submit();
            RenderTexture.active = target;
            buffer.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0, false);
            buffer.Apply(false);
        }

        // Count changed pixels, not silhouette area: shadows/occlusion can count, invisible
        // or pixel-identical surfaces do not. Discard unstable pixels from the unmodified repeat.
        static int Difference(Color32[] a, Color32[] b, Color32[] control)
        {
            if (b == null) return 0;
            int count = 0;
            for (int i = 0; i < a.Length; i++)
            {
                if (Delta(a[i], b[i]) < 12 || (control != null && Delta(a[i], control[i]) >= 12)) continue;
                count++;
            }
            return count;
        }

        static int Delta(Color32 a, Color32 b) =>
            Math.Max(Math.Abs(a.r - b.r), Math.Max(Math.Abs(a.g - b.g), Math.Abs(a.b - b.b)));
    }
}
