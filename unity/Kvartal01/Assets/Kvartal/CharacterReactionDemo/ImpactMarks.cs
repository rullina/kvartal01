using System.Collections.Generic;
using Kvartal.Actors.Bodies;
using UnityEngine;

namespace Kvartal.CharacterReactionDemo
{
    internal sealed class ImpactMarks
    {
        const int Width = 512, Height = 256;
        readonly Color32[] clean = new Color32[Width * Height];
        readonly Texture2D texture;
        readonly TestStage stage;
        readonly Mannequin mannequin;
        readonly Mesh baked, splash;
        readonly Vector2[] uv;
        readonly Material pigment;
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly Queue<Transform> stains = new Queue<Transform>();
        public int Count => stains.Count;
        public IEnumerable<Transform> Stains => stains;
        public Transform First => stains.Peek();

        public ImpactMarks(TestStage stage, Mannequin mannequin)
        {
            this.stage = stage;
            this.mannequin = mannequin;
            baked = stage.Own(new Mesh { name = "Sampled skin" });
            splash = stage.Own(MakeSplash());
            pigment = stage.Paint("Marker dye", 0xFF441A, .22f);
            uv = mannequin.Skin.sharedMesh.uv;
            texture = stage.Own(new Texture2D(Width, Height, TextureFormat.RGBA32, true));
            texture.anisoLevel = 4;
            mannequin.Fabric.mainTexture = texture;
            for (int y = 0; y < Height; ++y)
            for (int x = 0; x < Width; ++x)
            {
                int dx = Mathf.Abs(x - Width / 2);
                bool collar = y > 235 || y < 15;
                bool stripe = Mathf.Abs(y - 201 - Mathf.Min(dx / 3, 21)) < 5;
                bool tab = y >= 177 && y <= 190 && dx < 12;
                clean[y * Width + x] = TestStage.Rgb(collar ? 0x273949 : stripe ? 0x167F94 : tab ? 0xFFB343 : 0xD4DEDE);
            }
        }

        public void Clear()
        {
            texture.SetPixels32(clean);
            texture.Apply();
            while (stains.Count > 0)
            {
                var old = stains.Dequeue().gameObject;
                old.SetActive(false);
                Object.Destroy(old);
            }
        }

        public Vector3 SkinPoint(int side)
        {
            mannequin.Skin.BakeMesh(baked);
            baked.GetVertices(vertices);
            return mannequin.Skin.transform.TransformPoint(vertices[Mannequin.ContactVertex(side)]);
        }

        public bool Painted(int side)
        {
            Vector2 at = uv[Mannequin.ContactVertex(side)];
            Color c = texture.GetPixelBilinear(at.x, at.y);
            return c.r > c.g * 1.8f;
        }

        public Vector3 Stamp(int side)
        {
            Vector3 hit = SkinPoint(side);
            var at = uv[Mannequin.ContactVertex(side)];
            int cx = Mathf.RoundToInt(at.x * Width), cy = Mathf.RoundToInt(at.y * Height);
            // Parameterisation at the sternum: ~1.07 m per U, .56 m per V.
            float radius = (float)Gore.WoundSize * .5f;
            for (int y = -38; y <= 38; ++y)
            for (int x = -38; x <= 38; ++x)
            {
                var d = new Vector2(x * 1.07f / Width, y * .56f / Height) / radius;
                float a = Mathf.Atan2(d.y, d.x);
                float r = d.magnitude / Edge(a);
                bool dot = (d - new Vector2(.84f, -.86f)).sqrMagnitude < .022f
                    || (d - new Vector2(-1.09f, .52f)).sqrMagnitude < .012f;
                if (r > 1 && !dot) continue;
                texture.SetPixel(cx + x, cy + y, TestStage.Rgb(dot || r > .82f ? 0x8B271E : 0xF74214));
            }
            texture.Apply();

            // The drop travels away from the feet, then stays in receiver space for the whole run.
            var ray = new Ray(hit, new Vector3(.36f * side, -1, side == 0 ? -.32f : -.16f));
            if (stage.Floor.Raycast(ray, out var surface, 6))
            {
                Transform mark;
                if (stains.Count == Gore.PoolMax) mark = stains.Dequeue();
                else
                {
                    var obj = new GameObject("Surface pigment", typeof(MeshFilter), typeof(MeshRenderer));
                    obj.GetComponent<MeshFilter>().sharedMesh = splash;
                    obj.GetComponent<MeshRenderer>().sharedMaterial = pigment;
                    mark = obj.transform;
                }
                mark.SetParent(null, true);
                mark.SetPositionAndRotation(surface.point + surface.normal * .004f,
                    Quaternion.FromToRotation(Vector3.up, surface.normal) * Quaternion.Euler(0, 27 * side, 0));
                mark.SetParent(surface.collider.transform, true);
                stains.Enqueue(mark);
            }
            return hit;
        }

        static float Edge(float a) => .91f + .11f * Mathf.Cos(5 * a) + .09f * Mathf.Sin(9 * a)
            + .12f * Mathf.Pow(Mathf.Max(0, Mathf.Cos(13 * a)), 6);

        static Mesh MakeSplash()
        {
            var points = new List<Vector3>();
            var triangles = new List<int>();
            void Drop(float x, float z, float size)
            {
                int center = points.Count;
                points.Add(new Vector3(x, 0, z));
                const int count = 96;
                for (int i = 0; i < count; ++i)
                {
                    float a = i * (2 * Mathf.PI / count);
                    points.Add(points[center] + size * Edge(a) * new Vector3(Mathf.Cos(a), 0, .74f * Mathf.Sin(a)));
                    triangles.Add(center);
                    triangles.Add(center + 1 + (i + 1) % count);
                    triangles.Add(center + 1 + i);
                }
            }
            Drop(0, 0, .19f);
            Drop(.18f, .095f, .034f);
            Drop(.245f, .12f, .018f);
            Drop(-.14f, -.13f, .025f);
            var mesh = new Mesh { name = "Dye", vertices = points.ToArray(), triangles = triangles.ToArray() };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
