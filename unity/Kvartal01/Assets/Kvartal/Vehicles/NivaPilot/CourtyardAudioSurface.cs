using System;
using System.Collections.Generic;
using Kvartal.DemoAudio;
using UnityEngine;

namespace Kvartal.Vehicles.Pilot
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider))]
    public sealed class CourtyardAudioSurface : MonoBehaviour
    {
        public Footing footing = Footing.Hard;

        // Rebuild synchronously before exposing a changed floor or tile set. BeginWalkFloor(null) clears it.
        MeshCollider floor;
        Mesh mesh;
        Dictionary<(int, int), List<Face>> bins;
        struct Face { public Vector3 a, b, c; public Footing kind; public string key; }

        public void BeginWalkFloor(MeshCollider collider)
        {
            floor = collider;
            mesh = floor ? floor.sharedMesh : null;
            bins = new Dictionary<(int, int), List<Face>>();
        }

        static int Bin(float x) => Mathf.FloorToInt(x / 16f);
        static bool Valid(Vector3 p) => Math.Abs(p.x) < 100000 && Math.Abs(p.z) < 100000 && Mix.Finite(p.y);

        // Ground, road seams and playing surfaces use floor-local metres.
        public void AddGround(Vector3 localOrigin, Vector3[] vertices, int[] indices, string key)
        {
            if (!mesh || bins == null) return;
            if (vertices == null || indices == null || indices.Length == 0 || indices.Length % 3 != 0) { mesh = null; return; }
            var kind = (key == "terrain_grass" || key == "stadium_grass") ? Footing.Grass :
                       key == "gravel_road" ? Footing.Gravel : Footing.Hard;
            for (int i = 0; i < indices.Length; i += 3)
            {
                int u = indices[i], v = indices[i + 1], w = indices[i + 2];
                if ((uint)u >= vertices.Length || (uint)v >= vertices.Length || (uint)w >= vertices.Length)
                { mesh = null; return; }
                var a = vertices[u] + localOrigin;
                var b = vertices[v] + localOrigin;
                var c = vertices[w] + localOrigin;
                if (!Valid(a) || !Valid(b) || !Valid(c)) { mesh = null; return; }
                int x0 = Bin(Math.Min(a.x, Math.Min(b.x, c.x))), x1 = Bin(Math.Max(a.x, Math.Max(b.x, c.x)));
                int z0 = Bin(Math.Min(a.z, Math.Min(b.z, c.z))), z1 = Bin(Math.Max(a.z, Math.Max(b.z, c.z)));
                // Pinned ground faces span at most 20.28 m. Reject unbounded imports.
                if (x1 - x0 > 3 || z1 - z0 > 3) { mesh = null; return; }
                for (int x = x0; x <= x1; ++x)
                for (int z = z0; z <= z1; ++z)
                {
                    if (!bins.TryGetValue((x, z), out var list)) bins[(x, z)] = list = new List<Face>();
                    list.Add(new Face { a = a, b = b, c = c, kind = kind, key = key });
                }
            }
        }

        static double Side(Vector3 a, Vector3 b, Vector3 p) =>
            ((double)b.x - a.x) * (p.z - (double)a.z) - ((double)b.z - a.z) * (p.x - (double)a.x);

        internal Footing ResolveFootstep(Collider source, Vector3 point)
        {
            if (bins == null) return footing;
            if (source != floor) return Footing.Hard;
            return TryTerrain(point, out _, out _, out _, out var kind) ? kind : Footing.Hard;
        }

        // The welded collider has no render material IDs. Resolve the source triangle
        // within 15 cm of the actual contact. Ambiguous seams have no surface key.
        internal bool TryTerrain(Vector3 point, out string key, out Vector3 matched,
            out Vector3 normal, out Footing kind)
        {
            key = null;
            normal = matched = default;
            kind = Footing.Hard;
            if (!isActiveAndEnabled || !floor || !mesh || floor.sharedMesh != mesh || bins == null) return false;
            var p = floor.transform.InverseTransformPoint(point);
            if (!Valid(p) || !bins.TryGetValue((Bin(p.x), Bin(p.z)), out var list)) return false;
            Face chosen = default;
            double best = double.NegativeInfinity;
            double other = double.NegativeInfinity;
            foreach (var f in list)
            {
                double u = Side(f.b, f.c, p), v = Side(f.c, f.a, p), w = Side(f.a, f.b, p);
                if ((u < 0 || v < 0 || w < 0) && (u > 0 || v > 0 || w > 0)) continue;
                double area = u + v + w;
                if (Math.Abs(area) < 1e-8) continue;
                double height = (u * f.a.y + v * f.b.y + w * f.c.y) / area;
                if (Math.Abs(height - p.y) > .15) continue;
                if (string.IsNullOrEmpty(f.key) || (chosen.key != null && chosen.kind != f.kind)) return false;

                // Compare the highest two distinct keys only after seeing every eligible face.
                if (height > best)
                {
                    if (f.key != chosen.key) other = best;
                    best = height;
                    chosen = f;
                }
                else if (f.key != chosen.key) other = Math.Max(other, height);
            }
            if (chosen.key == null || best - other <= .001) return false;
            Vector3 up = Vector3.Cross(chosen.b - chosen.a, chosen.c - chosen.a).normalized;
            if (Mathf.Abs(up.y) < .001f) return false;
            key = chosen.key;
            kind = chosen.kind;
            matched = floor.transform.TransformPoint(new Vector3(p.x, (float)best, p.z));
            normal = floor.transform.TransformDirection(up.y > 0 ? up : -up);
            return true;
        }
    }
}
