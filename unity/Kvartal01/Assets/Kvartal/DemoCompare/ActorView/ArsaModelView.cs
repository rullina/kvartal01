using System;
using UnityEngine;

namespace Kvartal.DemoCompare.ActorView
{
    // A shared fitted skin. Open has additional physical anchors and its own measured bind offsets.
    public sealed class ArsaModelView
    {
        readonly Transform[] bones, anchors;
        readonly Vector3[] bindCenter;
        readonly Quaternion[] bindRotation;
        readonly Transform chest;
        readonly Vector3[] plate;
        readonly int[] plateTriangles;
        readonly Vector3 plateForward;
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

            if (!hasPlate) return;
            plateForward = chest.InverseTransformDirection(Vector3.forward);
            foreach (var renderer in root.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var materials = renderer.sharedMaterials;
                int submesh = Array.FindIndex(materials, m => m && m.name == "FrontPlate");
                if (submesh < 0) continue;
                var baked = new Mesh();
                try
                {
                    renderer.BakeMesh(baked);
                    plate = baked.vertices;
                    plateTriangles = baked.GetTriangles(submesh);
                    for (int i = 0; i < plate.Length; i++)
                        plate[i] = chest.InverseTransformPoint(renderer.transform.TransformPoint(plate[i]));
                }
                finally { UnityEngine.Object.Destroy(baked); }
                break;
            }
            if (plateTriangles == null || plateTriangles.Length == 0)
                throw new InvalidOperationException("DemoCompare: в модели отсутствует поверхность бронеплиты.");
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

        // Ray test the very triangles used by the visible plate, rigidly skinned to Chest.
        // ARSA independently confirms the body part and handles all physical effects.
        public bool TryPlate(Vector3 from, Vector3 direction, float maxDistance,
            out Vector3 point, out Vector3 normal)
        {
            point = normal = default;
            if (plateTriangles == null || Vector3.Dot(chest.TransformDirection(plateForward), direction) >= 0f)
                return false;
            var origin = chest.InverseTransformPoint(from);
            var ray = chest.InverseTransformVector(direction);
            float nearest = maxDistance;
            bool found = false;
            for (int i = 0; i < plateTriangles.Length; i += 3)
            {
                var a = plate[plateTriangles[i]];
                var ab = plate[plateTriangles[i + 1]] - a;
                var ac = plate[plateTriangles[i + 2]] - a;
                var p = Vector3.Cross(ray, ac);
                float det = Vector3.Dot(ab, p);
                if (Mathf.Abs(det) < 1e-8f) continue;
                var offset = origin - a;
                float u = Vector3.Dot(offset, p) / det;
                if (u < 0f || u > 1f) continue;
                var q = Vector3.Cross(offset, ab);
                float v = Vector3.Dot(ray, q) / det;
                if (v < 0f || u + v > 1f) continue;
                float distance = Vector3.Dot(ac, q) / det;
                if (distance < 0f || distance > nearest) continue;
                nearest = distance;
                normal = chest.TransformDirection(Vector3.Cross(ab, ac)).normalized;
                if (Vector3.Dot(normal, direction) > 0f) normal = -normal;
                found = true;
            }
            if (found) point = from + direction * nearest;
            return found;
        }
    }
}
