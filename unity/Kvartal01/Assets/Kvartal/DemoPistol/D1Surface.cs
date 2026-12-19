using Kvartal.Core.Ballistics;
using UnityEngine;

namespace Kvartal.DemoPistol
{
    // BulletSurface in A3 is not a standalone serializable script asset. Persist only
    // this small tag and install the shared runtime component when the scene starts.
    [DisallowMultipleComponent]
    public sealed class D1Surface : MonoBehaviour
    {
        public string kind = "concrete";
        void Awake()
        {
            var surface = GetComponent<BulletSurface>() ?? gameObject.AddComponent<BulletSurface>();
            surface.surface = kind;
        }
    }
}
