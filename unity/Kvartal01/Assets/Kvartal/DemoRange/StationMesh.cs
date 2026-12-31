using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Stage = Kvartal.School.Destruction.StationMaterialStage;

namespace Kvartal.DemoRange
{
    // A single mesh per sample. Rebuild only when an intact cell cracks or disappears.
    // Every face uses the same local frame as its box collider, including tipped crates.
    internal sealed class StationMesh
    {
        readonly Mesh mesh;
        readonly MeshRenderer renderer;
        readonly List<Vector3> vertices;
        readonly List<int> faces;
        readonly List<int> marks;
        readonly Vector3 center;
        readonly StationBreakage state;
        readonly bool glass;

        public StationMesh(GameObject host, StationBreakage state, Vector3 center, Material finish, Material line)
        {
            this.center = center;
            this.state = state;
            glass = state.Kind == FractureKind.Glass;
            int count = state.Grid.Count;
            vertices = new List<Vector3>(count * 56);
            faces = new List<int>(count * 36);
            marks = new List<int>(count * 48);
            mesh = new Mesh { name = "School " + state.Kind };
            mesh.MarkDynamic();
            host.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = host.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = new[] { finish, line };
            if (glass) renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        public void Dispose()
        {
            if (Application.isPlaying) Object.Destroy(mesh);
            else Object.DestroyImmediate(mesh);
        }

        public void Rebuild()
        {
            var grid = state.Grid;
            // D2 owns the unbroken pane and the frame.
            renderer.enabled = state.IsAlive && (!glass || !grid.UseOriginal);
            if (!renderer.enabled) return;
            vertices.Clear();
            faces.Clear();
            marks.Clear();
            for (int i = 0; i < grid.Count; i++)
            {
                if (!grid.IsIntact(i)) continue;
                var cell = grid[i];
                var p = center + new Vector3(cell.X, cell.Y, cell.Z);
                var x = Vector3.right * (.5f * cell.SizeX);
                var y = Vector3.up * (.5f * cell.SizeY);
                var z = Vector3.forward * (.5f * cell.SizeZ);
                // Draw transparent faces only on the two sides of the pane. Internal
                // box faces would show a rectangular lattice through intact glass.
                if (glass)
                {
                    Pair(p, z, x, y, true, false);
                    GlassCracks(p, cell);
                    continue;
                }
                // Mortar, plank joints and splits stay on surviving cells.
                bool thinX = state.Kind == FractureKind.Brick || state.Kind == FractureKind.Wood;
                bool split = state.CellStage(i) == Stage.Cracked;
                Pair(p, x, y, z, thinX, split);
                Pair(p, y, z, x, false, false);
                Pair(p, z, x, y, !thinX, split);
            }
            mesh.Clear(false);
            mesh.SetVertices(vertices);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(faces, 0, false);
            mesh.SetTriangles(marks, 1, false);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        void GlassCracks(Vector3 p, FractureCell cell)
        {
            var grid = state.Grid;
            for (int i = 0; i < grid.Count; ++i)
            {
                if (grid.IsIntact(i)) continue;
                var gap = grid[i];
                float dx = gap.X - cell.X, dy = gap.Y - cell.Y;
                float xOverlap = .5f * (cell.SizeX + gap.SizeX) - Mathf.Abs(dx);
                float yOverlap = .5f * (cell.SizeY + gap.SizeY) - Mathf.Abs(dy);
                if (xOverlap < -.0001f || yOverlap < -.0001f || Mathf.Max(xOverlap, yOverlap) < .01f) continue;
                // A short fork from the shared edge toward the centre of the survivor.
                Vector3 edge = new Vector3(Mathf.Clamp(dx, -.5f * cell.SizeX, .5f * cell.SizeX),
                    Mathf.Clamp(dy, -.5f * cell.SizeY, .5f * cell.SizeY), 0);
                var tangent = Vector3.Cross(Vector3.forward, edge.normalized);
                var bend = edge * .58f + tangent * .011f;
                for (int side = -1; side <= 1; side += 2)
                {
                    var face = p + Vector3.forward * (side * (.5f * cell.SizeZ + .0005f));
                    var width = tangent * (side * .00085f);
                    Quad(marks, face + (edge + bend) * .5f, (edge - bend) * .5f, width);
                    Quad(marks, face + bend * .5f, bend * .5f, width);
                    var tip = edge * .28f + tangent * .035f;
                    Quad(marks, face + (tip + bend) * .5f, (bend - tip) * .5f, width * .6f);
                }
            }
        }

        void Pair(Vector3 p, Vector3 normal, Vector3 u, Vector3 v, bool front, bool split)
        {
            for (int sign = -1; sign <= 1; sign += 2)
            {
                var n = normal * sign;
                var a = u * sign;
                var b = v;
                var origin = p + n;
                Quad(faces, origin, a, b);
                if (!front || glass) continue;
                origin += n.normalized * .0007f;
                var seam = b.normalized * .002f;
                Quad(marks, origin - b + seam, a, seam);
                seam = a.normalized * .002f;
                Quad(marks, origin - a + seam, seam, b);
                if (!split) continue;
                var start = origin - a * .7f + b * .56f;
                var bend = origin + a * .12f + b * .09f;
                var end = origin + a * .61f - b * .76f;
                Quad(marks, (start + bend) * .5f, (bend - start) * .5f, b.normalized * .006f);
                Quad(marks, (bend + end) * .5f, (end - bend) * .5f, a.normalized * .006f);
            }
        }

        void Quad(List<int> indices, Vector3 p, Vector3 a, Vector3 b)
        {
            int i = vertices.Count;
            vertices.Add(p - a - b);
            vertices.Add(p + a - b);
            vertices.Add(p + a + b);
            vertices.Add(p - a + b);
            indices.Add(i); indices.Add(i + 1); indices.Add(i + 2);
            indices.Add(i); indices.Add(i + 2); indices.Add(i + 3);
        }
    }
}
