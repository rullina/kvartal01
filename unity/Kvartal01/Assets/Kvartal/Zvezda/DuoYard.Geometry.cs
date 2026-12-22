using System.Collections.Generic;
using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.I13
{
    public static partial class DuoYard
    {
        // The runtime meshes belong to this courtyard instance and are released on scene reload.
        [ExecuteAlways]
        sealed class MeshOwner : MonoBehaviour
        {
            readonly List<Mesh> meshes = new List<Mesh>();

            public void KeepEntrance(MeshFilter filter, MeshRenderer renderer, Material paving)
            {
                Mesh entrance = Copy(filter.sharedMesh);
                // The first submesh is the original paving, with its existing UVs.
                entrance.subMeshCount = 1;
                filter.sharedMesh = entrance;
                renderer.sharedMaterials = new[] { paving };
            }

            public void Box(Transform part, Mesh source, Material material,
                float west, float east, float south, float north, float bottom, float top,
                bool solid, float tile = 2.5f)
            {
                Vector3 size = new Vector3(east - west, top - bottom, north - south);
                Vector3 center = new Vector3(west + size.x / 2f, bottom + size.y / 2f, south + size.z / 2f);
                part.SetLocalPositionAndRotation(center, Quaternion.identity);
                part.localScale = Vector3.one;
                part.gameObject.layer = CollisionLayers.ToUnityLayer(CollisionLayers.World);
                if (solid)
                {
                    if (!part.TryGetComponent<BoxCollider>(out var box))
                        box = part.gameObject.AddComponent<BoxCollider>();
                    box.center = Vector3.zero;
                    box.size = size;
                }

                // Reuse the yard's cube topology and metric UV projection. The projection
                // shares the same origin across boxes so textures continue through the seams.
                Mesh mesh = Copy(source);
                Vector3[] vertices = mesh.vertices;
                Vector3[] normals = mesh.normals;
                var uv = new Vector2[vertices.Length];
                for (int i = 0; i < vertices.Length; ++i)
                {
                    vertices[i] = Vector3.Scale(vertices[i], size);
                    Vector3 p = vertices[i] + center;
                    Vector3 n = normals[i];
                    if (Mathf.Abs(n.y) > .5f) uv[i] = new Vector2(p.x, p.z) / tile;
                    else if (Mathf.Abs(n.x) > .5f) uv[i] = new Vector2(p.z * n.x, p.y) / tile;
                    else uv[i] = new Vector2(-p.x * n.z, p.y) / tile;
                }
                mesh.vertices = vertices;
                mesh.uv = uv;
                mesh.RecalculateBounds();
                mesh.RecalculateTangents();
                if (!part.TryGetComponent<MeshFilter>(out var filter))
                    filter = part.gameObject.AddComponent<MeshFilter>();
                if (!part.TryGetComponent<MeshRenderer>(out var renderer))
                    renderer = part.gameObject.AddComponent<MeshRenderer>();
                filter.sharedMesh = mesh;
                renderer.sharedMaterial = material;
            }

            Mesh Copy(Mesh source)
            {
                var mesh = Instantiate(source);
                meshes.Add(mesh);
                return mesh;
            }

            void OnDestroy()
            {
                foreach (var mesh in meshes)
                {
                    if (Application.isPlaying) Destroy(mesh);
                    else DestroyImmediate(mesh);
                }
            }
        }
    }
}
