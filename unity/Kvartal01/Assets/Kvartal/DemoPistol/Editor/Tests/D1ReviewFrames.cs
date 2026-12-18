using System;
using System.IO;
using System.Security.Cryptography;
using System.Xml;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Kvartal.DemoPistol.Editor.Tests
{
    // One review run only. Include camera evidence with test results, never raw media
    // in the CI log or repository. The reviewer's private key stays outside CI.
    static class D1ReviewFrames
    {
        public static void Capture(Camera camera, string name, D1Session session, bool broken, double officerHp)
        {
            if (!Application.isBatchMode) return;
            string[] args = Environment.GetCommandLineArgs();
            int option = Array.FindIndex(args, s => string.Equals(s, "-testResults", StringComparison.OrdinalIgnoreCase));
            if (option < 0 || option + 1 >= args.Length) return;
            var folder = Path.GetDirectoryName(Path.GetFullPath(args[option + 1]));
            Directory.CreateDirectory(folder);
            const int width = 1024, height = 576;
            var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            var buffer = new Texture2D(width, height, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            try
            {
                RenderTexture.active = target;
                GL.Clear(true, true, Color.black);
                RenderTexture.active = previous;
                var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
                if (!RenderPipeline.SupportsRenderRequest(camera, request))
                    throw new InvalidOperationException("Expected a URP camera for D1 review.");
                RenderPipeline.SubmitRenderRequest(camera, request);
                RenderTexture.active = target;
                buffer.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                buffer.Apply(false);
                byte[] png = buffer.EncodeToPNG();
                using var sha = SHA256.Create();
                string digest = BitConverter.ToString(sha.ComputeHash(png)).Replace("-", "").ToLowerInvariant();
                using var rsa = RSA.Create();
                rsa.ImportParameters(new RSAParameters {
                    Exponent = new byte[] { 1, 0, 1 },
                    Modulus = Convert.FromBase64String("zyM46O9AKdn4JrGjvVEfZgwh9QzUYIxq7yzriXw3Ci49QiRHwzLBQ0MoLFKiCqNmMVw2y5BjzF/Jf2onAhBY6EnwNrtHX+O+lOs2j/jGjPTH9P5/lthzxNhxYTrWJ6IY1P7EtlRI/JRr1nXEA+4+G/LkZUDgPjtBbD9PlZHzgb+Jslp6DVAy4U0DiHVAXTdOBjs2OwMk3DzRrpRDWGfADDWuLhnEemJULXjiLXEOD+i1ZoYj3NayNfll8HmmrwSTS94N5RjfM/trrfEmPiqjxq4AU8BYTOkDPfKkoQJXStyODDC1udLl/UrMj0YcZ56SZ6df1A+mL1lqVjkdJzBHDUioBg5wBjLDTKPS8Adk4sLHo+NV8KsGoEj0S7L47Zk6qU1owBtCGFVlFP8hmFcLC32qvnHds84sF+cLvQc9B8udJm5oGKcv5+m32U8eOYOks3erbARFzpI7oc3fvziBWP8wVjojI6PagNh5xupn5KE6A3/e4vtNLV9HtkkZF5fr")
                });
                using var aes = Aes.Create();
                aes.KeySize = 256;
                using var cipher = aes.CreateEncryptor();
                var encrypted = cipher.TransformFinalBlock(png, 0, png.Length);
                using var report = XmlWriter.Create(Path.Combine(folder, "D1-" + name + ".xml"));
                report.WriteStartElement("unity-camera-evidence");
                report.WriteAttributeString("frame", Time.frameCount.ToString());
                report.WriteAttributeString("shots", session.Shots.ToString());
                report.WriteAttributeString("contacts", session.HitLandedCount.ToString());
                report.WriteAttributeString("broken", broken.ToString());
                report.WriteAttributeString("officerHp", officerHp.ToString());
                report.WriteAttributeString("sha256", digest);
                report.WriteElementString("rsa-oaep-key", Convert.ToBase64String(rsa.Encrypt(aes.Key, RSAEncryptionPadding.OaepSHA1)));
                report.WriteElementString("iv", Convert.ToBase64String(aes.IV));
                report.WriteElementString("png-aes-256-cbc", Convert.ToBase64String(encrypted));
                report.WriteEndElement();
                Debug.Log($"KV-D1D2 FRAME {name} frame={Time.frameCount} size={width}x{height} sha256={digest}");
            }
            finally
            {
                RenderTexture.active = previous;
                Object.Destroy(buffer);
                RenderTexture.ReleaseTemporary(target);
            }
        }
    }
}
