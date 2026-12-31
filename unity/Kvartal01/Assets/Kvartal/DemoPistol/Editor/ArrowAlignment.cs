using System;
using System.IO;
using Unity.Collections;
using UnityEditor;
using UnityEngine;

namespace Kvartal.DemoPistol.Editor
{
    public static class ArrowAlignment
    {
        const float Length = .77f;

        // The supplied FBX disables read/write. Read once in the editor without reimporting it.
        public static Vector3[] Read(Mesh mesh)
        {
            using var data = MeshUtility.AcquireReadOnlyMeshData(mesh);
            using var points = new NativeArray<Vector3>(mesh.vertexCount, Allocator.Temp);
            data[0].GetVertices(points);
            return points.ToArray();
        }

        // The broad vanes occupy the rear fifth. Detect handedness after import and anchor
        // the actual front vertex, not the pivot or the asymmetric bounds centre.
        public static void Fit(Vector3[] points, out Vector3 tip, out Vector3 axis, out float scale)
        {
            if (points.Length == 0) throw new InvalidDataException("Empty arrow.");
            Vector3 min = points[0], max = points[0];
            foreach (var p in points)
            {
                if (!float.IsFinite(p.sqrMagnitude)) throw new InvalidDataException("Invalid arrow vertices.");
                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
            }
            Vector3 size = max - min;
            int along = size.x > size.y ? 0 : 1;
            if (size.z > size[along]) along = 2;
            float span = size[along];
            int a = (along + 1) % 3, b = (along + 2) % 3;
            if (span < 1e-5f || span < 10 * Math.Max(size[a], size[b]))
                throw new InvalidDataException("Expected a long, straight arrow.");
            float Width(float end)
            {
                Vector3 lo = max, hi = min;
                foreach (var p in points)
                {
                    if (Math.Abs(p[along] - end) > span * .2f) continue;
                    lo = Vector3.Min(lo, p);
                    hi = Vector3.Max(hi, p);
                }
                return Math.Max(hi[a] - lo[a], hi[b] - lo[b]);
            }
            float low = Width(min[along]), high = Width(max[along]);
            if (Math.Max(low, high) <= 2 * Math.Min(low, high))
                throw new InvalidDataException("Cannot distinguish arrowhead from fletching.");
            axis = Vector3.zero;
            axis[along] = low > high ? 1 : -1;
            tip = points[0];
            foreach (var p in points)
                if (Vector3.Dot(p - tip, axis) > 0) tip = p;
            scale = Length / span;
        }

        public static void Verify(Transform model, Vector3[] points, Vector3 tip)
        {
            float minZ = float.PositiveInfinity, maxZ = float.NegativeInfinity;
            foreach (var p in points)
            {
                float z = model.TransformPoint(p).z;
                minZ = Math.Min(z, minZ);
                maxZ = Math.Max(z, maxZ);
            }
            if (model.TransformPoint(tip).magnitude > .0001f || Math.Abs(maxZ) > .0001f ||
                Math.Abs(minZ + Length) > .0001f)
                throw new InvalidDataException("Expected arrow tip at zero and nock at -0.77 m.");
        }
    }
}
