using System;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.DemoReactions;
using Kvartal.Vehicles.Pilot;
using UnityEngine;

namespace Kvartal.Game
{
    [DisallowMultipleComponent, DefaultExecutionOrder(100)]
    public sealed class VehiclePersonContacts : MonoBehaviour
    {
        readonly VehicleContactBook contacts = new();
        NivaPilotCar car;
        Rigidbody chassis;
        BoxCollider[] boxes;
        NivaPilot pilot;
        PlayerHealth health;
        Func<bool> gameplay;
        Vector3 centre, linear, angular;
        bool sampled;

        public static VehiclePersonContacts Install(NivaPilotCar car, NivaPilot pilot,
            PlayerHealth health, Func<bool> gameplay)
        {
            if (!car || !pilot || !pilot.WalkingController || health == null || gameplay == null ||
                !car.TryGetComponent(out Rigidbody body) || car.TryGetComponent<VehiclePersonContacts>(out _))
                throw new InvalidOperationException("Expected a configured car and pilot, once per car.");
            var boxes = car.GetComponents<BoxCollider>();
            if (boxes.Length == 0) throw new InvalidOperationException("Expected a box chassis.");
            var bridge = car.gameObject.AddComponent<VehiclePersonContacts>();
            bridge.car = car;
            bridge.chassis = body;
            bridge.boxes = boxes;
            bridge.pilot = pilot;
            bridge.health = health;
            bridge.gameplay = gameplay;
            return bridge;
        }

        public void ResetContacts()
        {
            sampled = false;
            contacts.Reset();
        }

        void OnDisable() => ResetContacts();

        // Sample after car commands but before the solver stops the car against a kinematic limb.
        void FixedUpdate()
        {
            sampled = car && car.isActiveAndEnabled && chassis && !chassis.isKinematic &&
                pilot && pilot.isActiveAndEnabled && Time.timeScale > 0 && !pilot.MenuPaused &&
                !health.IsDowned && gameplay();
            if (!sampled) return;
            centre = chassis.worldCenterOfMass;
            linear = chassis.linearVelocity;
            angular = chassis.angularVelocity;
        }

        VehicleImpact Estimate(Vector3 point, Vector3 outward, Vector3 personVelocity)
        {
            var velocity = linear + Vector3.Cross(angular, point - centre);
            return VehicleImpact.Estimate(chassis.mass, UnityAxes.ToCore(centre),
                UnityAxes.ToCore(velocity), UnityAxes.ToCore(personVelocity), UnityAxes.ToCore(outward));
        }

        SwatActor Adult(Collider other)
        {
            if (!other.TryGetComponent(out SwatSegment segment) || !segment.isActiveAndEnabled) return null;
            var actor = segment.GetComponentInParent<SwatActor>();
            return actor && actor.isActiveAndEnabled && actor.Body != null ? actor : null;
        }

        void OnCollisionEnter(Collision collision)
        {
            if (!sampled || health.IsDowned) return;
            var other = collision.collider;
            bool player = other == pilot.WalkingController;
            var adult = player ? null : Adult(other);
            if (player ? pilot.IsDriving : !adult) return;

            VehicleImpact best = default;
            Vector3 point = default;
            for (int i = 0; i < collision.contactCount; i++)
            {
                var contact = collision.GetContact(i);
                var velocity = player ? pilot.WalkingController.velocity :
                    collision.rigidbody ? collision.rigidbody.GetPointVelocity(contact.point) : Vector3.zero;
                var hit = Estimate(contact.point, -contact.normal, velocity);
                if (hit.Damage.Amount <= best.Damage.Amount) continue;
                best = hit;
                point = contact.point;
            }

            if (player)
                contacts.Strike(health, pilot.IsDriving, Time.fixedTimeAsDouble, best);
            else if (contacts.Strike(adult, Time.fixedTimeAsDouble, best))
                adult.Body.ApplyVehicleImpulse(point, UnityAxes.ToUnity(best.Impulse));
        }

        void OnCollisionStay(Collision collision)
        {
            if (!sampled) return;
            var other = collision.collider;
            if (other == pilot.WalkingController) contacts.Stay(health, Time.fixedTimeAsDouble);
            else if (Adult(other) is SwatActor adult) contacts.Stay(adult, Time.fixedTimeAsDouble);
        }

        // The stance-matched player receiver is a trigger. CharacterController contacts alone
        // are insufficient when the car moves and the walker stands still.
        bool PlayerReceiver(Collider other) => !pilot.IsDriving &&
            other.TryGetComponent(out D2HealthReceiver receiver) && receiver.isActiveAndEnabled &&
            receiver.Health == health;

        void OnTriggerEnter(Collider other)
        {
            if (!sampled || health.IsDowned || !PlayerReceiver(other)) return;
            VehicleImpact best = default;
            foreach (var box in boxes)
            {
                if (!box.enabled || box.isTrigger || !Physics.ComputePenetration(
                    other, other.transform.position, other.transform.rotation,
                    box, chassis.position, chassis.rotation, out var outward, out _)) continue;
                var point = box.ClosestPoint(other.bounds.center);
                var hit = Estimate(point, outward, pilot.WalkingController.velocity);
                if (hit.Damage.Amount > best.Damage.Amount) best = hit;
            }
            contacts.Strike(health, pilot.IsDriving, Time.fixedTimeAsDouble, best);
        }

        void OnTriggerStay(Collider other)
        {
            if (sampled && PlayerReceiver(other)) contacts.Stay(health, Time.fixedTimeAsDouble);
        }
    }
}
