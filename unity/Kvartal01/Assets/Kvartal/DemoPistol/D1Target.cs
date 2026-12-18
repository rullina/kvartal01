using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.DemoPistol
{
    // Intended only for an inert range target; does not implement damage.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(D1Impact))]
    public sealed class D1Target : MonoBehaviour, IBulletTarget
    {
        public int Hits { get; private set; }

        public bool BulletHit(BulletHitInfo info)
        {
            if (info == null || !isActiveAndEnabled) return false;
            Hits++;
            GetComponent<D1Impact>().Show(info, SurfaceKinds.ForImpact(info.Collider));
            return true;
        }

        public void ClearMarks()
        {
            Hits = 0;
            GetComponent<D1Impact>().ClearMarks();
        }
    }
}
