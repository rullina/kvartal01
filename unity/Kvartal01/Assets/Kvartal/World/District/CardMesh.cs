using System;
using System.Collections.Generic;

namespace Kvartal.World.District
{
    /// <summary>
    /// Canopy leaf card (<c>_make_card_mesh</c>) with three vertical planes through the center at 0°, 60°, 120° and one horizontal plane.
    /// Spherical normals use normalized (v · (1, 0.8, 1) + (0, 0.35, 0)). Four quads with 6 vertices each.
    /// </summary>
    public static class CardMesh
    {
        public static readonly V3[] Vertices;
        public static readonly V3[] Normals;
        public static readonly double[][] Uvs;

        static CardMesh()
        {
            var quads = new List<V3[]>();
            for (int i = 0; i < 3; i++)
            {
                double a = i * Math.PI / 3.0;
                V3 r = new V3(Math.Cos(a), 0, Math.Sin(a)) * 0.5;
                quads.Add(new[] { -r + new V3(0, -0.5, 0), r + new V3(0, -0.5, 0), r + new V3(0, 0.5, 0), -r + new V3(0, 0.5, 0) });
            }
            quads.Add(new[] { new V3(-0.5, 0.05, -0.5), new V3(0.5, 0.05, -0.5), new V3(0.5, 0.05, 0.5), new V3(-0.5, 0.05, 0.5) });
            double[][] uv = { new[] { 0.0, 1.0 }, new[] { 1.0, 1.0 }, new[] { 1.0, 0.0 }, new[] { 0.0, 0.0 } };
            int[] idx = { 0, 1, 2, 0, 2, 3 };
            var vs = new List<V3>(); var ns = new List<V3>(); var us = new List<double[]>();
            foreach (V3[] q in quads)
                foreach (int k in idx)
                {
                    V3 v = q[k];
                    vs.Add(v);
                    ns.Add((new V3(v.X, v.Y * 0.8, v.Z) + new V3(0, 0.35, 0)).Normalized());
                    us.Add(uv[k]);
                }
            Vertices = vs.ToArray(); Normals = ns.ToArray(); Uvs = us.ToArray();
        }
    }
}
