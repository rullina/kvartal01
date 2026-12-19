using Kvartal.Core.Ballistics;
using UnityEngine;

namespace Kvartal.DemoYard
{
    // BulletSurface is declared in UnityBulletWorld.cs. Store the tag on a serializable
    // component and install the shared runtime metadata once for footsteps and impacts.
    [DisallowMultipleComponent, RequireComponent(typeof(Collider))]
    public sealed class YardSurface : MonoBehaviour
    {
        public string kind;

        void Awake()
        {
            if (!TryGetComponent<BulletSurface>(out var surface))
                surface = gameObject.AddComponent<BulletSurface>();
            surface.surface = kind;
        }
    }
}
