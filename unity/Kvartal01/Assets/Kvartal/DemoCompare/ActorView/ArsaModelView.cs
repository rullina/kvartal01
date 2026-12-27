using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kvartal.DemoCompare.ActorView
{
    public enum HitZone { Open, SoftArmor, Plate }

    // A shot against the visible skin: the surface the player sees, in world space.
    public readonly struct SkinHit
    {
        public readonly Vector3 Point, Normal;
        public readonly float Distance;
        public readonly int Part;
        public readonly HitZone Zone;
        internal readonly int Surface;
        public SkinHit(Vector3 point, Vector3 normal, float distance, int part, HitZone zone, int surface)
        { Point = point; Normal = normal; Distance = distance; Part = part; Zone = zone; Surface = surface; }
    }

    // A shared fitted skin. Open has additional physical anchors and its own measured bind offsets.
    public sealed class ArsaModelView
    {
        readonly Transform[] bones, anchors;
        readonly Vector3[] bindCenter;
        readonly Quaternion[] bindRotation;
        readonly Transform chest, figure;
        readonly Surface[] surfaces;
        readonly Vector3 plateForward;
        readonly bool protectOpenPose;
        readonly int[] boneOrder;
        readonly Quaternion neckBind, headBind;
        readonly Quaternion leftWristBind, rightWristBind;

        sealed class Surface
        {
            public SkinnedMeshRenderer Renderer;
            public Transform[] Bones;
            public HitZone[] Zones;
            public bool[] Cover; // thin patches and goggles: the armour under them decides the zone
            public int[] VertexPart;
            public Rest Rest;
            public Vector3[] World; // posed vertices, valid while Posed matches the view's pose
            public int Posed = -1;
        }

        // Mesh data that never changes; reading it copies the arrays, so each mesh is read once.
        sealed class Rest
        {
            public Vector3[] Vertices, Normals;
            public BoneWeight[] Weights;
            public int[] Triangles;
            public int[][] Submeshes;
            public Matrix4x4[] Bindposes;
            // The wound's 1.5 mm in mesh units, and the longest posed edge in metres. 0 until measured.
            public float Lift, Longest;
        }

        static readonly Dictionary<Mesh, Rest> rests =
            new Dictionary<Mesh, Rest>();
        static readonly List<Vector3> bakedVertices =
            new List<Vector3>();
        static Mesh bakeBuffer;
        int pose;
        Bounds poseBounds;
        public int PlatePart { get; }
        public Vector3 Forward => chest.TransformDirection(plateForward);

        public ArsaModelView(GameObject model, Transform parent, PartPose[] rest, bool hasPlate)
            : this(model, parent, PoseSource.Arsa, rest, default, hasPlate) { }

        public ArsaModelView(GameObject model, Transform parent, PoseSource source, PartPose[] rest,
            Vector3 placement, bool hasPlate, bool protectPose = false)
        {
            int count = NativePoseMap.Count(source);
            if (!model || count == 0 || rest == null || rest.Length != count)
                throw new InvalidOperationException("DemoCompare: Missing actor model or reference pose.");
            var root = UnityEngine.Object.Instantiate(model, parent).transform;
            figure = root;
            var transforms = root.GetComponentsInChildren<Transform>(true);
            bones = new Transform[count];
            anchors = new Transform[count];
            boneOrder = new int[count];
            protectOpenPose = protectPose && source == PoseSource.Open;
            bindCenter = new Vector3[count];
            bindRotation = new Quaternion[count];
            var pelvis = FindBone(VisualSlot.Pelvis);
            var head = FindBone(VisualSlot.Head);
            var leftArm = FindBone(VisualSlot.LeftUpperArm);
            var rightArm = FindBone(VisualSlot.RightUpperArm);
            var up = head.position - pelvis.position;
            var right = rightArm.position - leftArm.position;
            var basis = Quaternion.LookRotation(Vector3.Cross(right, up), up);
            root.rotation = Quaternion.Inverse(basis) * root.rotation;
            // The authored Flat Lab bind feet are 5 cm above the floor before the first tick.
            var bindOrigin = new Vector3(pelvis.position.x, .05f, pelvis.position.z);
            root.position += source == PoseSource.Arsa
                ? rest[0].Position - pelvis.position : placement - bindOrigin;

            bool[] seen = new bool[count];
            foreach (var part in rest)
            {
                var id = part.NativeId;
                if (!NativePoseMap.TrySlot(source, id, out var slot) || seen[id] || !NativePoseMap.Valid(part))
                    throw new InvalidOperationException("DemoCompare: Invalid reference frame for a body part.");
                seen[id] = true;
                boneOrder[id] = id;
                if (slot != VisualSlot.AnchorOnly) bones[id] = FindBone(slot);
                if (slot == VisualSlot.Chest)
                {
                    chest = bones[id];
                    PlatePart = id;
                }
                if (source == PoseSource.Arsa)
                {
                    if ((part.Position - bones[id].position).sqrMagnitude > .0001f)
                        throw new InvalidOperationException("DemoCompare: The FBX does not match the ARSA reference pose.");
                    anchors[id] = bones[id];
                }
                else
                {
                    anchors[id] = new GameObject("Open anchor " + id).transform;
                    anchors[id].SetParent(parent, false);
                }

                if (!bones[id]) continue;
                var inverse = Quaternion.Inverse(part.Rotation);
                if (source == PoseSource.Open)
                    bindCenter[id] = inverse * (bones[id].position - part.Position);
                bindRotation[id] = inverse * bones[id].rotation;
            }
            Array.Sort(boneOrder, (a, b) => Depth(bones[a]).CompareTo(Depth(bones[b])));
            plateForward = chest.InverseTransformDirection(Vector3.forward);
            if (protectOpenPose)
            {
                neckBind = Quaternion.Inverse(chest.rotation) * bones[11].rotation;
                headBind = Quaternion.Inverse(chest.rotation) * bones[12].rotation;
                leftWristBind = Quaternion.Inverse(bones[15].rotation) * bones[16].rotation;
                rightWristBind = Quaternion.Inverse(bones[19].rotation) * bones[20].rotation;
            }
            Present(rest);

            Transform FindBone(VisualSlot slot)
            {
                var name = "Arsa_" + slot;
                var bone = Array.Find(transforms, t => t.name == name);
                if (!bone) throw new InvalidOperationException("DemoCompare: Missing bone " + name);
                return bone;
            }

            surfaces = Array.ConvertAll(root.GetComponentsInChildren<SkinnedMeshRenderer>(), renderer =>
            {
                var mesh = renderer.sharedMesh;
                var materials = renderer.sharedMaterials;
                var skinBones = renderer.bones;
                var partOfBone = Array.ConvertAll(skinBones, PartOf);
                // The current pose supplies bounds even when the skin is culled.
                renderer.updateWhenOffscreen = false;
                renderer.bounds = poseBounds;
                var surface = new Surface
                {
                    Renderer = renderer,
                    Bones = skinBones,
                    Zones = new HitZone[mesh.subMeshCount],
                    Cover = new bool[mesh.subMeshCount],
                    Rest = RestOf(mesh)
                };
                surface.VertexPart = Array.ConvertAll(surface.Rest.Weights, w => partOfBone[w.boneIndex0]);
                for (int i = 0; i < mesh.subMeshCount; i++)
                {
                    var material = i < materials.Length && materials[i] ? materials[i].name : "";
                    surface.Zones[i] = hasPlate ? Zone(material) : HitZone.Open;
                    surface.Cover[i] = hasPlate && (material.Contains("_Decals") || material.Contains("_Glass"));
                }
                return surface;
            });
            foreach (var surface in surfaces) Measure(surface);
            if (hasPlate && !Array.Exists(surfaces, s => Array.IndexOf(s.Zones, HitZone.Plate) >= 0))
                throw new InvalidOperationException("DemoCompare: The actor model has no armor plate surface.");

            int PartOf(Transform bone)
            {
                for (; bone; bone = bone.parent)
                {
                    int id = Array.IndexOf(bones, bone);
                    if (id >= 0) return id;
                }
                return PlatePart;
            }
        }

        static int Depth(Transform bone)
        {
            int depth = 0;
            for (; bone; bone = bone.parent) depth++;
            return depth;
        }

        public void TintUniform(int variant)
        {
            var shade = variant == 1 ? new Color(.59f, .68f, .75f) : new Color(.77f, .79f, .58f);
            var properties = new MaterialPropertyBlock();
            foreach (var surface in surfaces)
            {
                var materials = surface.Renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    var material = materials[i];
                    if (!material || !material.HasProperty("_BaseColor")) continue;
                    string name = material.name;
                    if (!name.Contains("_Jacket") && !name.Contains("_Pants") &&
                        !name.Contains("_Shirt") && !name.Contains("_Vest")) continue;
                    surface.Renderer.GetPropertyBlock(properties, i);
                    properties.SetColor("_BaseColor", material.GetColor("_BaseColor") * shade);
                    surface.Renderer.SetPropertyBlock(properties, i);
                }
            }
        }

        // Slayver military kit: front plate, plate carrier and helmet shell; everything else is unprotected.
        static HitZone Zone(string material)
        {
            if (material == "FrontPlate") return HitZone.Plate;
            return material.Contains("_Vest2_") || material.Contains("_Caps1_Skin2")
                ? HitZone.SoftArmor : HitZone.Open;
        }

        public Transform Anchor(int id) => anchors[id];

        // Everything drawn for this fighter, wounds included.
        public Renderer[] Renderers => figure.GetComponentsInChildren<Renderer>();

        // The middle of the triangle of this part's skin that comes nearest to the eye.
        // Used by the unattended player check to aim at every part from every side.
        public bool TryFacingPoint(int part, Vector3 eye, out Vector3 point)
        {
            point = default;
            float nearest = float.PositiveInfinity;
            foreach (var surface in surfaces)
            {
                var vertices = Posed(surface);
                foreach (var triangles in surface.Rest.Submeshes)
                    for (int i = 0; i < triangles.Length; i += 3)
                    {
                        if (surface.VertexPart[triangles[i]] != part || surface.VertexPart[triangles[i + 1]] != part
                            || surface.VertexPart[triangles[i + 2]] != part) continue;
                        var centre = (vertices[triangles[i]] + vertices[triangles[i + 1]] + vertices[triangles[i + 2]]) / 3f;
                        float distance = (centre - eye).sqrMagnitude;
                        if (distance >= nearest) continue;
                        nearest = distance;
                        point = centre;
                    }
            }
            return nearest < float.PositiveInfinity;
        }

        // Mesh units need not be metres. Going over every triangle is slow enough to freeze a frame,
        // so each mesh is measured once, when its first fighter is built.
        void Measure(Surface surface)
        {
            var data = surface.Rest;
            if (data.Lift != 0f) return;
            var world = Posed(surface);
            var triangles = data.Triangles;
            float longest = 0f, widest = 0f;
            data.Lift = .0015f;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                float edge = (world[triangles[i + 1]] - world[triangles[i]]).magnitude;
                float restEdge = (data.Vertices[triangles[i + 1]] - data.Vertices[triangles[i]]).magnitude;
                widest = Mathf.Max(widest, edge);
                widest = Mathf.Max(widest, (world[triangles[i + 2]] - world[triangles[i]]).magnitude);
                if (edge <= longest || restEdge <= 1e-9f) continue;
                longest = edge;
                data.Lift = .0015f * restEdge / edge;
            }
            data.Longest = widest;
        }

        static Rest RestOf(Mesh mesh)
        {
            if (!rests.TryGetValue(mesh, out var rest))
            {
                rests[mesh] = rest = new Rest
                {
                    Vertices = mesh.vertices, Normals = mesh.normals, Weights = mesh.boneWeights,
                    Triangles = mesh.triangles, Bindposes = mesh.bindposes,
                    Submeshes = new int[mesh.subMeshCount][]
                };
                for (int i = 0; i < rest.Submeshes.Length; i++) rest.Submeshes[i] = mesh.GetTriangles(i);
            }
            return rest;
        }

        // World positions of the posed skin, baked once per pose and shared by the ray tests and wounds.
        Vector3[] Posed(Surface surface)
        {
            if (surface.Posed == pose) return surface.World;
            if (!bakeBuffer) bakeBuffer = new Mesh { name = "Skin bake", hideFlags = HideFlags.HideAndDontSave };
            surface.Renderer.BakeMesh(bakeBuffer, true);
            bakeBuffer.GetVertices(bakedVertices);
            if (surface.World == null || surface.World.Length != bakedVertices.Count)
                surface.World = new Vector3[bakedVertices.Count];
            var toWorld = surface.Renderer.transform.localToWorldMatrix;
            for (int i = 0; i < surface.World.Length; i++)
                surface.World[i] = toWorld.MultiplyPoint3x4(bakedVertices[i]);
            surface.Posed = pose;
            return surface.World;
        }

        public void Present(PartPose[] frame)
        {
            pose++;
            bool first = true;
            foreach (int id in boneOrder)
            {
                var part = frame[id];
                if (part.NativeId != id)
                    part = Array.Find(frame, candidate => candidate.NativeId == id);
                var bone = bones[id];
                if (anchors[id] != bone) anchors[id].SetPositionAndRotation(part.Position, part.Rotation);
                if (bone)
                {
                    var position = part.Position + part.Rotation * bindCenter[id];
                    var rotation = part.Rotation * bindRotation[id];
                    if (protectOpenPose)
                    {
                        if (id == 15 || id == 16 || id == 19 || id == 20)
                            position = ClearTorso(position, id == 16 || id == 20);
                        if (id == 16)
                            rotation = Quaternion.RotateTowards(bones[15].rotation * leftWristBind, rotation, 55f);
                        else if (id == 20)
                            rotation = Quaternion.RotateTowards(bones[19].rotation * rightWristBind, rotation, 55f);
                        else if (id == 11)
                            rotation = Quaternion.RotateTowards(chest.rotation * neckBind, rotation, 40f);
                        else if (id == 12)
                            rotation = Quaternion.RotateTowards(chest.rotation * headBind, rotation, 63f);
                    }
                    bone.SetPositionAndRotation(position, rotation);
                    if (first) poseBounds = new Bounds(position, Vector3.zero);
                    else poseBounds.Encapsulate(position);
                    first = false;
                }
            }
            // Same 40 cm padding as the skin ray broad phase. Always follow falling limbs.
            poseBounds.Expand(.8f);
            if (surfaces != null)
                foreach (var surface in surfaces) surface.Renderer.bounds = poseBounds;
        }

        Vector3 ClearTorso(Vector3 point, bool hand)
        {
            var forward = Forward.normalized;
            // The mesh bind can place a wrist inside the torso even when its native capsule
            // is outside. Limit the correction to deep overlaps around the rib cage.
            var up = Vector3.ProjectOnPlane(chest.position - bones[0].position, forward).normalized;
            if (up.sqrMagnitude < .5f) return point;
            var right = Vector3.Cross(up, forward).normalized;
            var delta = point - chest.position;
            float height = Vector3.Dot(delta, up);
            if (height < -.31f || height > .10f || Mathf.Abs(Vector3.Dot(delta, right)) > .18f) return point;
            float depth = Vector3.Dot(delta, forward);
            float clearance = hand ? .15f : .12f;
            float correction = Mathf.Clamp(clearance - Mathf.Abs(depth), 0f, hand ? .085f : .045f);
            return point + forward * (depth < -.025f ? -correction : correction);
        }

        // Ray test the posed skin itself, so a shot registers up to the visible edge of the body.
        public bool TrySkin(Vector3 from, Vector3 direction, float maxDistance, out SkinHit hit)
        {
            hit = default;
            direction.Normalize();
            // Skip baking when the segment passes nowhere near the posed skeleton.
            var box = new Bounds(chest.position, Vector3.zero);
            foreach (var bone in bones)
                if (bone) box.Encapsulate(bone.position);
            box.Expand(.8f);
            if (!box.IntersectRay(new Ray(from, direction), out float entry) || entry > maxDistance) return false;
            float nearest = maxDistance, solid = maxDistance;
            bool found = false, covered = false, backed = false;
            var under = HitZone.SoftArmor;
            for (int s = 0; s < surfaces.Length; s++)
            {
                var surface = surfaces[s];
                var vertices = Posed(surface);
                for (int sub = 0; sub < surface.Rest.Submeshes.Length; sub++)
                {
                    var triangles = surface.Rest.Submeshes[sub];
                    for (int i = 0; i < triangles.Length; i += 3)
                    {
                        var a = vertices[triangles[i]];
                        var ab = vertices[triangles[i + 1]] - a;
                        var ac = vertices[triangles[i + 2]] - a;
                        var p = Vector3.Cross(direction, ac);
                        float det = Vector3.Dot(ab, p);
                        if (Mathf.Abs(det) < 1e-10f) continue;
                        var offset = from - a;
                        float u = Vector3.Dot(offset, p) / det;
                        if (u < 0f || u > 1f) continue;
                        var q = Vector3.Cross(offset, ab);
                        float v = Vector3.Dot(direction, q) / det;
                        if (v < 0f || u + v > 1f) continue;
                        float distance = Vector3.Dot(ac, q) / det;
                        bool cover = surface.Cover[sub];
                        if (distance < 0f || distance > (cover ? nearest : Mathf.Max(nearest, solid))) continue;
                        var zone = surface.Zones[sub];
                        // The plate only stops shots that arrive from the front.
                        if (zone == HitZone.Plate && Vector3.Dot(chest.TransformDirection(plateForward), direction) >= 0f)
                            zone = HitZone.SoftArmor;
                        if (!cover && distance <= solid)
                        {
                            solid = distance;
                            under = zone;
                            backed = true;
                        }
                        if (distance > nearest) continue;
                        nearest = distance;
                        found = true;
                        covered = cover;
                        var normal = Vector3.Cross(ab, ac).normalized;
                        if (Vector3.Dot(normal, direction) > 0f) normal = -normal;
                        int corner = 1f - u - v >= Mathf.Max(u, v) ? 0 : u >= v ? 1 : 2;
                        hit = new SkinHit(from + direction * distance, normal, distance,
                            zone == HitZone.Plate ? PlatePart : surface.VertexPart[triangles[i + corner]], zone, s);
                    }
                }
            }
            if (found && covered)
            {
                // A badge or goggle lens protects only as much as what lies just behind it.
                var zone = backed && solid - nearest < .06f ? under : HitZone.SoftArmor;
                hit = new SkinHit(hit.Point, hit.Normal, hit.Distance,
                    zone == HitZone.Plate ? PlatePart : hit.Part, zone, hit.Surface);
            }
            return found;
        }

        // Patch builds run synchronously on the Unity thread. Mesh setters copy these buffers.
        static readonly List<Vector3> positions = new List<Vector3>(512);
        static readonly List<Vector3> patchNormals = new List<Vector3>(512);
        static readonly List<Vector2> uv = new List<Vector2>(512);
        static readonly List<BoneWeight> bound = new List<BoneWeight>(512);
        static readonly List<int> indices = new List<int>(2048);
        static readonly Dictionary<int, int> patchVertex = new Dictionary<int, int>(512);

        // Distance from a point to one axis of the triangle's bounding box.
        static float Gap(float p, float a, float b, float c)
        {
            if (p < a && p < b && p < c) return Mathf.Min(a, Mathf.Min(b, c)) - p;
            if (p > a && p > b && p > c) return p - Mathf.Max(a, Mathf.Max(b, c));
            return 0f;
        }

        // A copy of the skin triangles around the hit, with their bone weights, so the wound
        // bends and falls with the body. radius is half the painted square, in metres.
        public SkinnedMeshRenderer Patch(SkinHit hit, Vector3 outward, float radius, Material material)
        {
            var surface = surfaces[hit.Surface];
            var source = surface.Renderer;
            var rest = surface.Rest.Vertices;
            var normals = surface.Rest.Normals;
            var weights = surface.Rest.Weights;
            var world = Posed(surface);

            var up = Mathf.Abs(outward.y) > .9f ? Vector3.forward : Vector3.up;
            var across = Vector3.Cross(up, outward).normalized;
            var rise = Vector3.Cross(outward, across);
            positions.Clear();
            patchNormals.Clear();
            uv.Clear();
            bound.Clear();
            indices.Clear();
            patchVertex.Clear();
            var triangles = surface.Rest.Triangles;
            float lift = surface.Rest.Lift;
            // Skinning stretches edges, hence the margin.
            float far = radius + surface.Rest.Longest * 1.5f;
            far *= far;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                if ((world[triangles[i]] - hit.Point).sqrMagnitude > far) continue;
                var a = world[triangles[i]];
                var b = world[triangles[i + 1]];
                var c = world[triangles[i + 2]];
                // Reject distant triangles in managed code before normals and skin weights.
                float y = Gap(hit.Point.y, a.y, b.y, c.y);
                if (y > radius) continue;
                float x = Gap(hit.Point.x, a.x, b.x, c.x);
                if (x > radius) continue;
                float z = Gap(hit.Point.z, a.z, b.z, c.z);
                if (x * x + y * y + z * z > radius * radius) continue;
                var face = Vector3.Cross(b - a, c - a).normalized;
                if (Vector3.Dot(face, outward) < .25f) continue;
                // Skip the far side of a thin limb or a layer behind the struck one.
                if (Mathf.Abs(Vector3.Dot((a + b + c) / 3f - hit.Point, outward)) > radius * .8f) continue;
                for (int k = 0; k < 3; k++)
                {
                    int v = triangles[i + k];
                    if (patchVertex.TryGetValue(v, out int index))
                    {
                        indices.Add(index);
                        continue;
                    }
                    patchVertex.Add(v, positions.Count);
                    var offset = (world[v] - hit.Point) / (2f * radius);
                    indices.Add(positions.Count);
                    positions.Add(rest[v] + normals[v] * lift);
                    patchNormals.Add(normals[v]);
                    bound.Add(weights[v]);
                    uv.Add(new Vector2(.5f + Vector3.Dot(offset, across), .5f + Vector3.Dot(offset, rise)));
                }
            }
            if (indices.Count == 0) return null;

            var patch = new Mesh { name = "Wound" };
            patch.SetVertices(positions);
            patch.SetNormals(patchNormals);
            patch.SetUVs(0, uv);
            patch.boneWeights = bound.ToArray();
            patch.bindposes = surface.Rest.Bindposes;
            patch.SetTriangles(indices, 0);

            var renderer = new GameObject("Wound").AddComponent<SkinnedMeshRenderer>();
            renderer.transform.SetParent(source.transform, false);
            renderer.sharedMaterial = material;
            renderer.bones = surface.Bones;
            renderer.rootBone = source.rootBone;
            renderer.sharedMesh = patch;
            renderer.localBounds = source.localBounds;
            renderer.updateWhenOffscreen = true;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return renderer;
        }

        static void Discard(UnityEngine.Object item)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(item);
            else UnityEngine.Object.DestroyImmediate(item);
        }
    }
}
