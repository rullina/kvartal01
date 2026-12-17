using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Kvartal.World.Runtime
{
    /// <summary>
    /// Замена MultiMeshInstance3D Godot: один меш, много матриц, отрисовка Graphics.RenderMeshInstanced.
    /// Матрицы локальны к объекту (как в выгрузке). Экземпляры с нулевым масштабом (выбитые ячейки стен школы)
    /// не рисуются, но остаются в массиве, чтобы индекс j*nu+i не сдвигался (нужно порту разрушения U-23).
    /// Цвет и custom экземпляра лежат в массивах и уходят в шейдеры квартала (Assets/Kvartal/Shaders/Env) как
    /// свойства _InstColor и _InstCustom пачками по 1023 экземпляра; стандартные материалы URP Lit их не читают.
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
        Vector4[] worldColors, worldCustom;   // то же для цвета и custom (по видимым)
        Vector4[] chunkColors = new Vector4[BatchLimit], chunkCustom = new Vector4[BatchLimit];
        MaterialPropertyBlock block;
        int worldCount;
        Bounds worldBounds;
        Matrix4x4 lastLocalToWorld;

        void OnEnable() { Rebuild(); }

        public void Rebuild()
        {
            lastLocalToWorld = transform.localToWorldMatrix;
            if (world == null || world.Length != matrices.Length) world = new Matrix4x4[matrices.Length];
            bool hasColors = colors.Length == matrices.Length, hasCustom = custom.Length == matrices.Length;
            worldColors = hasColors ? new Vector4[matrices.Length] : null;
            worldCustom = hasCustom ? new Vector4[matrices.Length] : null;
            block = new MaterialPropertyBlock();
            var tag = GetComponent<WorldTag>();
            if (tag != null) InstanceUniforms.Fill(block, tag);
            worldCount = 0;
            bool first = true;
            Vector3 ext = mesh != null ? mesh.bounds.extents : Vector3.zero;
            float r = ext.magnitude;
            for (int i = 0; i < matrices.Length; i++)
            {
                if (IsZeroScale(matrices[i])) continue;
                Matrix4x4 m = lastLocalToWorld * matrices[i];
                if (hasColors) worldColors[worldCount] = colors[i];
                if (hasCustom) worldCustom[worldCount] = custom[i];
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
                    layer = gameObject.layer,
                    matProps = block
                };
                for (int start = 0; start < worldCount; start += BatchLimit)
                {
                    int n = Mathf.Min(BatchLimit, worldCount - start);
                    // Массивы свойств индексируются с нуля в каждой пачке: копируем кусок. Без цвета остаются значения шейдера.
                    if (worldColors != null) { System.Array.Copy(worldColors, start, chunkColors, 0, n); block.SetVectorArray("_InstColor", chunkColors); }
                    if (worldCustom != null) { System.Array.Copy(worldCustom, start, chunkCustom, 0, n); block.SetVectorArray("_InstCustom", chunkCustom); }
                    Graphics.RenderMeshInstanced(rp, mesh, s, world, n, start);
                }
            }
        }
    }
}
