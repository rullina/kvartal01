using UnityEngine;

namespace Kvartal.Sandbox
{
    // Размер граней у примитивов двора задаётся масштабом Transform.
    // Меняем только UV и тангенты экземпляра, оставляем общий Cube и BoxCollider как есть.
    [RequireComponent(typeof(MeshFilter))]
    [DisallowMultipleComponent]
    public sealed class SandboxBoxUV : MonoBehaviour
    {
        [SerializeField, Min(.01f)] float tileMetres = 1f;
        [SerializeField] bool benchAtlas;

        Mesh instance;

        void Awake()
        {
            instance = GetComponent<MeshFilter>().mesh;
            var vertices = instance.vertices;
            var normals = instance.normals;
            var scale = transform.lossyScale;
            var uv = new Vector2[vertices.Length];
            for (int i = 0; i < vertices.Length; ++i)
            {
                var p = vertices[i];
                var n = normals[i];
                if (benchAtlas)
                {
                    // Прямые участки доски и кромки на атласе Painted Wooden Bench.
                    if (Mathf.Abs(n.y) > .5f)
                        uv[i] = new Vector2(.257f + .496f * p.x, .885f + .147f * p.z);
                    else
                    {
                        float along = Mathf.Abs(n.x) > .5f ? .205f * p.z : p.x;
                        uv[i] = new Vector2(.267f + .45f * along, .035f + .025f * p.y);
                    }
                    continue;
                }

                Vector3 metres = Vector3.Scale(p, scale);
                if (Mathf.Abs(n.y) > .5f)
                    uv[i] = new Vector2(metres.x, metres.z) / tileMetres;
                else if (Mathf.Abs(n.x) > .5f)
                    uv[i] = new Vector2(metres.z * n.x, metres.y) / tileMetres;
                else
                    uv[i] = new Vector2(-metres.x * n.z, metres.y) / tileMetres;
            }
            instance.uv = uv;
            instance.RecalculateTangents();
        }

        void OnDestroy()
        {
            if (instance) Destroy(instance);
        }
    }
}
