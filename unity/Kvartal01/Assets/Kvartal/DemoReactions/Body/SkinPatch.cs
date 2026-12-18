using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Kvartal.DemoReactions
{
    // A small copy of the contact triangles in bind space. Their original weights deform
    // the pigment exactly like the underlying mesh, including across UV islands and seams.
    internal sealed class SkinPatch
    {
        internal sealed class Source
        {
            public readonly SkinnedMeshRenderer Skin;
            public readonly Vector3[] Rest;
            public readonly BoneWeight[] Weights;
            public readonly Matrix4x4[] Bind;
            public readonly Transform[] Bones;
            public readonly List<Vector3> World;
            public readonly int[][] Faces;
            readonly string[] surfaces;
            readonly Vector2[] uv;
            readonly SwatProfile.SurfaceRegion[] regions;

            public Source(SkinnedMeshRenderer skin, SwatProfile profile)
            {
                Skin = skin;
                var mesh = skin.sharedMesh;
                Rest = mesh.vertices;
                Weights = mesh.boneWeights;
                Bind = mesh.bindposes;
                Bones = skin.bones;
                World = new List<Vector3>(Rest.Length);
                Faces = new int[mesh.subMeshCount][];
                surfaces = profile.impactSurfaces;
                if (surfaces == null || surfaces.Length != Faces.Length)
                    throw new System.ArgumentException("D2 needs one impact surface per submesh", nameof(surfaces));
                regions = profile.regions;
                uv = mesh.uv;
                for (int i = 0; i < Faces.Length; ++i)
                    Faces[i] = mesh.GetTriangles(i);
            }

            public string SurfaceAt(Contact contact)
            {
                if (regions != null && uv.Length == Rest.Length)
                {
                    var face = Faces[contact.Part];
                    int i = contact.Face;
                    var b = contact.Bary;
                    Vector2 point = uv[face[i]] * b.x + uv[face[i+1]] * b.y + uv[face[i+2]] * b.z;
                    foreach (var region in regions)
                        if (region.submesh == contact.Part && region.uv.Contains(point)) return region.surface;
                }
                return surfaces[contact.Part];
            }

            public void Search(Mesh temp, Vector3 hit, Vector3 direction, ref Contact result)
            {
                if (!Skin || !Skin.enabled || !Skin.gameObject.activeInHierarchy || Weights.Length != Rest.Length) return;
                Skin.BakeMesh(temp);
                temp.GetVertices(World);
                var matrix = Skin.transform.localToWorldMatrix;
                for (int v = 0; v < World.Count; ++v) World[v] = matrix.MultiplyPoint3x4(World[v]);
                for (int i = 0; i < Faces.Length; ++i)
                {
                    if (surfaces[i] == "none") continue;
                    var tri = Faces[i];
                    for (int j = 0; j < tri.Length; j += 3)
                    {
                        Vector3 a = World[tri[j]], b = World[tri[j+1]], c = World[tri[j+2]];
                        var normal = Vector3.Cross(b - a, c - a);
                        if (normal.sqrMagnitude < 1e-14f) continue;
                        normal.Normalize();
                        float denom = Vector3.Dot(normal, direction);
                        if (denom > -.015f) continue;
                        float t = Vector3.Dot(a - hit, normal) / denom;
                        // Entering face along the actual shot, within the hitbox padding.
                        if (t >= -.14f && t <= .16f && t < result.Score)
                        {
                            var at = hit + t * direction;
                            var uvw = Barycentric(at, a, b, c);
                            if (Mathf.Min(uvw.x, Mathf.Min(uvw.y, uvw.z)) >= 0)
                                result = new Contact(this, i, j, at, normal, uvw, t);
                        }
                        // A grazing shot may miss triangles while touching a capsule.
                        // Only accept a nearby visible point, never a distant preset socket.
                        if (result.Score <= .16f) continue;
                        var near = Closest(hit, a, b, c, normal);
                        float distance = Vector3.Distance(hit, near);
                        if (distance < .07f && 1 + distance < result.Score)
                            result = new Contact(this, i, j, near, normal, Barycentric(near, a, b, c), 1 + distance);
                    }
                }
            }
        }

        internal struct Contact
        {
            public Source Source;
            public int Part, Face;
            public Vector3 Point, Normal, Bary;
            public float Score;

            public Contact(Source src, int part, int face, Vector3 at, Vector3 n, Vector3 uvw, float score)
            {
                Source = src; Part = part; Face = face; Point = at; Normal = n; Bary = uvw; Score = score;
            }
        }

        static Vector3 Barycentric(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            var n = Vector3.Cross(b - a, c - a);
            float inv = 1 / n.sqrMagnitude;
            float x = Vector3.Dot(Vector3.Cross(b - p, c - p), n) * inv;
            float y = Vector3.Dot(Vector3.Cross(c - p, a - p), n) * inv;
            return new Vector3(x, y, 1 - x - y);
        }

        static Vector3 Edge(Vector3 p, Vector3 a, Vector3 b)
        {
            var ab = b - a;
            return a + ab * Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude);
        }

        static Vector3 Closest(Vector3 p, Vector3 a, Vector3 b, Vector3 c, Vector3 n)
        {
            var q = p - n * Vector3.Dot(p - a, n);
            var f = Barycentric(q, a, b, c);
            if (f.x >= 0 && f.y >= 0 && f.z >= 0) return q;
            Vector3 x = Edge(p, a, b), y = Edge(p, a, c), z = Edge(p, b, c);
            var nearest = (p - x).sqrMagnitude < (p - y).sqrMagnitude ? x : y;
            return (p - nearest).sqrMagnitude < (p - z).sqrMagnitude ? nearest : z;
        }

        readonly Mesh mesh = new Mesh { name = "D2 skin patch" };
        readonly SkinnedMeshRenderer renderer = new GameObject("D2 skin mark").AddComponent<SkinnedMeshRenderer>();
        readonly List<Vector3> rest = new List<Vector3>(), uv = new List<Vector3>();
        readonly List<BoneWeight> weights = new List<BoneWeight>();
        readonly List<int> indices = new List<int>();
        Contact anchor;

        public void Set(Contact hit, Material material, float radius)
        {
            anchor = hit;
            var src = hit.Source;
            var tri = src.Faces[hit.Part];
            var tangent = Vector3.Cross(Mathf.Abs(hit.Normal.y) > .9f ? Vector3.right : Vector3.up,
                hit.Normal).normalized;
            var bitangent = Vector3.Cross(hit.Normal, tangent);
            rest.Clear(); uv.Clear(); weights.Clear(); indices.Clear();
            void Face(int j)
            {
                for (int k = 0; k < 3; ++k)
                {
                    int v = tri[j + k];
                    var delta = (src.World[v] - hit.Point) / radius;
                    indices.Add(rest.Count);
                    rest.Add(src.Rest[v]);
                    weights.Add(src.Weights[v]);
                    uv.Add(new Vector3(Vector3.Dot(delta, tangent), Vector3.Dot(delta, bitangent),
                        Vector3.Dot(delta, hit.Normal)));
                }
            }

            Face(hit.Face); // The first three vertices always contain the measured contact.
            for (int j = 0; j < tri.Length; j += 3)
            {
                if (j == hit.Face) continue;
                var a = src.World[tri[j]];
                var b = src.World[tri[j+1]];
                var c = src.World[tri[j+2]];
                var n = Vector3.Cross(b - a, c - a).normalized;
                if (Vector3.Dot(n, hit.Normal) < .3f) continue;
                if ((Closest(hit.Point, a, b, c, n) - hit.Point).sqrMagnitude < 2 * radius * radius) Face(j);
            }
            mesh.Clear();
            mesh.SetVertices(rest);
            mesh.SetUVs(0, uv);
            mesh.boneWeights = weights.ToArray();
            mesh.bindposes = src.Bind;
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            renderer.transform.SetParent(src.Skin.transform, false);
            renderer.gameObject.layer = src.Skin.gameObject.layer;
            renderer.sharedMaterial = material;
            renderer.bones = src.Bones;
            renderer.rootBone = src.Skin.rootBone;
            renderer.sharedMesh = mesh;
            renderer.localBounds = src.Skin.localBounds;
            renderer.quality = src.Skin.quality;
            renderer.updateWhenOffscreen = true;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.gameObject.SetActive(true);
        }

        // Expensive independent checks, only called by diagnostics/tests.
        public Vector3 Sample(Mesh temp, List<Vector3> vertices, bool original)
        {
            var skin = original ? anchor.Source.Skin : renderer;
            skin.BakeMesh(temp);
            temp.GetVertices(vertices);
            var tri = anchor.Source.Faces[anchor.Part];
            Vector3 V(int i) => vertices[original ? tri[anchor.Face + i] : i];
            return skin.transform.TransformPoint(V(0) * anchor.Bary.x + V(1) * anchor.Bary.y + V(2) * anchor.Bary.z);
        }

        public void Hide() => renderer.gameObject.SetActive(false);

        public void Dispose()
        {
            if (renderer) SkinContacts.Release(renderer.gameObject);
            SkinContacts.Release(mesh);
        }
    }
}
