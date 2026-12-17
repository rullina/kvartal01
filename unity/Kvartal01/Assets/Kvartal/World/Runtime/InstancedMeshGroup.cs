using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Kvartal.World.Runtime
{
    /// <summary>
    /// Замена MultiMeshInstance3D Godot: один меш, много матриц, отрисовка Graphics.RenderMeshInstanced.
    /// Матрицы локальны к объекту (как в выгрузке). Экземпляры с нулевым масштабом (выбитые ячейки стен школы)
    /// не рисуются, но остаются в массиве, чтобы индекс j*nu+i не сдвигался (нужно порту разрушения U-23).
    /// Цвет и custom экземпляра лежат в массивах: URP Lit их не читает, они ждут Shader Graph (U-20…U-22).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class InstancedMeshGroup : MonoBehaviour
    {
        public Mesh mesh;
        public Material[] materials = new Material[0];
        public Matrix4x4[] matrices = new Matrix4x4[0];
        public Vector4[] colors = new Vector4[0];
        public Vector4[] custom = new Vector4[0];
        public ShadowCastingMode shadows = ShadowCastingMode.On;

        const int BatchLimit = 1023;
        Matrix4x4[] world;          // видимые экземпляры в мировых координатах
        int worldCount;
        Bounds worldBounds;
        Matrix4x4 lastLocalToWorld;

        void OnEnable() { Rebuild(); }

        public void Rebuild()
        {
            lastLocalToWorld = transform.localToWorldMatrix;
            if (world == null || world.Length != matrices.Length) world = new Matrix4x4[matrices.Length];
            worldCount = 0;
            bool first = true;
            Vector3 ext = mesh != null ? mesh.bounds.extents : Vector3.zero;
            float r = ext.magnitude;
            for (int i = 0; i < matrices.Length; i++)
            {
                if (IsZeroScale(matrices[i])) continue;
                Matrix4x4 m = lastLocalToWorld * matrices[i];
                world[worldCount++] = m;
                Vector3 c = m.MultiplyPoint3x4(mesh != null ? mesh.bounds.center : Vector3.zero);
                var b = new Bounds(c, Vector3.one * (2f * r * MaxScale(m)));
                if (first) { worldBounds = b; first = false; } else worldBounds.Encapsulate(b);
            }
        }

        static bool IsZeroScale(Matrix4x4 m)
        {
            return m.GetColumn(0).sqrMagnitude < 1e-12f || m.GetColumn(1).sqrMagnitude < 1e-12f || m.GetColumn(2).sqrMagnitude < 1e-12f;
        }

        static float MaxScale(Matrix4x4 m)
        {
            return Mathf.Sqrt(Mathf.Max(m.GetColumn(0).sqrMagnitude, Mathf.Max(m.GetColumn(1).sqrMagnitude, m.GetColumn(2).sqrMagnitude)));
        }

        void Update()
        {
            if (mesh == null || worldCount == 0) return;
            if (transform.localToWorldMatrix != lastLocalToWorld) Rebuild();
            int subCount = Mathf.Min(mesh.subMeshCount, materials.Length);
            for (int s = 0; s < subCount; s++)
            {
                if (materials[s] == null) continue;
                var rp = new RenderParams(materials[s])
                {
                    shadowCastingMode = shadows,
                    receiveShadows = true,
                    worldBounds = worldBounds,
                    layer = gameObject.layer
                };
                for (int start = 0; start < worldCount; start += BatchLimit)
                    Graphics.RenderMeshInstanced(rp, mesh, s, world, Mathf.Min(BatchLimit, worldCount - start), start);
            }
        }
    }
}
