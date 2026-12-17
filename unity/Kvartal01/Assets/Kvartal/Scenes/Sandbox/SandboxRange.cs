using Kvartal.School.Destruction;
using Kvartal.School.Destruction.UnityAdapters;
using UnityEngine;

namespace Kvartal.Sandbox
{
    public sealed class SandboxRange : MonoBehaviour
    {
        [SerializeField] UnityGlassPaneBehaviour glass;

        void Awake()
        {
            Vector3 size = glass.paneCollider.bounds.size;
            glass.Bind(new GlassPane {
                Position = DestructionAxes.ToGodot(glass.transform.position),
                Size = new Vec2(size.x, size.y)
            });
        }
    }
}
