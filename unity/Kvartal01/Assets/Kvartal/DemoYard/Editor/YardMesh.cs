using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Kvartal.DemoYard.Editor
{
    // Merge static sections by material within each building, retaining per-building culling.
    // The imported source meshes and their colliders are never modified or instantiated.
    sealed class YardMesh
    {
        readonly YardArt art;
        readonly List<Vector3> points = new(), normals = new();
        readonly List<Vector2> uv = new();
        readonly Dictionary<Material, List<int>> slots = new();
        readonly Dictionary<string, Bounds> ranges = new();
        public YardMesh(YardArt art) => this.art = art;

        public static Vector2 Project(Vector3 p, Vector3 n)
        {
            if (Mathf.Abs(n.y) > .5f) return new Vector2(p.x, p.z);
            return Mathf.Abs(n.x) > .5f ? new Vector2(p.z * n.x, p.y) : new Vector2(-p.x * n.z, p.y);
        }

        public Bounds BoundsFor(string slot) => ranges.TryGetValue(slot, out var b) ? b :
            throw new InvalidOperationException($"DemoYard: no imported geometry for {slot}. Check the OBJ slots.");

        public void Box(Material mat, Vector3 center, Vector3 size, float metres = 2.5f)
        {
            Add(art.Cube, 0, Matrix4x4.TRS(center, Quaternion.identity, size), mat, metres);
        }

        public void Model(string id, Vector3 position, int variant = 0, Func<Vector3, bool> include = null)
        {
            var source = YardArt.Load<GameObject>($"{YardArt.Pack}assets/{id}/{id}.obj");
            foreach (var filter in source.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = filter.sharedMesh;
                var materials = filter.GetComponent<MeshRenderer>().sharedMaterials;
                var sourceMatrix = filter.transform.localToWorldMatrix;
                var matrix = Matrix4x4.Translate(position) * sourceMatrix;
                for (int i = 0; i < mesh.subMeshCount; ++i)
                {
                    if (i >= materials.Length || !materials[i])
                        throw new InvalidOperationException($"DemoYard: {id}/{mesh.name}, missing slot {i}.");
                    string slot = materials[i].name;
                    var finish = art.Finish(slot, variant);
                    float tile = slot switch
                    {
                        "brick_parapet_weathered" => 1.6f,
                        "concrete_panel_weathered" or "po2_concrete_slab" or "po2_diamond_facet" => 2.5f,
                        "dumpster_green_rust" or "metal_enamel_olive" or "garage_blue_weathered" or "steel_utility_door" => 2f,
                        _ => finish == art.Cement || finish == art.Plinth ? 2.5f : 0
                    };
                    Add(mesh, i, matrix, finish, tile, slot,
                        include == null ? null : point => include(sourceMatrix.MultiplyPoint3x4(point)));
                }
            }
        }

        public void Add(Mesh source, int index, Matrix4x4 local, Material material,
            float metres = 0, string slot = null, Func<Vector3, bool> include = null)
        {
            Vector3[] v = source.vertices, n = source.normals;
            Vector2[] tex = source.uv;
            int[] triangles = source.GetTriangles(index);
            var transformNormals = local.inverse.transpose;
            bool reflected = local.determinant < 0;
            slots.TryGetValue(material, out var dst);
            // Use an index remap per submesh. A vertex may belong to distinct UV projections.
            var remap = new int[v.Length];
            for (int t = 0; t < triangles.Length; t += 3)
            {
                if (include != null && !include((v[triangles[t]] + v[triangles[t+1]] + v[triangles[t+2]]) / 3f)) continue;
                if (dst == null) slots[material] = dst = new List<int>();
                for (int j = t; j < t + 3; ++j)
                {
                    int k = triangles[reflected ? 2 * t + 2 - j : j];
                    if (remap[k] == 0)
                    {
                        Vector3 p = local.MultiplyPoint3x4(v[k]);
                        Vector3 normal = transformNormals.MultiplyVector(n[k]).normalized;
                        points.Add(p);
                        normals.Add(normal);
                        uv.Add(metres > 0 ? Project(p, normal) / metres : tex[k]);
                        remap[k] = points.Count;
                        if (slot != null)
                        {
                            if (!ranges.TryGetValue(slot, out var b)) b = new Bounds(p, Vector3.zero);
                            b.Encapsulate(p);
                            ranges[slot] = b;
                        }
                    }
                    dst.Add(remap[k] - 1);
                }
            }
        }

        public GameObject Finish(Transform parent, string name)
        {
            var node = DemoYardBuilder.Node(parent, name, Vector3.zero).gameObject;
            Apply(node.AddComponent<MeshFilter>(), node.AddComponent<MeshRenderer>());
            return node;
        }

        public void Apply(MeshFilter filter, MeshRenderer renderer)
        {
            if (slots.Count == 0) throw new InvalidOperationException("DemoYard: empty mesh " + filter.name);
            var mesh = new Mesh { subMeshCount = slots.Count };
            if (points.Count > 65535) { mesh.indexFormat = IndexFormat.UInt32; mesh.subMeshCount = slots.Count; }
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            var materials = new Material[slots.Count];
            int index = 0;
            foreach (var pair in slots)
            {
                if (pair.Value.Count == 0) throw new InvalidOperationException("DemoYard: empty mesh " + filter.name);
                mesh.SetTriangles(pair.Value, index, false);
                materials[index++] = pair.Key;
            }
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            filter.sharedMesh = art.SaveBatch(mesh);
            renderer.sharedMaterials = materials;
        }
    }
}
