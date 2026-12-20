using UnityEngine;

namespace Kvartal.OfficerImpactLab
{
    public sealed class OfficerFootContact : MonoBehaviour
    {
        internal Collider Floor, Block;
        internal bool FloorContact, BlockContact;

        internal void Clear() => FloorContact = BlockContact = false;

        void OnCollisionEnter(Collision hit) => Sample(hit);
        void OnCollisionStay(Collision hit) => Sample(hit);

        void Sample(Collision hit)
        {
            if (hit.contactCount == 0) return;
            FloorContact |= hit.collider == Floor;
            BlockContact |= hit.collider == Block;
        }
    }
}
