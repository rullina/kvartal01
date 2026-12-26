using System.Collections.Generic;
using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.Story.Yarik.UnityAdapters
{
    /// <summary>
    /// Yarik's look and pose, ported from scripts/story/yarik.gd (archive/godot): a 1.1 m bird in a blue tracksuit,
    /// cap and gold chain. All numbers below are Godot's (front +Z); <see cref="P"/> and <see cref="R"/> mirror Z
    /// into Unity, so the bird's front is local -Z, matching the root yaw of <see cref="UnityYarikBody"/>.
    /// No colliders: bullets and the player pass through him, as in Godot.
    /// </summary>
    public sealed class YarikBird : MonoBehaviour, IYarikAnimatorSink
    {
        const float PistolLength = .24f;
        static readonly Color32 Ink = Rgb(0x172433), Navy = Rgb(0x183a88), Blue = Rgb(0x265cca),
            White = Rgb(0xfffbea), Gold = Rgb(0xf6b339), Skin = Rgb(0x8495a8), Orange = Rgb(0xe48140);

        readonly Dictionary<int, Material> materials = new Dictionary<int, Material>();
        readonly List<Object> owned = new List<Object>();
        readonly Transform[] feet = new Transform[2], wings = new Transform[2];
        Material template;
        Mesh sphere, cube;
        Transform body, coat, head, beak, hand, handLeft, holder;
        GameObject flash;
        float time, step, flashLeft;

        float speed, crouch, talking, poseLK, poseRK;
        Vec3 poseL, poseR;

        /// <summary>Right wing with the pistol: 0 lowered, 1 stretched out.</summary>
        public float ArmAim { get; set; }
        public float ArmElevation { get; set; }
        public float ArmYaw { get; set; }
        public float Recoil { get; private set; }
        /// <summary>World position of the pistol muzzle.</summary>
        public Vector3 Muzzle => flash ? flash.transform.position : transform.position + Vector3.up * .74f;
        public bool HasPistol => holder && holder.childCount > 0;

        public static YarikBird Create(Transform parent, Material source)
        {
            var bird = new GameObject("Yarik").AddComponent<YarikBird>();
            bird.transform.SetParent(parent, false);
            bird.template = source;
            bird.Build();
            bird.Pose(0f);
            return bird;
        }

        public void ApplyPose(float extSpeed, float crouchAmount, bool flying, Vec3 left, float leftWeight,
            Vec3 right, float rightWeight, float talkSeconds)
        {
            speed = extSpeed;
            crouch = crouchAmount;
            talking = talkSeconds;
            poseL = left;
            poseLK = leftWeight;
            poseR = right;
            poseRK = rightWeight;
            Pose(Time.deltaTime);
        }

        /// <summary>Recoil and muzzle flash of one shot.</summary>
        public void Kick()
        {
            Recoil = 1f;
            flashLeft = .055f;
            if (flash) flash.SetActive(true);
        }

        /// <summary>
        /// Put a copy of the Makarov from the D1 view art into the right wing. <paramref name="art"/> points +Z in
        /// <paramref name="artRoot"/> space.
        /// </summary>
        public void Arm(GameObject art, Transform artRoot)
        {
            if (!art || HasPistol) return;
            var copy = Instantiate(art, holder, false).transform;
            copy.localPosition = Vector3.zero;
            copy.localRotation = Quaternion.Inverse(artRoot.rotation) * art.transform.rotation;
            copy.localScale = art.transform.lossyScale;
            copy.gameObject.SetActive(true);
            if (!Measure(copy, out Bounds bounds) || bounds.size.z <= 0f) return;
            copy.localScale *= PistolLength / bounds.size.z;
            Measure(copy, out bounds);
            // The grip sits below and behind the centre of the pistol.
            copy.localPosition += new Vector3(0f, .02f, .055f) - bounds.center;
            Measure(copy, out bounds);
            flash.transform.localPosition = new Vector3(0f, bounds.max.y - .02f, bounds.max.z + .02f);
        }

        bool Measure(Transform model, out Bounds bounds)
        {
            bounds = default;
            bool any = false;
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                var mesh = renderer is SkinnedMeshRenderer skinned ? skinned.sharedMesh
                    : renderer.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
                if (!renderer.enabled || !mesh) continue;
                for (int corner = 0; corner < 8; corner++)
                {
                    var sign = new Vector3((corner & 1) * 2 - 1, (corner >> 1 & 1) * 2 - 1, (corner >> 2) * 2 - 1);
                    var point = holder.InverseTransformPoint(renderer.transform.TransformPoint(
                        mesh.bounds.center + Vector3.Scale(mesh.bounds.extents, sign)));
                    if (any) bounds.Encapsulate(point);
                    else bounds = new Bounds(point, Vector3.zero);
                    any = true;
                }
            }
            return any;
        }

        void OnDestroy()
        {
            foreach (var item in owned)
                if (Application.isPlaying) Destroy(item);
                else DestroyImmediate(item);
            owned.Clear();
        }

        // ---------------------------------------------------------------- model

        void Build()
        {
            sphere = Keep(Sphere(14, 9));
            cube = Keep(Cube());
            body = Group(transform);
            coat = Group(body);
            head = Group(body, 0f, .93f, .07f);
            for (int i = 0; i < 2; i++)
            {
                float s = i * 2 - 1;
                var foot = Group(body, s * .127f, .03f, .016f);
                Tube(foot, new Vector3(0f, .01f, 0f), new Vector3(0f, .29f, -.02f), .027f, Orange);
                for (int toe = -1; toe <= 1; toe++)
                    Tube(foot, new Vector3(0f, .008f, 0f),
                        new Vector3(toe * .068f, .004f, .155f - .029f * Mathf.Abs(toe)), .023f, Orange, 6, .009f);
                feet[i] = foot;
            }
            for (int i = -2; i <= 2; i++)
                Oval(coat, i * .067f, .405f, -.355f, .074f, .065f, .315f, Rgb(0x40516b)).localRotation =
                    R(.33f, -i * .14f, 0f);
            Oval(coat, 0f, .398f, -.016f, .292f, .264f, .311f, Rgb(0x667c92));
            Oval(coat, 0f, .57f, .012f, .36f, .374f, .351f, Navy);
            Oval(coat, 0f, .62f, .027f, .354f, .335f, .356f, Blue);
            Oval(coat, 0f, .851f, .008f, .251f, .154f, .236f, Ink);
            Oval(coat, 0f, .9f, .039f, .222f, .19f, .208f, Rgb(0x17756f));
            Oval(coat, 0f, .832f, .184f, .173f, .1f, .101f, Rgb(0x505276));
            for (int i = 0; i < 10; i++)   // zipper
            {
                float y = .334f + .048f * i;
                float z = .029f + .357f * Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow((y - .62f) / .34f, 2f)));
                Box(coat, 0f, y, z, .014f, .055f, .013f, White);
            }
            for (int i = 0; i < 2; i++)
            {
                float s = i * 2 - 1;
                for (int j = 0; j < 8; j++)   // gold chain
                    Tube(coat, Link(s, j / 8f), Link(s, (j + 1) / 8f), .012f, Gold, 6);
                var wing = Group(body, .292f * s, .737f, -.002f);
                Oval(wing, 0f, -.164f, -.035f, .136f, .266f, .22f, Navy).localRotation = R(.39f, 0f, 0f);
                for (int j = -1; j <= 1; j++)   // sleeve stripes
                {
                    var middle = new Vector3(s * .137f, -.164f, -.035f + j * .048f);
                    Tube(wing, new Vector3(s * .07f, .055f, .033f + j * .048f), middle, .013f, White);
                    Tube(wing, middle, new Vector3(s * .077f, -.351f, -.117f + j * .048f), .013f, White);
                }
                for (int j = 0; j < 3; j++)
                    Oval(wing, s * .021f, -.34f + .042f * j, -.145f - j * .044f, .076f, .143f, .062f, Rgb(0x45536c))
                        .localRotation = R(.58f, 0f, 0f);
                wings[i] = wing;
            }
            Oval(coat, 0f, .588f, .411f, .049f, .052f, .012f, Gold);   // pendant
            Oval(coat, 0f, .59f, .422f, .027f, .031f, .007f, Rgb(0xa76a19));
            Oval(head, 0f, .124f, .013f, .239f, .242f, .244f, Skin);
            Oval(head, 0f, .068f, .108f, .18f, .131f, .159f, Rgb(0xb0b9c4));
            for (int i = 0; i < 2; i++)   // eyes
            {
                float s = i * 2 - 1;
                Oval(head, s * .119f, .147f, .198f, .092f, .09f, .067f, White);
                Oval(head, s * .11f, .145f, .252f, .061f, .068f, .032f, Rgb(0xffb432));
                Oval(head, s * .105f, .147f, .273f, .036f, .045f, .02f, Ink);
                Oval(head, s * .096f, .164f, .29f, .012f, .014f, .006f, White);
                Box(head, .126f * s, .216f, .249f, .14f, .03f, .03f, Ink).localRotation = R(0f, 0f, s * .21f + .13f);
            }
            var cone = Tube(head, new Vector3(0f, .066f, .224f), new Vector3(0f, .028f, .426f), .082f,
                Rgb(0xffb638), 9, .012f);
            cone.localScale = new Vector3(1.18f, 1f, 1f);
            Oval(head, 0f, .108f, .269f, .067f, .035f, .046f, Rgb(0xf5e0c9));
            var cap = Group(head, 0f, .267f, -.006f);
            cap.localRotation = R(0f, .24f, -.13f);
            Oval(cap, 0f, .015f, 0f, .269f, .136f, .264f, Ink);
            Oval(cap, 0f, -.02f, .17f, .285f, .024f, .221f, Rgb(0x0e1a2e));
            Oval(cap, 0f, .149f, -.027f, .032f, .018f, .034f, Ink);
            for (int j = -1; j <= 1; j++)
                Box(cap, j * .036f, .048f, .248f, .022f, .056f, .012f, White).localRotation = R(0f, 0f, -.38f);
            beak = Group(head, 0f, .018f, .229f);
            Tube(beak, Vector3.zero, new Vector3(0f, .002f, .179f), .063f, Orange, 9, .012f).localScale =
                new Vector3(1.22f, 1f, 1f);
            hand = Group(body);
            hand.name = "Hand";
            handLeft = Group(body);
            handLeft.name = "HandL";

            // Barrel along the wing (-Y), top of the pistol up when the wing is stretched forward.
            holder = Group(hand);
            holder.name = "Pistol";
            holder.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.back);
            flash = new GameObject("Flash");
            flash.transform.SetParent(holder, false);
            flash.transform.localPosition = new Vector3(0f, .05f, .18f);
            var light = flash.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, .72f, .38f);
            light.intensity = 3.2f;
            light.range = 6f;
            Oval(flash.transform, 0f, 0f, 0f, .035f, .035f, .09f, Rgb(0xffc766));
            flash.SetActive(false);
        }

        static Vector3 Link(float s, float t) =>
            new Vector3(s * .205f * (1f - t), .849f - .235f * t, .2f + .206f * Mathf.Sin(t * Mathf.PI / 2f));

        // ---------------------------------------------------------------- pose (yarik.gd _pose)

        /// <summary>Advance the animation. Public so that tests can pose the bird without a running player.</summary>
        public void Pose(float dt)
        {
            time += dt;
            talking = Mathf.Max(0f, talking);
            if (speed > .15f) step += dt * (7f + speed * 1.7f);
            Recoil = Mathf.Max(0f, Recoil - dt * 7f);
            if (flashLeft > 0f && (flashLeft -= dt) <= 0f) flash.SetActive(false);

            float run = Mathf.Clamp01(speed / 6f);
            bool moving = run > .02f, speaking = talking > 0f;
            float hop = Mathf.Abs(Mathf.Sin(step)) * .17f * run;
            float sink = .36f * crouch;
            body.localPosition = P(0f, hop * (1f - crouch) + .011f * Mathf.Sin(time * 4f) - sink, -.045f * Recoil);
            body.localRotation = R(.2f * run + .35f * crouch, 0f,
                moving ? .07f * Mathf.Sin(step) * run : .017f * Mathf.Cos(time * 3f));
            head.localPosition = P(0f, .93f,
                .07f + (moving ? .05f * Mathf.Cos(step * 2f) * run : .019f * Mathf.Sin(time * 4f)));
            head.localRotation = R(moving || crouch > .05f ? -.2f * run - .25f * crouch
                    : -.15f + .075f * Mathf.Sin(time * (speaking ? 12f : 3f)),
                0f, .105f * Mathf.Sin(time * 2.1f) + .076f);
            beak.localRotation = R(speaking ? .16f + .32f * Mathf.Abs(Mathf.Sin(time * 13f)) : 0f, 0f, 0f);
            var turns = new Vector3[2];
            for (int i = 0; i < 2; i++)
            {
                float a = step + i * Mathf.PI, side = i == 1 ? 1f : -1f;
                feet[i].localPosition = P(side * .127f, .03f + .12f * Mathf.Max(0f, Mathf.Sin(a)) * run + sink,
                    .016f + .17f * Mathf.Cos(a) * run);
                float wx = 0f, wz;
                if (moving)
                {
                    wz = .16f + .1f * Mathf.Sin(a);
                    wx = .55f * run + .25f * Mathf.Sin(a);   // wings swept back while running
                }
                else if (speaking && i == 1) wz = .82f + .18f * Mathf.Sin(time * 8f);
                else wz = .06f * Mathf.Cos(time * 3f);
                turns[i] = new Vector3(wx, 0f, side * wz);
                wings[i].localScale = Vector3.one;
            }
            if (ArmAim > .001f)
            {
                var target = new Vector3(-(Mathf.PI * .5f + ArmElevation + Recoil * .34f), ArmYaw, .05f);
                turns[1] = Vector3.Lerp(turns[1], target, Mathf.Clamp01(ArmAim));
                wings[1].localScale = new Vector3(1f, 1f + .45f * ArmAim, 1f);
            }
            else if (poseRK > .001f) turns[1] = Vector3.Lerp(turns[1], V(poseR), Mathf.Clamp01(poseRK));
            if (poseLK > .001f) turns[0] = Vector3.Lerp(turns[0], V(poseL), Mathf.Clamp01(poseLK));
            for (int i = 0; i < 2; i++) wings[i].localRotation = R(turns[i].x, turns[i].y, turns[i].z);
            PlaceHand(hand, wings[1], 1f);
            PlaceHand(handLeft, wings[0], -1f);
        }

        static void PlaceHand(Transform target, Transform wing, float side)
        {
            target.localRotation = wing.localRotation;
            target.localPosition = wing.localPosition +
                wing.localRotation * P(.03f * side, -.395f * wing.localScale.y, -.115f);
        }

        // ---------------------------------------------------------------- Godot to Unity

        static Vector3 V(Vec3 v) => new Vector3(v.X, v.Y, v.Z);
        static Vector3 P(float x, float y, float z) => new Vector3(x, y, -z);
        /// <summary>Godot Euler radians in the default YXZ order; single-axis XYZ nodes agree.</summary>
        static Quaternion R(float x, float y, float z) =>
            Quaternion.Euler(-x * Mathf.Rad2Deg, -y * Mathf.Rad2Deg, z * Mathf.Rad2Deg);
        static Color32 Rgb(int value) =>
            new Color32((byte)(value >> 16), (byte)(value >> 8), (byte)value, 255);

        Material Paint(Color32 color)
        {
            int key = color.r << 16 | color.g << 8 | color.b;
            if (materials.TryGetValue(key, out var material)) return material;
            material = Keep(new Material(template));
            material.color = color;
            material.SetFloat("_Smoothness", .25f);
            materials.Add(key, material);
            return material;
        }

        T Keep<T>(T item) where T : Object
        {
            owned.Add(item);
            return item;
        }

        static Transform Group(Transform parent, float x = 0f, float y = 0f, float z = 0f)
        {
            var node = new GameObject("g").transform;
            node.SetParent(parent, false);
            node.localPosition = P(x, y, z);
            return node;
        }

        Transform Shape(Transform parent, Mesh mesh, Color32 color)
        {
            var node = new GameObject(mesh.name);
            node.transform.SetParent(parent, false);
            node.AddComponent<MeshFilter>().sharedMesh = mesh;
            node.AddComponent<MeshRenderer>().sharedMaterial = Paint(color);
            return node.transform;
        }

        Transform Oval(Transform parent, float x, float y, float z, float w, float h, float d, Color32 color)
        {
            var node = Shape(parent, sphere, color);
            node.localPosition = P(x, y, z);
            node.localScale = new Vector3(w, h, d);
            return node;
        }

        Transform Box(Transform parent, float x, float y, float z, float w, float h, float d, Color32 color)
        {
            var node = Shape(parent, cube, color);
            node.localPosition = P(x, y, z);
            node.localScale = new Vector3(w, h, d);
            return node;
        }

        /// <summary>Tapered cylinder from a to b, both in Godot coordinates.</summary>
        Transform Tube(Transform parent, Vector3 a, Vector3 b, float radius, Color32 color, int sides = 8,
            float tip = -1f)
        {
            Vector3 from = P(a.x, a.y, a.z), to = P(b.x, b.y, b.z), along = to - from;
            float end = tip < 0f ? radius : tip, length = along.magnitude;
            // Real dimensions in the mesh, so callers can widen the node as Godot's scale.x does.
            var node = Shape(parent, Keep(Cylinder(radius, end, length, sides)), color);
            node.localPosition = (from + to) * .5f;
            node.localRotation = Quaternion.FromToRotation(Vector3.up, along.normalized);
            return node;
        }

        // ---------------------------------------------------------------- meshes (clockwise faces outward)

        static Mesh Sphere(int sides, int bands)
        {
            var points = new List<Vector3>();
            var faces = new List<int>();
            for (int band = 0; band <= bands; band++)
            {
                float lat = Mathf.PI * band / bands - Mathf.PI / 2f;
                for (int i = 0; i <= sides; i++)
                {
                    float lon = 2f * Mathf.PI * i / sides;
                    points.Add(new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat),
                        Mathf.Cos(lat) * Mathf.Sin(lon)));
                }
            }
            for (int band = 0; band < bands; band++)
                for (int i = 0; i < sides; i++)
                {
                    int low = band * (sides + 1) + i, high = low + sides + 1;
                    faces.AddRange(new[] { low, high, high + 1, low, high + 1, low + 1 });
                }
            var mesh = new Mesh { name = "oval" };
            mesh.SetVertices(points);
            mesh.SetNormals(points);   // unit sphere: the position is the normal
            mesh.SetTriangles(faces, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh Cylinder(float bottom, float top, float height, int sides)
        {
            var points = new List<Vector3>();
            var faces = new List<int>();
            Vector3 Ring(int i, float radius, float y) => new Vector3(Mathf.Cos(2f * Mathf.PI * i / sides) * radius,
                y, Mathf.Sin(2f * Mathf.PI * i / sides) * radius);
            float half = height / 2f;
            for (int i = 0; i <= sides; i++)
            {
                points.Add(Ring(i, bottom, -half));
                points.Add(Ring(i, top, half));
            }
            for (int i = 0; i < sides; i++)
            {
                int low = i * 2;
                faces.AddRange(new[] { low, low + 1, low + 3, low, low + 3, low + 2 });
            }
            for (int cap = 0; cap < 2; cap++)
            {
                float y = cap == 0 ? -half : half, radius = cap == 0 ? bottom : top;
                int centre = points.Count;
                points.Add(new Vector3(0f, y, 0f));
                for (int i = 0; i <= sides; i++) points.Add(Ring(i, radius, y));
                for (int i = 0; i < sides; i++)
                    faces.AddRange(cap == 0
                        ? new[] { centre, centre + 1 + i, centre + 2 + i }
                        : new[] { centre, centre + 2 + i, centre + 1 + i });
            }
            var mesh = new Mesh { name = "tube" };
            mesh.SetVertices(points);
            mesh.SetTriangles(faces, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh Cube()
        {
            var points = new List<Vector3>();
            var faces = new List<int>();
            foreach (var normal in new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right,
                         Vector3.forward, Vector3.back })
            {
                var u = new Vector3(normal.y, normal.z, normal.x);
                var v = Vector3.Cross(normal, u);
                int first = points.Count;
                points.Add((normal - u - v) * .5f);
                points.Add((normal - u + v) * .5f);
                points.Add((normal + u + v) * .5f);
                points.Add((normal + u - v) * .5f);
                // Face clockwise when seen from outside.
                bool flip = Vector3.Dot(Vector3.Cross(points[first + 1] - points[first],
                    points[first + 2] - points[first]), normal) < 0f;
                faces.AddRange(flip
                    ? new[] { first, first + 2, first + 1, first, first + 3, first + 2 }
                    : new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }
            var mesh = new Mesh { name = "box" };
            mesh.SetVertices(points);
            mesh.SetTriangles(faces, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
