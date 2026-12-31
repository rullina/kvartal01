using System.Collections.Generic;
using UnityEngine;

namespace Kvartal.Game.WoundVisuals
{
    // Project once in the hit pose. Preserve vertex indices for each subsequent pose.
    internal static class StainProjection
    {
        internal const int MaxTriangles = 512;
        internal const float Reach = .28f;
        const float Radius = .165f;

        internal struct Contact
        {
            internal Vector3 Point, Normal;
            internal float Distance2;
            internal int Face;
        }

        static Vector3 Edge(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 edge = b - a;
            return a + edge * Mathf.Clamp01(Vector3.Dot(p - a, edge) / edge.sqrMagnitude);
        }

        static Vector3 Closest(Vector3 p, Vector3 a, Vector3 b, Vector3 c, Vector3 n)
        {
            Vector3 q = p - n * Vector3.Dot(p - a, n);
            if (Vector3.Dot(Vector3.Cross(b - a, q - a), n) >= 0 &&
                Vector3.Dot(Vector3.Cross(c - b, q - b), n) >= 0 &&
                Vector3.Dot(Vector3.Cross(a - c, q - c), n) >= 0) return q;
            Vector3 x = Edge(p, a, b), y = Edge(p, b, c), z = Edge(p, c, a);
            Vector3 best = (x - p).sqrMagnitude < (y - p).sqrMagnitude ? x : y;
            return (best - p).sqrMagnitude < (z - p).sqrMagnitude ? best : z;
        }

        internal static Contact Find(List<Vector3> world, List<int> faces, Vector3 point)
        {
            var best = new Contact { Distance2 = Reach * Reach, Face = -1 };
            for (int i = 0; i < faces.Count; i += 3)
            {
                Vector3 a = world[faces[i]], b = world[faces[i + 1]], c = world[faces[i + 2]];
                Vector3 n = Vector3.Cross(b - a, c - a).normalized;
                if (n.sqrMagnitude < .5f) continue;
                Vector3 q = Closest(point, a, b, c, n);
                float distance = (q - point).sqrMagnitude;
                if (!(distance < best.Distance2)) continue;
                best = new Contact { Point = q, Normal = n, Distance2 = distance, Face = i };
            }
            return best;
        }

        internal static void Select(List<Vector3> world, List<int> faces, Contact hit,
            List<int> vertices, List<Vector3> uv)
        {
            var near = new List<(float distance, int face)>();
            Vector3 n = hit.Normal;
            Vector3 x = Vector3.Cross(Mathf.Abs(n.y) < .95f ? Vector3.up : Vector3.right, n).normalized;
            Vector3 y = Vector3.Cross(n, x);
            for (int i = 0; i < faces.Count; i += 3)
            {
                Vector3 a = world[faces[i]], b = world[faces[i + 1]], c = world[faces[i + 2]];
                Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
                if (Vector3.Dot(n, normal) < .18f) continue;
                float d = (Closest(hit.Point, a, b, c, normal) - hit.Point).sqrMagnitude;
                if (d <= Radius * Radius) near.Add((i == hit.Face ? -1 : d, i));
            }
            // Keep the contact even on dense meshes. Discard distant triangles first.
            near.Sort();
            for (int i = 0; i < Mathf.Min(near.Count, MaxTriangles); ++i)
            for (int j = 0; j < 3; ++j)
            {
                int v = faces[near[i].face + j];
                Vector3 d = world[v] - hit.Point;
                vertices.Add(v);
                uv.Add(new Vector3(Vector3.Dot(d, x), Vector3.Dot(d, y), Vector3.Dot(d, n)));
            }
        }
    }
}
