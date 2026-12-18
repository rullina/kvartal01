using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Kvartal.CharacterReactionDemo
{
    internal sealed class TestStage
    {
        public readonly Transform Root;
        public readonly Camera Camera;
        public readonly BoxCollider Floor;
        public readonly Material Shell, Joint, Stripe, Visor, Accent;
        readonly Shader shader;
        readonly List<Object> owned = new List<Object>();

        public TestStage(Transform root, Shader lit)
        {
            Root = root;
            shader = GraphicsSettings.currentRenderPipeline ? lit : Shader.Find("Standard");
            Shell = Paint("Porcelain", 0xD6DED9);
            Joint = Paint("Flex", 0x293443);
            Stripe = Paint("Ceramic blue", 0x197D91);
            Visor = Paint("Visor", 0x142331, .72f);
            Accent = Paint("Signal", 0xFFB343);
            Camera = new GameObject("Observer", typeof(Camera)).GetComponent<Camera>();
            Camera.transform.SetParent(root, false);
            Camera.tag = "MainCamera";
            Camera.clearFlags = CameraClearFlags.SolidColor;
            Camera.backgroundColor = Rgb(0x24364B);
            Camera.nearClipPlane = .035f;
            Camera.farClipPlane = 45;
            Camera.fieldOfView = 39;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Rgb(0xBDCEE1);
            RenderSettings.ambientEquatorColor = Rgb(0x8293AA);
            RenderSettings.ambientGroundColor = Rgb(0x57616C);
            Sun("Softbox", new Vector3(48, 32, 0), 0xFFF2DF, 1.22f, true);
            Sun("Edge", new Vector3(22, -146, 0), 0x9CCFFF, .82f, false);

            var mat = Paint("Metre grid", 0xFFFFFF, .15f);
            var grid = Own(new Texture2D(256, 256, TextureFormat.RGBA32, true));
            grid.anisoLevel = 8;
            var pixels = new Color32[256 * 256];
            for (int y = 0; y < 256; y++)
            for (int x = 0; x < 256; x++)
            {
                bool major = x < 2 || y < 2;
                bool minor = x % 64 == 0 || y % 64 == 0;
                pixels[y * 256 + x] = Rgb(major ? 0x576E85 : minor ? 0x475D74 : 0x3A5067);
            }
            grid.SetPixels32(pixels);
            grid.Apply();
            mat.mainTexture = grid;
            mat.mainTextureScale = new Vector2(30, 30);
            Floor = Shape(PrimitiveType.Cube, root, "Floor", new Vector3(0, -.06f, 0),
                new Vector3(30, .12f, 30), mat, solid: true).GetComponent<BoxCollider>();
            var line = Paint("Inlay", 0x91ABB9);
            for (int i = 0; i < 48; ++i)
            {
                var r = Quaternion.Euler(0, i * 7.5f, 0);
                bool main = i % 12 == 0;
                Shape(PrimitiveType.Cube, root, "Index", r * Vector3.forward * 1.17f,
                    new Vector3(main ? .036f : .012f, .003f, main ? .15f : .055f), main ? Accent : line, r);
            }
            for (int i = 0; i < 24; ++i)
            {
                var r = Quaternion.Euler(0, i * 15, 0);
                var center = r * Vector3.forward * 6;
                Shape(PrimitiveType.Cube, root, "Baffle", center + Vector3.up * 2.5f,
                    new Vector3(1.59f, 5, .15f), i % 2 == 0 ? Joint : Visor, r).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                Shape(PrimitiveType.Cube, root, "Guide", center * .985f + Vector3.up * .39f,
                    new Vector3(1.54f, .034f, .02f), Stripe, r);
            }
        }

        void Sun(string name, Vector3 euler, int rgb, float intensity, bool key)
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(Root, false);
            light.transform.rotation = Quaternion.Euler(euler);
            light.type = LightType.Directional;
            light.color = Rgb(rgb);
            light.intensity = intensity;
            if (!key) return;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = .78f;
            light.shadowBias = .026f;
            light.shadowNormalBias = .14f;
            RenderSettings.sun = light;
        }

        public void Aim(int angle, Vector3 hips)
        {
            // Leave space for the entire near-side splatter, even on a narrow Windows desktop.
            Vector3 target = new Vector3(hips.x * .40f, .70f, hips.z * .40f);
            Vector3 offset = angle == 0 ? new Vector3(0, .72f, -3.55f)
                : angle == 1 ? new Vector3(2.93f, .90f, -2.42f) : new Vector3(-2.75f, 2.10f, -2.57f);
            Camera.transform.position = target + offset * (1 + .21f * new Vector2(hips.x, hips.z).magnitude);
            Camera.transform.LookAt(target);
        }

        public T Own<T>(T obj) where T : Object { owned.Add(obj); return obj; }
        public void Dispose() { foreach (var obj in owned) Object.Destroy(obj); }

        public static Color32 Rgb(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        public Material Paint(string name, int rgb, float smoothness = .33f)
        {
            var mat = Own(new Material(shader) { name = name, color = Rgb(rgb) });
            mat.SetFloat(mat.HasProperty("_Smoothness") ? "_Smoothness" : "_Glossiness", smoothness);
            return mat;
        }

        public static Transform Shape(PrimitiveType type, Transform parent, string name, Vector3 pos, Vector3 size,
            Material mat, Quaternion rotation = default, bool solid = false)
        {
            var obj = GameObject.CreatePrimitive(type);
            obj.name = name;
            if (!solid)
            {
                var collider = obj.GetComponent<Collider>();
                collider.enabled = false;
                Object.Destroy(collider);
            }
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = pos;
            obj.transform.localRotation = rotation == default ? Quaternion.identity : rotation;
            obj.transform.localScale = size;
            var renderer = obj.GetComponent<Renderer>();
            renderer.sharedMaterial = mat;
            if (size.y < .01f) renderer.shadowCastingMode = ShadowCastingMode.Off;
            return obj.transform;
        }
    }
}
