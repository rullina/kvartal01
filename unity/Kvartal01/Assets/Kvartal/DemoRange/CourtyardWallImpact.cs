using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.DemoRange
{
    // Unity delivers contacts to the static collider, not its damageable parent.
    [DisallowMultipleComponent]
    public sealed class CourtyardWallImpact : MonoBehaviour
    {
        internal CourtyardBreakable Wall { get; set; }

        void OnCollisionEnter(Collision collision)
        {
            var body = collision.rigidbody;
            if (!Wall || !body || body.isKinematic || Time.timeScale <= 0 ||
                body.gameObject.layer != CollisionLayers.ToUnityLayer(CollisionLayers.Vehicle)) return;

            float speed = 0;
            Vector3 point = default;
            for (int i = 0; i < collision.contactCount; i++)
            {
                var contact = collision.GetContact(i);
                float closing = Mathf.Abs(Vector3.Dot(collision.relativeVelocity, contact.normal));
                if (closing <= speed) continue;
                speed = closing;
                point = contact.point;
            }
            if (speed > 0) Wall.Ram(body.mass, speed, body.worldCenterOfMass, point);
        }
    }
}
