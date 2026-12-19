using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.DemoPistol
{
    // Fixture-only sentinel on an inanimate block. D1 must never deliver its token
    // to this unrelated IBulletTarget implementation.
    internal sealed class D1OtherTargetProbe : MonoBehaviour, IBulletTarget
    {
        public int Calls { get; private set; }
        public bool BulletHit(BulletHitInfo info) { Calls++; return false; }
    }
}
