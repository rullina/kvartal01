using System;
using System.Collections.Generic;
using Kvartal.Vehicles.Drive;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kvartal.Vehicles.Pilot
{
    // Original geometry, in metres. Batch fixed parts by finish and keep only animated pivots separate.
    static class PatrolBody
    {
        const int Paint = 0, Blue = 1, Black = 2, Steel = 3, Red = 4, Lens = 5;

        internal static Vector3 Hub(DriveSpec spec, int index)
        {
            float track = index % 2 == 0 ? spec.Tracks.X : spec.Tracks.Y;
            return new Vector3(track * (index < 2 ? -.5f : .5f), (float)spec.Radius,
                (float)spec.Wheelbase * (index % 2 == 0 ? .5f : -.5f));
        }

        public static Transform Create(Transform root, DriveSpec spec, List<Object> resources, Renderer[] lenses)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) throw new InvalidOperationException("Patrol body requires courtyard URP/Lit.");
            var palette = new[]
            {
                new Color32(222, 227, 219, 255), new Color32(20, 76, 185, 255),
                new Color32(32, 38, 46, 255), new Color32(123, 136, 146, 255),
                new Color32(220, 37, 34, 255), new Color32(255, 232, 168, 255)
            };
            var materials = new Material[palette.Length];
            for (int i = 0; i < materials.Length; i++)
            {
                var m = new Material(shader) { name = "Patrol finish " + i };
                m.SetColor("_BaseColor", palette[i]);
                m.SetFloat("_Smoothness", i == Black ? .16f : .52f);
                if (i == Steel) m.SetFloat("_Metallic", .55f);
                resources.Add(m);
                materials[i] = m;
            }

            var model = Node(root, "Patrol", Vector3.zero);
            var shell = new Parts();
            Shell(shell);
            Cabin(shell);
            shell.Attach(model, materials, resources);
            // FL, RL, FR, RR follow NivaMechanics.BrokenLampMask. A broken lens exposes its black housing.
            var headlamp = new Parts();
            headlamp.Disc(Lens, Vector3.zero, Vector3.forward, .109f, .03f);
            var tailLamp = new Parts();
            tailLamp.Box(Red, Vector3.zero, new Vector3(.145f, .225f, .035f));
            for (int side = 0; side < 2; side++)
            {
                int sign = side == 0 ? -1 : 1;
                string suffix = side == 0 ? "L" : "R";
                lenses[side * 2] = headlamp.Attach(Node(model, "Headlamp" + suffix,
                    new Vector3(sign * .673f, .864f, 1.982f)), materials, resources);
                lenses[side * 2 + 1] = tailLamp.Attach(Node(model, "TailLamp" + suffix,
                    new Vector3(sign * .707f, .79f, -1.961f)), materials, resources);
            }

            var wheel = new Parts();
            float radius = (float)spec.Radius;
            wheel.Disc(Black, Vector3.zero, Vector3.right, radius, (float)spec.HalfWidth * 2);
            wheel.Disc(Steel, Vector3.zero, Vector3.right, radius * .62f, .204f);
            wheel.Disc(Black, Vector3.zero, Vector3.right, .105f, .217f);
            for (int i = 0; i < 6; i++)
                wheel.Disc(Black, Quaternion.AngleAxis(i * 60, Vector3.right) * Vector3.up * .157f,
                    Vector3.right, .03f, .21f);
            var wheels = new[] { "WheelFL", "WheelRL", "WheelFR", "WheelRR" };
            for (int i = 0; i < 4; i++)
                wheel.Attach(Node(model, wheels[i], Hub(spec, i)), materials, resources);
            var spare = Node(model, "Spare", new Vector3(.18f, 1.02f, -1.965f));
            spare.localRotation = Quaternion.Euler(0, 90, 0);
            wheel.Attach(spare, materials, resources);

            var steering = new Parts();
            for (int i = 0; i < 20; i++)
            {
                var turn = Quaternion.Euler(0, 0, i * 18);
                steering.Box(Black, turn * Vector3.up * .157f, new Vector3(.054f, .023f, .023f), turn);
            }
            steering.Box(Steel, Vector3.zero, new Vector3(.31f, .021f, .016f));
            steering.Disc(Black, Vector3.zero, Vector3.forward, .047f, .054f);
            var pivot = Node(model, "SteeringWheel", new Vector3(-.415f, 1.09f, .335f));
            pivot.localRotation = Quaternion.Euler(35, 0, 0);
            steering.Attach(pivot, materials, resources);
            var needle = new Parts();
            needle.Box(Red, Vector3.up * .021f, new Vector3(.005f, .049f, .005f));
            for (int i = 0; i < 2; i++)
            {
                var dial = Node(model, "GaugeNeedle" + (i + 1), Gauge(i));
                dial.localRotation = Quaternion.Euler(20, 0, 0);
                needle.Attach(dial, materials, resources);
            }
            return model;
        }

        static Transform Node(Transform parent, string name, Vector3 at)
        {
            var node = new GameObject(name).transform;
            node.SetParent(parent, false);
            node.gameObject.layer = parent.gameObject.layer;
            node.localPosition = at;
            return node;
        }

        static void Shell(Parts p)
        {
            p.Box(Black, 0, .426f, 0, 1.11f, .23f, 3.72f);
            p.Box(Paint, 0, .784f, 0, 1.18f, .65f, 3.8f);
            p.Box(Paint, 0, 1.034f, 1.31f, 1.44f, .202f, 1.28f);
            p.Box(Black, 0, .79f, 1.93f, .94f, .36f, .067f);
            for (int i = -4; i <= 4; i++)
                p.Box(Steel, i * .096f, .79f, 1.969f, .018f, .292f, .018f);

            p.Box(Paint, 0, 1.917f, -.665f, 1.695f, .088f, 2.52f);
            p.Box(Black, 0, 1.868f, -.665f, 1.714f, .022f, 2.55f);
            p.Box(Black, 0, 1.988f, .16f, 1.27f, .065f, .235f);
            p.Box(Red, -.374f, 2.062f, .16f, .462f, .102f, .205f);
            p.Box(Blue, .374f, 2.062f, .16f, .462f, .102f, .205f);
            p.Box(Paint, 0, 2.062f, .16f, .283f, .102f, .205f);
            p.Box(Paint, 0, .93f, -1.854f, 1.66f, .6f, .09f);
            p.Box(Blue, 0, 1.02f, -1.91f, 1.72f, .177f, .038f);
            p.Box(Paint, 0, 1.17f, .691f, 1.6f, .095f, .14f);
            for (int s = -1; s <= 1; s += 2)
            {
                p.Box(Black, 0, .51f, s * 1.95f, 1.8f, .148f, .2f);
                p.Box(Paint, s * .695f, .81f, 1.827f, .368f, .474f, .22f);
                p.Disc(Black, new Vector3(s * .673f, .864f, 1.943f), Vector3.forward, .139f, .062f);
                p.Box(Black, s * .707f, .79f, -1.922f, .17f, .25f, .065f);
                p.Box(Paint, s * .786f, .672f, 0, .172f, .65f, 1.47f);
                p.Box(Black, s * .845f, .352f, 0, .184f, .077f, 1.4f);
                p.Box(Paint, s * .784f, 1.013f, -.484f, .185f, .39f, 2.83f);
                p.Box(Blue, s * .879f, 1.015f, -.486f, .019f, .181f, 2.837f);
                p.Box(Black, s * .884f, 1.161f, -.196f, .035f, .033f, .167f);
                p.Box(Paint, s * .778f, 1.536f, -.339f, .094f, .68f, .102f);
                p.Box(Paint, s * .778f, 1.536f, -1.81f, .11f, .68f, .165f);
                p.Box(Paint, new Vector3(s * .778f, 1.536f, .61f),
                    new Vector3(.085f, .75f, .092f), Quaternion.Euler(-17, 0, 0));
                p.Box(Black, s * .889f, 1.275f, .59f, .204f, .037f, .062f);
                p.Box(Black, s * .985f, 1.361f, .59f, .123f, .189f, .074f);
                p.Box(Steel, s * .985f, 1.361f, .551f, .101f, .161f, .012f);
                foreach (float axle in new[] { -1.19f, 1.19f })
                    p.Box(Paint, s * .725f, .863f, axle, .357f, .109f, .948f);
            }
        }

        static Vector3 Gauge(int i) => new Vector3(-.49f + i * .15f, 1.165f, .482f);

        static void Cabin(Parts p)
        {
            p.Box(Black, 0, 1.097f, .624f, 1.53f, .255f, .228f);
            p.Box(Black, 0, 1.126f, -.635f, 1.44f, .09f, 2.2f);
            for (int i = 0; i < 2; i++)
            {
                var axis = Quaternion.Euler(20, 0, 0) * Vector3.forward;
                p.Disc(Steel, Gauge(i) + axis * .024f, axis, .067f, .032f);
                p.Disc(Black, Gauge(i) + axis * .01f, axis, .06f, .012f);
                float x = i == 0 ? -.415f : .415f;
                p.Box(Black, x, 1.155f, -.313f, .482f, .513f, .088f);
                p.Box(Black, x, 1.46f, -.321f, .257f, .158f, .118f);
            }
        }

        sealed class Parts
        {
            readonly List<Vector3> vertices = new List<Vector3>();
            readonly SortedDictionary<int, List<int>> faces = new SortedDictionary<int, List<int>>();
            Material[] finishes;
            Mesh mesh;

            public Renderer Attach(Transform to, Material[] palette, List<Object> resources)
            {
                if (!mesh)
                {
                    mesh = new Mesh { name = to.name, subMeshCount = faces.Count };
                    resources.Add(mesh);
                    mesh.SetVertices(vertices);
                    finishes = new Material[faces.Count];
                    int index = 0;
                    foreach (var group in faces)
                    {
                        finishes[index] = palette[group.Key];
                        mesh.SetTriangles(group.Value, index++);
                    }
                    mesh.RecalculateNormals();
                    mesh.RecalculateBounds();
                }
                to.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = to.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = finishes;
                return renderer;
            }

            public void Box(int color, float x, float y, float z, float w, float h, float d) =>
                Box(color, new Vector3(x, y, z), new Vector3(w, h, d), Quaternion.identity);

            public void Box(int color, Vector3 center, Vector3 size, Quaternion rotation = default)
            {
                if (rotation.Equals(default(Quaternion))) rotation = Quaternion.identity;
                Vector3 x = rotation * Vector3.right * (size.x * .5f);
                Vector3 y = rotation * Vector3.up * (size.y * .5f);
                Vector3 z = rotation * Vector3.forward * (size.z * .5f);
                for (int s = -1; s <= 1; s += 2)
                {
                    Face(color, center + x * s, y * s, z);
                    Face(color, center + y * s, z * s, x);
                    Face(color, center + z * s, x * s, y);
                }
            }

            void Face(int color, Vector3 at, Vector3 u, Vector3 v) =>
                Quad(color, at - u - v, at + u - v, at + u + v, at - u + v);

            public void Disc(int color, Vector3 at, Vector3 axis, float radius, float depth)
            {
                Vector3 half = axis * (.5f * depth);
                Vector3 u = Vector3.Cross(axis, Vector3.up).normalized * radius;
                for (int i = 0; i < 24; i++)
                {
                    Vector3 v = Quaternion.AngleAxis(15, axis) * u;
                    Quad(color, at + u - half, at + v - half, at + v + half, at + u + half);
                    Triangle(color, at + half, at + u + half, at + v + half);
                    Triangle(color, at - half, at + v - half, at + u - half);
                    u = v;
                }
            }

            List<int> Group(int color)
            {
                if (!faces.TryGetValue(color, out var indices)) faces[color] = indices = new List<int>();
                return indices;
            }

            void Triangle(int color, Vector3 a, Vector3 b, Vector3 c)
            {
                var indices = Group(color);
                int n = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c);
                indices.Add(n); indices.Add(n + 1); indices.Add(n + 2);
            }

            void Quad(int color, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                Triangle(color, a, b, c);
                var indices = Group(color);
                int n = vertices.Count;
                vertices.Add(d);
                indices.Add(n - 3); indices.Add(n - 1); indices.Add(n);
            }
        }
    }
}
