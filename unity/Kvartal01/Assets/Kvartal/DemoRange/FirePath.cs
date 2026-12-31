using UnityEngine;

namespace Kvartal.DemoRange
{
    /// <summary>Scene-local, allocation-free visibility for spread, exposure and plume travel.</summary>
    public sealed class FirePath
    {
        readonly PhysicsScene physics;
        readonly Collider[] overlaps = new Collider[16];
        readonly RaycastHit[] hits = new RaycastHit[16];

        public FirePath(PhysicsScene physics) => this.physics = physics;

        public bool Clear(Vector3 start, Vector3 end, Transform source, Transform target)
        {
            // Raycasts can miss a solid containing the origin. A crowded query fails closed.
            int count = physics.OverlapSphere(start, .005f, overlaps,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count == overlaps.Length) return false;
            for (int i = 0; i < count; i++)
                if (Blocks(overlaps[i], source, target)) return false;

            var ray = end - start;
            if (ray.sqrMagnitude < .000001f) return true;
            count = physics.Raycast(start, ray.normalized, hits, ray.magnitude,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count == hits.Length) return false;
            for (int i = 0; i < count; i++)
                if (Blocks(hits[i].collider, source, target)) return false;
            return true;
        }

        // Prefer the drift path. If it crosses a wall, try straight up from the emitter.
        public bool RouteSmoke(Transform source, Vector3 origin, float lifetime,
            ref Vector3 position, ref Vector3 velocity)
        {
            if (Clear(origin, position, source, null) &&
                Clear(position, position + velocity * lifetime, source, null)) return true;
            position = origin;
            velocity = Vector3.up * velocity.y;
            return Clear(origin, origin + velocity * lifetime, source, null);
        }

        static bool Blocks(Collider collider, Transform source, Transform target)
        {
            var obstacle = collider.transform;
            return !(source && obstacle.IsChildOf(source)) && !(target && obstacle.IsChildOf(target));
        }
    }
}
