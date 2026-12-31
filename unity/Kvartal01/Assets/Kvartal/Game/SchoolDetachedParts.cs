#if KVARTAL_ONE_MAP
using System;
using System.Collections.Generic;
using Kvartal.DemoCompare.ActorView;
using Kvartal.DemoCompare.Contracts;
using UnityEngine;

namespace Kvartal.Game
{
    public sealed partial class SchoolFixtures
    {
        // No native body, pose anchor, imported mesh or shared material is modified.
        // The only Rigidbody belongs to loose world debris, outside the character.
        sealed class LoosePart
        {
            internal GameObject Root;
            internal Mesh Mesh;

            internal void Release()
            {
                if (Root) { Root.SetActive(false); Destroy(Root); }
                if (Mesh) Destroy(Mesh);
            }
        }

        readonly List<LoosePart> looseParts = new List<LoosePart>(4);
        readonly Dictionary<int, Transform> contactAnchors = new Dictionary<int, Transform>();
        SkinnedMeshRenderer cutSkin;
        Mesh intactSkin, remainingSkin;
        internal int LooseCount => looseParts.Count;
        int missingSlots;
        Vector3[] previousPositions, partSpeeds;

        bool PartDetached(int id) => SchoolPartRules.Missing(missingSlots, Source, id);

        Reply ProbeAttached(ref Vec3 from, Vec3 to) =>
            world && !injury.Adult ? Reply.Reject(Status.Miss, "No eligible actor") :
            SchoolPartRules.Probe(backend, Source, missingSlots, ref from, to);

        // Existing arrows retain their Transform reference across a cut.
        Transform ContactAnchor(int id)
        {
            if (!world || fitted == null) return Part(id);
            if (contactAnchors.TryGetValue(id, out var anchor) && anchor) return anchor;
            anchor = new GameObject("School contact " + id).transform;
            anchor.SetParent(Part(id), false);
            contactAnchors[id] = anchor;
            return anchor;
        }

        void StepDetachedParts()
        {
            if (!DismembermentEnabled || fitted == null || markers == null) return;
            bool first = previousPositions == null || previousPositions.Length != markers.Length;
            if (first)
            {
                previousPositions = new Vector3[markers.Length];
                partSpeeds = new Vector3[markers.Length];
            }
            float dt = Time.fixedDeltaTime;
            foreach (var marker in markers)
            {
                int id = marker.NativeId;
                if (!first && dt > 0 && !PartDetached(id))
                    partSpeeds[id] = Vector3.ClampMagnitude((marker.Position - previousPositions[id]) / dt, 18f);
                previousPositions[id] = marker.Position;
            }
        }

        void ResetDetachedParts()
        {
            if (cutSkin && cutSkin.sharedMesh == remainingSkin) cutSkin.sharedMesh = intactSkin;
            if (remainingSkin) Destroy(remainingSkin);
            cutSkin = null;
            intactSkin = remainingSkin = null;
            foreach (var anchor in contactAnchors.Values)
                if (anchor) { anchor.gameObject.SetActive(false); Destroy(anchor.gameObject); }
            contactAnchors.Clear();
            foreach (var piece in looseParts) piece.Release();
            looseParts.Clear();
            previousPositions = partSpeeds = null;
            missingSlots = 0;
        }

        // The host authorizes adult-only cuts. Do not invalidate a live SDK grab/pin.
        bool TryDetachPart(int id, Vector3 direction, float impulse)
        {
            if (!DismembermentEnabled || !injury.Adult || !world || !Visible || fitted == null || backend == null || Held || dragging ||
                !(impulse >= 0) || float.IsInfinity(impulse) ||
                !(direction.sqrMagnitude >= 0) || float.IsInfinity(direction.sqrMagnitude)) return false;
            int cut = SchoolPartRules.Cut(Source, id, missingSlots);
            if (cut == 0) return false;

            // The current Tactical and Civilian import contract is one 17-bone skin.
            // Reject unexpected layouts atomically instead of hiding only one layer.
            var skin = fitted.SingleSkin;
            if (!skin ||
                !skin.enabled || !skin.gameObject.activeInHierarchy || !skin.sharedMesh ||
                !skin.sharedMesh.isReadable || (remainingSkin && skin.sharedMesh != remainingSkin)) return false;
            var old = skin.sharedMesh;
            var source = intactSkin ? intactSkin : old;
            Mesh next = null;
            var piece = new LoosePart();
            bool committed = false;
            var moved = new List<int>(3);
            try
            {
                var bones = skin.bones;
                var slots = new VisualSlot[bones.Length];
                if (bones.Length != 17 || source.bindposeCount != bones.Length) return false;
                for (int i = 0; i < bones.Length; i++)
                {
                    if (!bones[i] || !bones[i].name.StartsWith("Arsa_", StringComparison.Ordinal) ||
                        !Enum.TryParse(bones[i].name.Substring(5), false, out VisualSlot slot) ||
                        slot < VisualSlot.Pelvis || slot > VisualSlot.RightFoot || Array.IndexOf(slots, slot) >= 0)
                        return false;
                    slots[i] = slot;
                }

                var weights = source.boneWeights;
                if (weights.Length != old.vertexCount) return false;
                var ownerSlots = Array.ConvertAll(weights, w => slots[w.boneIndex0]);
                int count = old.subMeshCount;
                var keep = new int[count][];
                var release = new int[count][];
                int kept = 0, freed = 0;
                for (int s = 0; s < count; s++)
                {
                    if (old.GetTopology(s) != MeshTopology.Triangles) return false;
                    SchoolPartRules.Partition(old.GetTriangles(s), ownerSlots, cut, out keep[s], out release[s]);
                    kept += keep[s].Length;
                    freed += release[s].Length;
                }
                if (freed == 0 || kept == 0) return false;

                piece.Mesh = new Mesh { name = "School loose skin", indexFormat = old.indexFormat };
                // Match the posed surface used for weapon hits and wound projection.
                skin.BakeMesh(piece.Mesh, true);
                if (piece.Mesh.vertexCount != old.vertexCount) return false;
                piece.Mesh.subMeshCount = count;
                next = Instantiate(source);
                next.name = "School retained skin";
                for (int s = 0; s < count; s++)
                {
                    piece.Mesh.SetTriangles(release[s], s, false);
                    next.SetTriangles(keep[s], s, false);
                }
                // Stop the remaining seam following an invisible distal bone.
                int removed = missingSlots | cut;
                int[] remap = new int[bones.Length];
                for (int i = 0; i < slots.Length; i++)
                {
                    var slot = slots[i];
                    while (SchoolPartRules.Contains(removed, slot)) slot = SchoolPartRules.Parent(slot);
                    remap[i] = Array.IndexOf(slots, slot);
                }
                for (int i = 0; i < weights.Length; i++)
                {
                    var w = weights[i];
                    w.boneIndex0 = remap[w.boneIndex0];
                    if (w.weight1 > 0) w.boneIndex1 = remap[w.boneIndex1];
                    if (w.weight2 > 0) w.boneIndex2 = remap[w.boneIndex2];
                    if (w.weight3 > 0) w.boneIndex3 = remap[w.boneIndex3];
                    weights[i] = w;
                }
                next.boneWeights = weights;
                if (!BuildLoosePart(piece, skin, ownerSlots, release, cut, id, out var body)) return false;
                for (int i = 0; i < NativePoseMap.Count(Source); ++i)
                {
                    if (!SchoolPartRules.Missing(cut, Source, i)) continue;
                    var anchor = ContactAnchor(i);
                    moved.Add(i);
                    anchor.SetParent(piece.Root.transform, true);
                }
                skin.sharedMesh = next;
                piece.Root.SetActive(true);
                if (partSpeeds != null) body.linearVelocity = partSpeeds[id];
                body.AddForceAtPosition(direction.normalized * Mathf.Min(impulse, 7f * body.mass),
                    Part(id).position, ForceMode.Impulse);
                looseParts.Add(piece);
                intactSkin = source;
                cutSkin = skin;
                var retired = remainingSkin;
                remainingSkin = next;
                missingSlots = removed;
                committed = true;
                if (retired) Destroy(retired);
                arenaFx?.RemoveDetachedMarks(PartDetached);
                return true;
            }
            catch (Exception problem)
            {
                Debug.LogWarning("School cut rejected: " + problem.Message);
                return false;
            }
            finally
            {
                if (!committed)
                {
                    if (skin && skin.sharedMesh == next) skin.sharedMesh = old;
                    foreach (int i in moved) contactAnchors[i].SetParent(Part(i), true);
                    piece.Release();
                    if (next) Destroy(next);
                }
            }
        }

        bool BuildLoosePart(LoosePart piece, SkinnedMeshRenderer skin, VisualSlot[] owners,
            int[][] triangles, int cut, int id, out Rigidbody body)
        {
            body = null;
            var vertices = piece.Mesh.vertices;
            var bounds = new Bounds[18];
            var seen = new bool[18];
            var local = skin.transform.localToWorldMatrix;
            var toSegment = new Matrix4x4[18];
            var anchors = new Transform[18];
            NativePoseMap.TrySlot(Source, id, out var start);
            for (int i = 0; i < NativePoseMap.Count(Source); i++)
            {
                if (!NativePoseMap.TrySlot(Source, i, out var slot) || !SchoolPartRules.Contains(cut, slot)) continue;
                anchors[(int)slot] = Part(i);
                toSegment[(int)slot] = Part(i).worldToLocalMatrix * local;
            }
            Bounds graphic = default;
            bool first = true;
            foreach (var sub in triangles)
                foreach (int index in sub)
                {
                    var vertex = vertices[index];
                    int segment = (int)(SchoolPartRules.Contains(cut, owners[index]) ? owners[index] : start);
                    var point = toSegment[segment].MultiplyPoint3x4(vertex);
                    if (!(point.sqrMagnitude < 4f)) return false;
                    if (!seen[segment]) bounds[segment] = new Bounds(point, Vector3.zero);
                    else bounds[segment].Encapsulate(point);
                    seen[segment] = true;
                    if (first) graphic = new Bounds(vertex, Vector3.zero);
                    else graphic.Encapsulate(vertex);
                    first = false;
                }
            if (first || !seen[(int)start]) return false;
            piece.Mesh.bounds = graphic;
            piece.Root = new GameObject("School debris " + id);
            piece.Root.SetActive(false);
            piece.Root.layer = Kvartal.Contracts.CollisionLayers.ToUnityLayer(Kvartal.Contracts.CollisionLayers.Debris);
            var root = piece.Root.transform;
            root.position = local.MultiplyPoint3x4(graphic.center);
            var art = new GameObject("Baked skin");
            art.layer = piece.Root.layer;
            art.transform.SetParent(root, false);
            art.transform.SetPositionAndRotation(skin.transform.position, skin.transform.rotation);
            art.transform.localScale = skin.transform.lossyScale;
            art.AddComponent<MeshFilter>().sharedMesh = piece.Mesh;
            var renderer = art.AddComponent<MeshRenderer>();
            var materials = skin.sharedMaterials;
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = skin.shadowCastingMode;
            renderer.receiveShadows = skin.receiveShadows;
            var block = new MaterialPropertyBlock();
            skin.GetPropertyBlock(block);
            if (!block.isEmpty) renderer.SetPropertyBlock(block);
            for (int i = 0; i < materials.Length; ++i)
            {
                skin.GetPropertyBlock(block, i);
                if (!block.isEmpty) renderer.SetPropertyBlock(block, i);
            }
            // Fit one collision box per released segment in the frozen native frame.
            for (int i = 0; i < seen.Length; i++)
            {
                if (!seen[i]) continue;
                var shape = new GameObject("Debris shape " + (VisualSlot)i);
                shape.layer = piece.Root.layer;
                shape.transform.SetParent(root, false);
                shape.transform.SetPositionAndRotation(anchors[i].position, anchors[i].rotation);
                var collider = shape.AddComponent<BoxCollider>();
                collider.center = bounds[i].center;
                collider.size = Vector3.Max(bounds[i].size, Vector3.one * .025f);
            }
            body = piece.Root.AddComponent<Rigidbody>();
            body.mass = SchoolPartRules.Mass(cut);
            body.maxAngularVelocity = 14f;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            return true;
        }
    }
}
#endif
