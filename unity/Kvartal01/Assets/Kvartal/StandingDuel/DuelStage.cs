using System.Collections.Generic;
using Kvartal.DemoReactions;
using UnityEngine;
using UnityEngine.Rendering;
using V = System.Numerics.Vector3;
using static UnityEngine.Mathf;

namespace Kvartal.Duel
{
    // Layers 30/31 are private to the two cameras in this single scene. No physics masks.
    internal sealed class DuelStage
    {
        public readonly Camera Eyes, Side;
        public readonly Transform Root;
        public readonly Material Blue, Red, Black, White;
        readonly Shader lit;
        readonly List<Object> owned = new List<Object>();
        readonly FighterSkin player, rival;
        public static Vector3 World(V p) => new Vector3(p.X, p.Y, p.Z);
        public T Own<T>(T obj) where T : Object { owned.Add(obj); return obj; }

        public DuelStage(Transform root, Shader shader)
        {
            Root = root;
            lit = shader;
            Eyes = View("Stance view", 30);
            Eyes.tag = "MainCamera";
            Eyes.gameObject.AddComponent<AudioListener>();
            Side = View("Side view", 31);
            Side.orthographic = true;
            Side.orthographicSize = 1.69f;
            // The inside wall is at x=4.74. The near cables are eyes-only.
            Side.transform.position = new Vector3(4.28f, 1.48f, 0);
            Side.transform.LookAt(new Vector3(0, .91f, 0));
            Side.enabled = false;
            Blue = Paint(0x1d93d5, .48f);
            Red = Paint(0xe34921, .44f);
            White = Paint(0xd7ded6, .34f);
            Black = Paint(0x192028, .28f);
            Hall();
            player = new FighterSkin(this, true);
            rival = new FighterSkin(this, false);
        }

        Camera View(string name, int exclude)
        {
            var camera = Child(name, Root).gameObject.AddComponent<Camera>();
            camera.cullingMask &= ~(1 << exclude);
            camera.nearClipPlane = .033f;
            camera.farClipPlane = 36;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.08f, .11f, .14f);
            camera.allowHDR = false;
            camera.allowMSAA = false;
            return camera;
        }

        public void Present(Bout bout, float fov, float kick)
        {
            player.Pose(bout.Player);
            rival.Pose(bout.Rival);
            var p = bout.Player;
            Eyes.fieldOfView = (float)Kvartal.Core.Player.PlayerView.VerticalFov(fov, Eyes.aspect, 62);
            Eyes.transform.SetPositionAndRotation(World(p.Body.Head - p.Facing * .032f) + Vector3.up * .023f,
                Quaternion.Euler(5 - p.Pitch * Rad2Deg - kick, p.Yaw * Rad2Deg, -.34f * kick));
        }

        public void Dispose()
        {
            foreach (var resource in owned) Object.Destroy(resource);
        }

        public static Transform Child(string name, Transform parent)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        Material Paint(int rgb, float gloss)
        {
            var m = Own(new Material(lit));
            m.SetColor("_BaseColor", new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255));
            m.SetFloat("_Smoothness", gloss);
            return m;
        }

        public Transform Shape(string name, Transform parent, Material m, Vector3 at, Vector3 size,
            PrimitiveType type = PrimitiveType.Cube)
        {
            var o = GameObject.CreatePrimitive(type);
            o.name = name;
            o.GetComponent<Collider>().enabled = false;
            o.transform.SetParent(parent, false);
            o.transform.localScale = size;
            o.transform.localPosition = at;
            o.GetComponent<Renderer>().sharedMaterial = m;
            return o.transform;
        }

        void Hall()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.74f, .8f, .91f);
            RenderSettings.ambientEquatorColor = new Color(.53f, .57f, .62f);
            RenderSettings.ambientGroundColor = new Color(.29f, .27f, .28f);
            var sun = Child("Overhead light", Root).gameObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(52, -56, 0);
            sun.shadows = LightShadows.Soft;
            sun.intensity = 1.47f;
            sun.color = new Color(1, .95f, .87f);
            var wall = Paint(0x475564, .13f);
            var mat = Paint(0x85929a, .22f);
            var line = Paint(0xd7af64, .2f);
            var strip = Paint(0xf7fffe, .6f);
            strip.EnableKeyword("_EMISSION");
            strip.SetColor("_EmissionColor", new Color(.95f, 1, 1));
            Shape("Arena", Root, mat, new Vector3(0, -.06f, 0), new Vector3(12, .12f, 12));
            for (int i = 0; i < 4; i++)
            {
                var lane = Child("Sector", Root);
                lane.localRotation = Quaternion.Euler(0, i * 90, 0);
                Shape("Panel", lane, wall, new Vector3(0, 2.2f, 5), new Vector3(10, 5, .2f));
                Shape("Band", lane, Black, new Vector3(0, .61f, 4.8f), new Vector3(10, 1.25f, .12f));
                Shape("Light", lane, strip, new Vector3(0, 2.56f, 4.8f), new Vector3(9, .045f, .1f));
                Shape("Stripe", lane, i % 2 == 0 ? i == 0 ? Red : Blue : White,
                    new Vector3(0, 1.31f, 4.8f), new Vector3(9.7f, .07f, .12f));
                for (int j = -4; j <= 4; ++j)
                    Shape("Seam", lane, Black, new Vector3(j, 1.4f, 4.82f), new Vector3(.025f, 3, .2f));
                Shape("Ring post", lane, Black, new Vector3(3, .71f, 3), new Vector3(.18f, 1.45f, .18f));
                for (int j = 1; j <= 3; j++)
                {
                    var rope = Shape("Rope", lane, j == 3 ? White : Black, new Vector3(0, j * .38f, 3),
                        new Vector3(6, .032f, .032f));
                    if (i == 1) rope.gameObject.layer = 31;
                }
                Shape("Mat edge", lane, line, new Vector3(0, .001f, 2.68f), new Vector3(5.4f, .003f, .062f));
                Shape("Corner", lane, i == 0 || i == 3 ? Red : Blue,
                    new Vector3(2.88f, .84f, 2.88f), new Vector3(.25f, 1.18f, .25f));
            }
            for (int i = 0; i < 48; i++)
            {
                float a = i * 2 * PI / 48;
                var mark = Shape("Circle", Root, White, new Vector3(Sin(a) * 1.18f, .002f, Cos(a) * 1.18f),
                    new Vector3(.156f, .002f, .028f));
                mark.localRotation = Quaternion.Euler(0, a * Rad2Deg, 0);
            }
        }
    }
}
