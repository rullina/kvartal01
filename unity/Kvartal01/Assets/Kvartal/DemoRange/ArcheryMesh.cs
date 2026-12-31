using System.Collections.Generic;
using UnityEngine;

namespace Kvartal.DemoRange
{
    // Rings follow the centreline. A square profile has bevels, a round one is elliptical.
    internal sealed partial class ArcheryMesh
    {
        const int Sides = 12;
        readonly List<Vector3> vertices = new();
        readonly List<Color32> paint = new();
        readonly List<int> triangles = new();
        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        static readonly Color32
            Carbon = new(52,59,66,135), Edge = new(102,116,126,180),
            Steel = new(174,186,188,222), Black = new(26,30,35,70),
            Walnut = new(136,73,44,80), Maple = new(212,153,85,94),
            Orange = new(250,96,26,75), Ivory = new(244,222,175,70),
            Canvas = new(80,86,74,16), Leather = new(90,68,53,48),
            Fabric = new(43,48,49,24), Stitch = new(158,134,94,28);

        static Vector3 V(float x, float y, float z) => new(x, y, z);

        readonly struct Ring
        {
            public readonly Vector3 Centre;
            public readonly float A, B;
            public Ring(Vector3 centre, float a, float b) => (Centre, A, B) = (centre, a, b);
        }

        static Ring R(float x, float y, float z, float a, float b) => new(V(x, y, z), a, b);
        static float Profile(float c) => Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), .32f);

        void Loft(Color32 color, Vector3 width, bool square, params Ring[] rings)
        {
            int first = vertices.Count;
            for (int j = 0; j < rings.Length; ++j)
            {
                Ring ring = rings[j];
                Vector3 tangent = (rings[Mathf.Min(j + 1, rings.Length - 1)].Centre -
                                   rings[Mathf.Max(0, j - 1)].Centre).normalized;
                Vector3 b = Vector3.Cross(tangent, width).normalized;
                Vector3 a = Vector3.Cross(b, tangent);
                for (int k = 0; k < Sides; ++k)
                {
                    float theta = (k + .5f) * (2 * Mathf.PI / Sides);
                    float x = Mathf.Cos(theta), y = Mathf.Sin(theta);
                    if (square) { x = Profile(x); y = Profile(y); }
                    vertices.Add(ring.Centre + a * (ring.A * x) + b * (ring.B * y));
                    paint.Add(color);
                }
                if (j == 0) continue;
                int prev = first + (j - 1) * Sides;
                for (int k = 0; k < Sides; ++k)
                {
                    int p = prev + k, q = prev + (k + 1) % Sides;
                    Tri(p, q, p + Sides);
                    Tri(p + Sides, q, q + Sides);
                }
            }
            Cap(first, true, color);
            Cap(vertices.Count - Sides * 2, false, color);
        }

        void Cap(int from, bool reverse, Color32 color)
        {
            int start = vertices.Count;
            for (int i = 0; i < Sides; i++)
            {
                vertices.Add(vertices[from + i]);
                paint.Add(color);
                if (i >= 2) Tri(start, start + i - (reverse ? 0 : 1), start + i - (reverse ? 1 : 0));
            }
        }

        void Tri(int a, int b, int c)
        {
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
        }

        void Rod(Color32 c, Vector3 p, Vector3 q, float r)
        {
            var width = Mathf.Abs((q - p).normalized.x) < .9f ? X : Y;
            Loft(c, width, false, new Ring(p, r, r), new Ring(q, r, r));
        }

        void Block(Color32 c, float x, float y, float z, float w, float h, float depth) =>
            Loft(c, X, true, R(x,y,z-depth/2,w/2,h/2), R(x,y,z+depth/2,w/2,h/2));

        // Rest-space coordinates stay attached to bending limbs. Z blends birch.
        // W gives the charcoal weave's brightness before conversion to linear light.
        Vector4 Finish(int i)
        {
            var c = paint[i];
            var p = vertices[i];
            float wood = c.Equals(Walnut) ? .78f : c.Equals(Maple) ? .34f : 0;
            if (wood > 0) return new Vector4(p.y / 240, (p.x + .5f * p.z) / 126, wood, 0);
            float cloth = c.Equals(Fabric) ? 35 : c.Equals(Leather) ? 48 :
                c.Equals(Canvas) ? 58 : c.Equals(Stitch) ? 114 : 0;
            if (cloth == 0) return Vector4.zero;
            return new Vector4(p.y + .32f * p.x - .54f * p.z, p.x + .7f * p.z, 0, cloth / 255);
        }

        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetColors(paint);
            var finish = new List<Vector4>(vertices.Count);
            for (int i = 0; i < vertices.Count; ++i) finish.Add(Finish(i));
            mesh.SetUVs(0, finish);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            return mesh;
        }

        public void Cord()
        {
            Rod(Ivory, Vector3.zero, Z, 1.65f);
            Rod(Black, Vector3.zero, Z * .14f, 2.05f);
            Rod(Orange, Z * .12f, Z * .15f, 2.25f);
            Rod(Black, Z * .91f, Z, 2.2f);
        }

        public void Shaft(bool bolt)
        {
            float end = bolt ? 490 : 770;
            Rod(Carbon, Z * 8, Z * (end - 37), 4.5f);
            Rod(Orange, Vector3.zero, Z * 17, 4.85f);
            Rod(Ivory, Z * 21, Z * 26, 4.65f);
            Rod(Orange, Z * 111, Z * 118, 4.65f);
            Rod(Maple, Z * (end - 47), Z * (end - 33), 5);
            Loft(Steel, X, false, R(0,0,end-34,5,5), R(0,0,end-21,6,6), R(0,0,end,.5f,.5f));
            for (int i = 0; i < 3; ++i)
            {
                var turn = Quaternion.AngleAxis(i * 120 + (bolt ? 60 : 0), Z);
                Vector3 up = turn * Y;
                Loft(i == 0 ? Orange : Ivory, turn * X, true,
                    new Ring(up * 5 + Z * 29, .65f, 1.5f),
                    new Ring(up * 10 + Z * 38, .7f, 6.5f),
                    new Ring(up * 10 + Z * 53, .65f, 6.5f),
                    new Ring(up * 5 + Z * 106, .45f, 1.5f));
            }
        }
    }
}
