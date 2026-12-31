using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Kvartal.Game.WoundVisuals
{
    // Shared scratch space for hit searches and for skins whose source data is CPU-inaccessible.
    internal sealed class StainSurface
    {
        readonly Mesh sample = new Mesh { name = "Wound pose sample" };
        readonly List<SkinnedMeshRenderer> candidates = new();
        readonly List<Material> materials = new();
        readonly List<int> faces = new(), part = new();
        readonly List<Vector3> world = new();
        readonly List<Vector3> local = new();
        readonly List<int> vertices = new();
        readonly List<Vector3> uv = new();
        internal void Release() => WoundStains.Release(sample);

        // BakeMesh produces a readable snapshot even for imported civilians with Read/Write off.
        internal List<Vector3> Sample(SkinnedMeshRenderer renderer)
        {
            Sample(renderer, local);
            return local;
        }

        internal void Sample(SkinnedMeshRenderer renderer, List<Vector3> vertices)
        {
            renderer.BakeMesh(sample);
            sample.GetVertices(vertices);
        }

        internal StainPatch Project(Transform root, Vector3 point, Material dye, int hitCount)
        {
            var best = Find(root, point, dye, out var sampled, out _);
            if (!best || vertices.Count == 0) return null;
            return new StainPatch(best, vertices, uv, sampled == best ? local : Sample(best), dye, hitCount);
        }

        internal SkinnedMeshRenderer Find(Transform root, Vector3 point, Material dye,
            out SkinnedMeshRenderer sampled, out SkinPoint contact)
        {
            sampled = null;
            contact = default;
            root.GetComponentsInChildren(false, candidates);
            SkinnedMeshRenderer best = null;
            float distance = StainProjection.Reach * StainProjection.Reach;
            foreach (var renderer in candidates)
            {
                if (!renderer.enabled || renderer.forceRenderingOff || renderer.sharedMaterial == dye ||
                    renderer.bounds.SqrDistance(point) > distance) continue;
                Mesh source = renderer.sharedMesh;
                if (!source || source.vertexCount > 100000) continue;

                // Ignore transparent attachments, including legacy D2 impact decals.
                renderer.GetSharedMaterials(materials);
                faces.Clear();
                Sample(sampled = renderer);
                Mesh pose = sample;
                for (int i = 0; i < pose.subMeshCount && i < materials.Count; ++i)
                {
                    if (!materials[i] || materials[i].renderQueue > 2500 ||
                        (materials[i].IsKeywordEnabled("_ALPHATEST_ON") && materials[i].name != "K01 Shepherd coat") ||
                        materials[i].name == "m158_opacity" ||
                        pose.GetTopology(i) != MeshTopology.Triangles) continue;
                    pose.GetTriangles(part, i);
                    faces.AddRange(part);
                }
                if (faces.Count == 0) continue;
                Matrix4x4 transform = renderer.transform.localToWorldMatrix;
                world.Clear();
                foreach (Vector3 v in local) world.Add(transform.MultiplyPoint3x4(v));
                var hit = StainProjection.Find(world, faces, point);
                if (hit.Face < 0 || hit.Distance2 >= distance) continue;
                best = renderer;
                distance = hit.Distance2;
                if (!dye)
                {
                    contact = new SkinPoint(world, faces, hit);
                    continue;
                }
                vertices.Clear();
                uv.Clear();
                StainProjection.Select(world, faces, hit, vertices, uv);
            }
            candidates.Clear();
            materials.Clear();
            return best;
        }
    }

    internal sealed class StainPatch
    {
        internal readonly SkinnedMeshRenderer Source;
        internal readonly int HitCount;
        readonly Mesh original;
        readonly Renderer overlay;
        readonly Mesh patch = new Mesh { name = "Wound surface" };
        readonly int[] indices;
        readonly Vector3[] positions;
        readonly MaterialPropertyBlock properties = new();
        static readonly int Stain = Shader.PropertyToID("_Stain");
        float saturation;
        internal bool Valid => overlay && Source && original && Source.sharedMesh == original;
        internal bool NeedsSample => overlay is MeshRenderer;

        internal StainPatch(SkinnedMeshRenderer source, List<int> ids, List<Vector3> uv, List<Vector3> pose, Material dye, int hitCount)
        {
            Source = source;
            HitCount = hitCount;
            original = source.sharedMesh;
            indices = ids.ToArray();
            positions = new Vector3[indices.Length];
            var go = new GameObject("Wound stain") { layer = source.gameObject.layer };
            go.transform.SetParent(source.transform, false);

            // Reuse the original bind pose on readable four-weight rigs. Preserve animated
            // blend shapes and non-readable imports via indexed samples in LateUpdate.
            if (original.isReadable && original.blendShapeCount == 0
                && original.boneWeights is BoneWeight[] weights && weights.Length == original.vertexCount)
            {
                var rest = original.vertices;
                var bones = new BoneWeight[indices.Length];
                for (int i = 0; i < indices.Length; ++i)
                {
                    positions[i] = rest[indices[i]];
                    bones[i] = weights[indices[i]];
                }
                patch.vertices = positions;
                patch.bindposes = original.bindposes;
                patch.boneWeights = bones;
                var target = go.AddComponent<SkinnedMeshRenderer>();
                target.bones = source.bones;
                target.rootBone = source.rootBone;
                target.sharedMesh = patch;
                target.localBounds = source.localBounds;
                target.quality = source.quality;
                target.updateWhenOffscreen = source.updateWhenOffscreen;
                overlay = target;
            }
            else
            {
                patch.MarkDynamic();
                Follow(pose);
                go.AddComponent<MeshFilter>().sharedMesh = patch;
                overlay = go.AddComponent<MeshRenderer>();
            }
            var triangles = new int[ids.Count];
            for (int i = 0; i < triangles.Length; ++i) triangles[i] = i;
            patch.SetUVs(0, uv);
            patch.triangles = triangles;
            overlay.sharedMaterial = dye;
            overlay.shadowCastingMode = ShadowCastingMode.Off;
            overlay.receiveShadows = false;
            overlay.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            overlay.lightProbeUsage = LightProbeUsage.Off;
            overlay.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        internal void Follow(List<Vector3> pose)
        {
            for (int i = 0; i < positions.Length; ++i) positions[i] = pose[indices[i]];
            patch.vertices = positions;
            patch.RecalculateBounds();
        }

        internal bool Show(bool enabled)
        {
            if (!overlay) return false;
            overlay.enabled = enabled && Source && Source.enabled && !Source.forceRenderingOff
                && (!NeedsSample || Source.isVisible);
            return overlay.enabled && Source.gameObject.activeInHierarchy;
        }

        internal void Set(float amount, float intensity)
        {
            if (!overlay) return;
            saturation = Mathf.Max(saturation, amount);
            properties.SetVector(Stain, new Vector4(saturation, intensity, 0, 0));
            overlay.SetPropertyBlock(properties);
        }

        internal void Release()
        {
            if (overlay)
            {
                overlay.enabled = false;
                WoundStains.Release(overlay.gameObject);
            }
            WoundStains.Release(patch);
        }
    }
}
