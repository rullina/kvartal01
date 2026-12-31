#if KVARTAL_ONE_MAP
using UnityEngine;

namespace Kvartal.Game.Checks
{
    // Read-only witness on the test driver. Neither creates nor forwards a hit.
    public sealed class BumperWitness : MonoBehaviour
    {
        internal Rigidbody Other;
        internal float Slide, NormalImpulse;
        internal int Points;

        void OnCollisionEnter(Collision collision) => Record(collision);
        void OnCollisionStay(Collision collision) => Record(collision);

        void Record(Collision collision)
        {
            if (!Other || collision.rigidbody != Other) return;
            Points += collision.contactCount;
            for (int i=0;i<collision.contactCount;i++)
            {
                var normal=collision.GetContact(i).normal;
                Slide=Mathf.Max(Slide, Vector3.ProjectOnPlane(collision.relativeVelocity,normal).magnitude);
                NormalImpulse=Mathf.Max(NormalImpulse, Mathf.Abs(Vector3.Dot(collision.impulse,normal)));
            }
        }
    }
}
#endif
