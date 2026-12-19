using UnityEngine;

namespace Kvartal.DemoRange
{
    // CharacterController resolves contacts but does not push rigidbodies.
    public sealed class CourtyardBoxPush : MonoBehaviour
    {
        internal Rigidbody Box { get; set; }
        internal int Pushes { get; private set; }

        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (!Box || hit.collider.attachedRigidbody != Box || Mathf.Abs(hit.normal.y) > .55f) return;
            Vector3 direction = Vector3.ProjectOnPlane(-hit.normal, Vector3.up).normalized;
            if (Vector3.Dot(hit.moveDirection, direction) <= .1f) return;

            float speed = Vector3.Dot(Box.linearVelocity, direction);
            float change = Mathf.Clamp(1.5f - speed, 0f, 10f * Time.deltaTime);
            if (change <= 0f) return;
            Box.AddForce(direction * change, ForceMode.VelocityChange);
            Pushes++;
        }
    }
}
