using UnityEngine;

namespace Kvartal.World.Runtime
{
    /// <summary>
    /// Map Godot instance uniforms (e.g. ground tint and kind) to MaterialPropertyBlock. WorldTag stores values
    /// as JSON strings because prefabs omit renderer property blocks. Numbers use SetFloat and arrays use SetVector.
    /// Pass raw values for the shader to convert colors (docs/unity/env-shaders.md).
    /// </summary>
    public static class InstanceUniforms
    {
        public static void Fill(MaterialPropertyBlock block, WorldTag tag)
        {
            for (int i = 0; i < tag.instanceParamKeys.Length; i++)
            {
                string name = "_" + tag.instanceParamKeys[i];
                object v = MiniJson.Parse(tag.instanceParamValues[i]);
                if (v is double) block.SetFloat(name, (float)(double)v);
                else
                {
                    double[] a = J.Doubles(v);
                    if (a.Length == 0) continue;
                    block.SetVector(name, new Vector4(At(a, 0), At(a, 1), At(a, 2), At(a, 3)));
                }
            }
        }

        static float At(double[] a, int i) { return i < a.Length ? (float)a[i] : 0f; }
    }

    /// <summary>On enable, applies WorldTag instance uniforms to MeshRenderer. InstancedMeshGroup handles MultiMesh.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(WorldTag))]
    public sealed class InstanceUniformApplier : MonoBehaviour
    {
        void OnEnable()
        {
            var r = GetComponent<Renderer>();
            var tag = GetComponent<WorldTag>();
            if (r == null || tag == null || tag.instanceParamKeys.Length == 0) return;
            var block = new MaterialPropertyBlock();
            InstanceUniforms.Fill(block, tag);
            r.SetPropertyBlock(block);
        }
    }
}
