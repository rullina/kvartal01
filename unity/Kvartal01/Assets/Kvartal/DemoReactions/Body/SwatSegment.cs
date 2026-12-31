using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.DemoReactions
{
    // One target on the actual collider. HitLanded is a notification, never a second input.
    [DisallowMultipleComponent]
    public sealed class SwatSegment : MonoBehaviour, IBulletTarget
    {
        internal SwatBody Owner;
        internal int Index;
        public string Zone { get; internal set; }

        public System.Action HoldWallPin() => Owner?.HoldWallPin(Index);

        public bool BulletHit(BulletHitInfo info)
        {
            if (info == null || !enabled || !gameObject.activeInHierarchy || Owner == null) return false;
            if (D2Encounter.BlocksPoliceHit(this, info)) return true;
            info.Zone = Zone;
            Owner.Contact(Index, info);
            return true;
        }
    }
}
