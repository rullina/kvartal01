using System;
using System.Collections.Generic;
using UnityEngine;
using static Kvartal.Game.WoundVisuals.StainProjection;

// Standalone .NET executable. Compile with StainProjection.cs and the pinned UnityEngine.CoreModule.dll.
static class ProjectionChecks
{
    static int checks;

    static void Require(bool valid, string what)
    {
        ++checks;
        if (!valid) throw new InvalidOperationException(what);
    }

    static void Main()
    {
        var points = new List<Vector3> { Vector3.zero, Vector3.right, Vector3.up,
            Vector3.forward * .2f, Vector3.right + Vector3.forward * .2f, Vector3.up + Vector3.forward * .2f };
        var faces = new List<int> { 0, 0, 0, 3, 4, 5, 0, 1, 2, 2, 1, 0 };
        var hit = Find(points, faces, new Vector3(.2f, .3f, .04f));
        Require(hit.Face == 6 && Mathf.Abs(hit.Distance2 - .0016f) < 1e-6f, "Nearest face and distance");
        Require(hit.Point == new Vector3(.2f,.3f,0) && hit.Normal == Vector3.forward, "Contact and winding");
        Require(Find(points, faces, new Vector3(.52f,.52f,.02f)).Point == new Vector3(.5f,.5f,0), "Edge");
        Require(Find(points, faces, new Vector3(-.1f,-.15f,0)).Point == Vector3.zero, "Vertex");
        Require(Find(points, faces, Vector3.one * 3).Face < 0, "Remote hit");
        Require(Find(points, faces, new Vector3(float.NaN,0,0)).Face < 0, "Invalid hit");
        Require(Find(points, new List<int>{0,0,0}, Vector3.zero).Face < 0, "Degenerate surface");
        var ids = new List<int>();
        var uv = new List<Vector3>();
        Select(points, faces, hit, ids, uv);
        Require(ids.Count == 3 && ids[0] == 0 && ids[2] == 2, "No opposite, remote or degenerate triangles");
        Require((uv[0] * .5f + uv[1] * .2f + uv[2] * .3f).sqrMagnitude < 1e-10f, "Dye centered at contact");

        // Randomly rotate, scale and translate the surface. Projection is metric and independent of UV islands.
        var random = new System.Random(35);
        float Next() => (float)random.NextDouble();
        for (int i = 0; i < 500; ++i)
        {
            Vector3 n = new Vector3(Next() - .5f, Next() - .5f, Next() - .5f).normalized;
            Vector3 x = Vector3.Cross(n, Mathf.Abs(n.y) < .95f ? Vector3.up : Vector3.right).normalized;
            Vector3 y = Vector3.Cross(n, x);
            Vector3 a = new Vector3(Next(), Next(), Next()) * 30;
            points[0] = a;
            points[1] = a + x * (.2f + Next());
            points[2] = a + y * (.2f + Next());
            Vector3 center = (a + points[1] + points[2]) / 3;
            var tri = new List<int>{0,1,2};
            hit = Find(points, tri, center + .08f * n);
            Require((hit.Point - center).sqrMagnitude < 1e-9f, "Random pose");
            ids.Clear();
            uv.Clear();
            Select(points, tri, hit, ids, uv);
            Require(ids.Count == 3 && (uv[0] + uv[1] + uv[2]).sqrMagnitude < 1e-8f, "Pose-local offset");
        }
        faces.Clear();
        for (int i = 0; i < MaxTriangles + 200; ++i) faces.AddRange(new[]{0,1,2});
        ids.Clear();
        uv.Clear();
        Select(points, faces, hit, ids, uv);
        Require(ids.Count == MaxTriangles * 3 && ids.Count == uv.Count, "Patch budget");
        Console.WriteLine($"PASS {checks} projection checks");
    }
}
