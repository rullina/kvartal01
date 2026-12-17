using UnityEngine;

namespace Kvartal.Bench
{
    /// <summary>Качает кость вверх-вниз: заставляет SkinnedMeshRenderer и ткань работать как в сцене с людьми.</summary>
    public sealed class BenchMotion : MonoBehaviour
    {
        public float amplitude = 0.03f;
        public float speed = 1.5f;
        public float phase;
        Vector3 start;

        void Awake() { start = transform.localPosition; }

        void Update()
        {
            transform.localPosition = start + new Vector3(0f, Mathf.Sin(Time.time * speed + phase) * amplitude, 0f);
        }
    }
}
