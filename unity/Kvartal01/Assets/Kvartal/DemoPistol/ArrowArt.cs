using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kvartal.DemoPistol
{
    // One shared palette and one mesh per type. +Z points at the tip, located at local zero.
    internal sealed class ArrowArt
    {
        GameObject woodenArrow, localBolt;
        bool checkedLocalArt;
        public bool HasLocalBolt => localBolt;
        Mesh arrow, bolt;
        Material material;
        Texture2D palette;

        public Transform Create(bool isBolt, Vector3 origin, Vector3 forward)
        {
            if (!checkedLocalArt)
            {
                woodenArrow = Resources.Load<GameObject>("Kvartal/LocalArrow");
                localBolt = Resources.Load<GameObject>("Kvartal/LocalBolt");
                checkedLocalArt = true;
            }
            var prefab = isBolt ? localBolt : woodenArrow;
            if (prefab)
            {
                var instance = Object.Instantiate(prefab, origin, Quaternion.LookRotation(forward));
                instance.name = isBolt ? "Crossbow bolt" : "Bow arrow";
                return instance.transform;
            }
            if (!material)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                if (!shader) throw new System.InvalidOperationException("ArrowFlight requires a lit shader.");
                palette = new Texture2D(4, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
                palette.SetPixels32(new Color32[] {
                    new Color32(54, 59, 65, 255), new Color32(179, 193, 201, 255),
                    new Color32(250, 114, 32, 255), new Color32(246, 228, 188, 255)
                });
                palette.Apply(false, true);
                material = new Material(shader) { mainTexture = palette };
            }
            if (isBolt && !bolt) bolt = Build(.49f);
            if (!isBolt && !arrow) arrow = Build(.77f);
            var go = new GameObject(isBolt ? "Crossbow bolt" : "Bow arrow");
            go.transform.SetPositionAndRotation(origin, Quaternion.LookRotation(forward));
            go.AddComponent<MeshFilter>().sharedMesh = isBolt ? bolt : arrow;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go.transform;
        }

        static Mesh Build(float length)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            var uv = new List<Vector2>();
            void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int color)
            {
                int first = vertices.Count;
                vertices.Add(a);
                vertices.Add(b);
                vertices.Add(c);
                vertices.Add(d);
                for (int j = 0; j < 4; j++) uv.Add(new Vector2((color + .5f) / 4, .5f));
                triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }
            Vector3 Ring(int i, float r, float z) =>
                new Vector3(Mathf.Cos(i * Mathf.PI / 4) * r, Mathf.Sin(i * Mathf.PI / 4) * r, z);
            void Band(float back, float front, float r0, float r1, int color)
            {
                for (int i = 0; i < 8; i++)
                    Face(Ring(i, r0, back), Ring(i + 1, r0, back),
                         Ring(i + 1, r1, front), Ring(i, r1, front), color);
            }
            Band(-length, -length + .019f, .005f, .0045f, 2);
            Band(-length + .019f, -.04f, .0045f, .0045f, 0);
            Band(-.04f, -.029f, .0045f, .008f, 1);
            Band(-.029f, 0, .008f, 0, 1);
            for (int i = 0; i < 3; i++)
            {
                var q = Quaternion.AngleAxis(i * 120, Vector3.forward);
                var a = new Vector3(0, .004f, -length + .024f);
                var b = new Vector3(0, .019f, -length + .033f);
                var c = new Vector3(0, .014f, -length + .074f);
                var d = new Vector3(0, .004f, -length + .108f);
                int tint = i == 0 ? 3 : 2;
                Face(q * a, q * b, q * c, q * d, tint);
                Face(q * d, q * c, q * b, q * a, tint);
            }
            var mesh = new Mesh { name = "Fletched shaft" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        internal static void Release(Object obj)
        {
            if (!obj) return;
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }

        public void Clear()
        {
            // Resources owns the prefab, mesh and material. ArrowFlight removes every instance.
            woodenArrow = localBolt = null;
            checkedLocalArt = false;
            Release(arrow);
            Release(bolt);
            Release(material);
            Release(palette);
            arrow = bolt = null;
            material = null;
            palette = null;
        }
    }
}
