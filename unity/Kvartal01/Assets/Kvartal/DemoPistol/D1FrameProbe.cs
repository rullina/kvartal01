using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.Rendering;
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
            public readonly string Sha256;

            public Result(int width, int height, int handsPixels, int pistolPixels, int controlPixels, string sha256)
            {
                Width = width;
                Height = height;
                HandsPixels = handsPixels;
                PistolPixels = pistolPixels;
                ControlPixels = controlPixels;
                Sha256 = sha256;
            }
        }

        public static Result Capture(Camera camera, D1View view, string pathStem, bool measureParts = true)
        {
            if (camera == null || view == null) throw new ArgumentNullException(camera == null ? nameof(camera) : nameof(view));
            if (string.IsNullOrWhiteSpace(pathStem)) throw new ArgumentException("Local output path required.", nameof(pathStem));
            var output = Path.GetFullPath(pathStem + ".png");
            var width = Mathf.Clamp(camera.pixelWidth, 1, 320);
            var height = Mathf.Max(1, Mathf.RoundToInt((float)Mathf.Max(1, camera.pixelHeight) * width / Mathf.Max(1, camera.pixelWidth)));
            var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            Texture2D buffer = null;
            try
            {
                var request = new RenderPipeline.StandardRequest { destination = target };
                if (!RenderPipeline.SupportsRenderRequest(camera, request))
                    throw new NotSupportedException("The selected render pipeline does not support full camera requests.");
                buffer = new Texture2D(width, height, TextureFormat.RGBA32, false);
                Render(camera, request, target, buffer);
                var png = buffer.EncodeToPNG();
                var handsPixels = -1;
                var pistolPixels = -1;
                var controlPixels = -1;
                if (measureParts)
                {
                    var full = buffer.GetPixels32();
                    // Model trees are nested: exclude the PM subtree when hiding the hand meshes.
                    var hands = view.HandsArt;
                    var pistol = view.PistolArt;
                    Render(camera, request, target, buffer);
                    var control = buffer.GetPixels32();
                    var noHands = Without(hands, pistol, camera, request, target, buffer);
                    var noPistol = Without(pistol, null, camera, request, target, buffer);
                    handsPixels = Difference(full, noHands, control);
                    pistolPixels = Difference(full, noPistol, control);
                    controlPixels = Difference(full, control, null);
                }
                Directory.CreateDirectory(Path.GetDirectoryName(output));
                File.WriteAllBytes(output, png);
                using (var sha = SHA256.Create())
                {
                    var digest = BitConverter.ToString(sha.ComputeHash(png)).Replace("-", "").ToLowerInvariant();
                    return new Result(width, height, handsPixels, pistolPixels, controlPixels, digest);
                }
            }
            finally
            {
                RenderTexture.active = previous;
                if (buffer != null) Object.Destroy(buffer);
                RenderTexture.ReleaseTemporary(target);
            }
        }

        static Color32[] Without(GameObject model, GameObject exclude, Camera camera,
            RenderPipeline.StandardRequest request, RenderTexture target, Texture2D buffer)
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
                Render(camera, request, target, buffer);
                return buffer.GetPixels32();
            }
            finally
            {
                foreach (var renderer in disabled)
                    if (renderer != null) renderer.enabled = true;
            }
        }

        static void Render(Camera camera, RenderPipeline.StandardRequest request, RenderTexture target, Texture2D buffer)
        {
            RenderPipeline.SubmitRenderRequest(camera, request);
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
