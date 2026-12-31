using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.Game.PredatorDamage
{
    // A trigger rides each animated anchor. Vehicle rigidbodies drive the callbacks.
    public sealed class PredatorHitbox : MonoBehaviour
    {
        PredatorHealth owner;
        Collider shape;

        internal static PredatorHitbox Attach(PredatorHealth owner, Transform anchor, bool head, float scale)
        {
            var item = new GameObject(head ? "Head hitbox" : "Torso hitbox")
            {
                layer = CollisionLayers.ToUnityLayer(CollisionLayers.Hitbox)
            };
            item.transform.SetParent(anchor, false);
            var box = item.AddComponent<PredatorHitbox>();
            box.owner = owner;
            var capsule = item.AddComponent<CapsuleCollider>();
            capsule.direction = 2;
            capsule.radius = (head ? .13f : .185f) * scale;
            capsule.height = (head ? .38f : .98f) * scale;
            capsule.isTrigger = true;
            box.shape = capsule;
            return box;
        }

        internal void Show(bool active) => shape.enabled = active;

        void OnTriggerEnter(Collider other) => Contact(other);
        void OnTriggerStay(Collider other) => Contact(other);

        void Contact(Collider other)
        {
            if (other.isTrigger || other.gameObject.layer != CollisionLayers.ToUnityLayer(CollisionLayers.Vehicle))
                return;
            Rigidbody car = other.attachedRigidbody;
            if (!car || !owner || !owner.CanReceive) return;

            // Resolve the chassis face rather than counting speed parallel to its side.
            if (!Physics.ComputePenetration(shape, transform.position, transform.rotation,
                    other, other.transform.position, other.transform.rotation, out Vector3 normal, out _))
                return;
            Vector3 point = shape.ClosestPoint(transform.position - normal);
            Vector3 velocity = car.GetPointVelocity(point);
            owner.CarContact(this, car, point, velocity, Vector3.Dot(velocity, normal));
        }
    }
}
