using System;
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
        public SkinHit(Vector3 point, Vector3 normal, float distance, int part, HitZone zone)
        { Point = point; Normal = normal; Distance = distance; Part = part; Zone = zone; }
    }

    // A shared fitted skin. Open has additional physical anchors and its own measured bind offsets.
    public sealed class ArsaModelView
    {
        readonly Transform[] bones, anchors;
        readonly Vector3[] bindCenter;
        readonly Quaternion[] bindRotation;
        readonly Transform chest;
        readonly Surface[] surfaces;
        readonly Vector3 plateForward;

        sealed class Surface
        {
            public SkinnedMeshRenderer Renderer;
            public int[][] Triangles;
            public HitZone[] Zones;
            public int[] VertexPart;
        }
        public int PlatePart { get; }

        public ArsaModelView(GameObject model, Transform parent, PartPose[] rest, bool hasPlate)
            : this(model, parent, PoseSource.Arsa, rest, default, hasPlate) { }

        public ArsaModelView(GameObject model, Transform parent, PoseSource source, PartPose[] rest,
            Vector3 placement, bool hasPlate)
        {
            int count = NativePoseMap.Count(source);
            if (!model || count == 0 || rest == null || rest.Length != count)
                throw new InvalidOperationException("DemoCompare: отсутствует модель или опорная поза.");
            var root = UnityEngine.Object.Instantiate(model, parent).transform;
            var transforms = root.GetComponentsInChildren<Transform>(true);
            bones = new Transform[count];
            anchors = new Transform[count];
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
                    throw new InvalidOperationException("DemoCompare: некорректная опорная рамка части.");
                seen[id] = true;
                if (slot != VisualSlot.AnchorOnly) bones[id] = FindBone(slot);
                if (slot == VisualSlot.Chest)
                {
                    chest = bones[id];
                    PlatePart = id;
                }
                if (source == PoseSource.Arsa)
                {
                    if ((part.Position - bones[id].position).sqrMagnitude > .0001f)
                        throw new InvalidOperationException("DemoCompare: FBX не совпадает с опорной позой ARSA.");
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
            Present(rest);

            Transform FindBone(VisualSlot slot)
            {
                var name = "Arsa_" + slot;
                var bone = Array.Find(transforms, t => t.name == name);
                if (!bone) throw new InvalidOperationException("DemoCompare: отсутствует кость " + name);
                return bone;
            }

            // Keep deformation valid when a falling limb leaves the imported animation bounds.
            foreach (var renderer in root.GetComponentsInChildren<SkinnedMeshRenderer>())
                renderer.updateWhenOffscreen = true;

            surfaces = Array.ConvertAll(root.GetComponentsInChildren<SkinnedMeshRenderer>(), renderer =>
            {
                var mesh = renderer.sharedMesh;
                var materials = renderer.sharedMaterials;
                var partOfBone = Array.ConvertAll(renderer.bones, PartOf);
                var surface = new Surface
                {
                    Renderer = renderer,
                    Triangles = new int[mesh.subMeshCount][],
                    Zones = new HitZone[mesh.subMeshCount],
                    VertexPart = Array.ConvertAll(mesh.boneWeights, w => partOfBone[w.boneIndex0])
                };
                for (int i = 0; i < mesh.subMeshCount; i++)
                {
                    surface.Triangles[i] = mesh.GetTriangles(i);
                    var material = i < materials.Length && materials[i] ? materials[i].name : "";
                    surface.Zones[i] = hasPlate ? Zone(material) : HitZone.Open;
                }
                return surface;
            });
            plateForward = chest.InverseTransformDirection(Vector3.forward);
            if (hasPlate && !Array.Exists(surfaces, s => Array.IndexOf(s.Zones, HitZone.Plate) >= 0))
                throw new InvalidOperationException("DemoCompare: в модели отсутствует поверхность бронеплиты.");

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

        // Slayver military kit: front plate, plate carrier and helmet shell; everything else is unprotected.
        static HitZone Zone(string material)
        {
            if (material == "FrontPlate") return HitZone.Plate;
            return material.Contains("_Vest2_") || material.Contains("_Caps1_Skin2")
                ? HitZone.SoftArmor : HitZone.Open;
        }

        public Transform Anchor(int id) => anchors[id];

        public void Present(PartPose[] frame)
        {
            foreach (var part in frame)
            {
                int id = part.NativeId;
                var bone = bones[id];
                if (anchors[id] != bone) anchors[id].SetPositionAndRotation(part.Position, part.Rotation);
                if (bone)
                    bone.SetPositionAndRotation(part.Position + part.Rotation * bindCenter[id], part.Rotation * bindRotation[id]);
            }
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
            float nearest = maxDistance;
            bool found = false;
            var baked = new Mesh();
            try
            {
                foreach (var surface in surfaces)
                {
                    var renderer = surface.Renderer;
                    renderer.BakeMesh(baked, true);
                    var vertices = baked.vertices;
                    var toWorld = renderer.transform.localToWorldMatrix;
                    for (int i = 0; i < vertices.Length; i++) vertices[i] = toWorld.MultiplyPoint3x4(vertices[i]);
                    for (int sub = 0; sub < surface.Triangles.Length; sub++)
                    {
                        var triangles = surface.Triangles[sub];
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
                            if (distance < 0f || distance > nearest) continue;
                            nearest = distance;
                            found = true;
                            var normal = Vector3.Cross(ab, ac).normalized;
                            if (Vector3.Dot(normal, direction) > 0f) normal = -normal;
                            int corner = 1f - u - v >= Mathf.Max(u, v) ? 0 : u >= v ? 1 : 2;
                            var zone = surface.Zones[sub];
                            // The plate only stops shots that arrive from the front.
                            if (zone == HitZone.Plate && Vector3.Dot(chest.TransformDirection(plateForward), direction) >= 0f)
                                zone = HitZone.SoftArmor;
                            hit = new SkinHit(from + direction * distance, normal, distance,
                                zone == HitZone.Plate ? PlatePart : surface.VertexPart[triangles[i + corner]], zone);
                        }
                    }
                }
            }
            finally
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(baked);
                else UnityEngine.Object.DestroyImmediate(baked);
            }
            return found;
        }
    }
}
