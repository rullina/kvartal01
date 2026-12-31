using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using UnityEngine;

namespace Kvartal.DemoRange
{
    // The vehicle remains the first hit and consumes the projectile. No round exits the cabin.
    public static class DriverReceiver
    {
        static readonly int VehicleLayer = CollisionLayers.ToUnityLayer(CollisionLayers.Vehicle);

        internal static Vec3 Feet(Transform car, Vector3 eye)
        {
            // PlayerHealth expects a foot position and measures blast distance one metre above it.
            Vector3 seat = car.InverseTransformPoint(eye);
            seat.y = 0f;
            return UnityAxes.ToCore(car.TransformPoint(seat));
        }

        internal static void Receive(PlayerHealth health, Transform car, Vector3 eye, bool patrol, BulletHitInfo hit)
        {
            if (health.IsDowned || health.Invulnerable || hit == null ||
                (hit.Source != "police" && hit.Source != "swat") ||
                !(hit.Damage > 0) || double.IsInfinity(hit.Damage) ||
                !hit.Position.IsFinite || !hit.Normal.IsFinite || !hit.Velocity.IsFinite ||
                !(hit.Collider is UnityBulletCollider contact)) return;
            Collider shell = contact.Collider;
            if (!shell || !shell.enabled || shell.isTrigger || shell.gameObject.layer != VehicleLayer ||
                shell.transform != car || !(shell is BoxCollider)) return;

            Vector3 point = car.InverseTransformPoint(UnityAxes.ToUnity(hit.Position));
            Vector3 normal = car.InverseTransformDirection(UnityAxes.ToUnity(hit.Normal));
            Vector3 velocity = car.InverseTransformDirection(UnityAxes.ToUnity(hit.Velocity));
            if (!ReachesDriver(point, normal, velocity, car.InverseTransformPoint(eye), patrol)) return;
            health.Position = Feet(car, eye);
            health.Damage(hit.Damage, health.Position - hit.Velocity);
        }

        // Car-local Unity metres, +Z forward. Only the occupied vehicle can call this after a shell hit.
        public static bool ReachesDriver(Vector3 point, Vector3 normal, Vector3 velocity, Vector3 eye, bool patrol)
        {
            Vector3 ray = velocity.normalized;
            if (!(Vector3.Dot(ray, normal) < -.001f)) return false;
            if (!Opening(point, normal, ray, patrol)) return false;

            // A rear approach must also clear the seat back and head restraint.
            if (point.z < eye.z - .21f && ray.z > 0)
            {
                Vector3 back = point + ray * ((eye.z - .21f - point.z) / ray.z);
                if (Mathf.Abs(back.x - eye.x) < .23f && back.y < eye.y + .025f) return false;
            }
            return Intersects(point - eye, ray, new Vector3(.115f, .14f, .13f)) ||
                Intersects(point - eye + Vector3.up * .325f, ray, new Vector3(.195f, .235f, .135f));
        }

        static bool Opening(Vector3 p, Vector3 normal, Vector3 ray, bool patrol)
        {
            // PatrolBody has open frames. The Niva uses the glass bands projected onto its chassis by
            // NivaDamage.WindowAt, narrowed at the window frames and checked again at the windshield.
            if (patrol)
            {
                if (p.y < 1.23f || p.y > 1.84f) return false;
                if (normal.z > .99f) return Mathf.Abs(p.x) < .72f;
                if (normal.z < -.99f) return Mathf.Abs(p.x) < .71f &&
                    (p.y > 1.41f || Mathf.Abs(p.x - .18f) > .39f);
                if (Mathf.Abs(normal.x) < .99f) return false;
                float pillar = .61f - .306f * (p.y - 1.536f);
                return (p.z > -.28f && p.z < pillar - .06f) || (p.z > -1.72f && p.z < -.40f);
            }

            if (p.y < 1.06f || p.y > 1.41f) return false;
            if (normal.z > .99f)
            {
                if (Mathf.Abs(p.x) > .66f || p.y > 1.31f) return false;
                // The front face of the physics box is at the bumper, ahead of the sloped glass.
                if (ray.z + ray.y >= -.001f) return false;
                Vector3 glass = p + ray * ((1.65f - p.z - p.y) / (ray.z + ray.y));
                return Mathf.Abs(glass.x) < .63f && glass.y >= 1.09f && glass.y <= 1.295f;
            }
            if (normal.z < -.99f) return Mathf.Abs(p.x) < .52f && p.y >= 1.09f;
            if (Mathf.Abs(normal.x) < .99f) return false;
            return (p.z > -.44f && p.z < .33f - .82f * (p.y - 1.06f)) ||
                (p.z > -1.32f && p.z < -.55f);
        }

        // Scale the head or torso ellipsoid into a unit sphere and test the closest forward point.
        static bool Intersects(Vector3 offset, Vector3 ray, Vector3 radii)
        {
            Vector3 scale = new Vector3(1f / radii.x, 1f / radii.y, 1f / radii.z);
            Vector3 o = Vector3.Scale(offset, scale);
            Vector3 d = Vector3.Scale(ray, scale);
            float t = -Vector3.Dot(o, d) / d.sqrMagnitude;
            return t > 0 && (o + d * t).sqrMagnitude <= 1f;
        }
    }
}
