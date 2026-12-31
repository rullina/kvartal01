using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.Game.Predators
{
    public sealed class PredatorMotor
    {
        // Player and hitbox layers are excluded. Include untagged scenery like the bite adapter.
        static readonly int Ground = 1 | CollisionLayers.ToUnityMask(LayerMasks.WorldOnly);
        static readonly int Cover = 1 | CollisionLayers.ToUnityMask(LayerMasks.WorldAndVehicle);
        const QueryTriggerInteraction Ignore = QueryTriggerInteraction.Ignore;
        readonly Transform root, player;
        readonly Vector3 half, offset;
        readonly Collider[] nearby = new Collider[64];
        readonly QuadrupedSolver.Obstacle[] scenery = new QuadrupedSolver.Obstacle[32];
        readonly float separation;
        int side;
        float retry;

        public PredatorMotor(Transform root, Transform playerFeet, bool wolf)
        {
            this.root = root;
            player = playerFeet;
            separation = wolf ? 1f : .9f;
            half = wolf ? new Vector3(.49f, .4f, .49f) : new Vector3(.42f, .34f, .42f);
            offset = Vector3.up * (.16f + half.y);
        }

        public void Reset()
        {
            side = 0;
            retry = 0;
        }

        public bool Clear(Vector3 from, Vector3 to) =>
            !Physics.CheckSphere(from, .025f, Cover, Ignore) &&
            !Physics.CheckSphere(to, .025f, Cover, Ignore) &&
            !Physics.Linecast(from, to, Cover, Ignore);

        public bool TryGround(Vector3 candidate, out Vector3 feet)
        {
            return Floor(candidate, out feet) && !Occupied(feet);
        }

        static bool Floor(Vector3 candidate, out Vector3 feet)
        {
            feet = candidate;
            if (!Physics.Raycast(candidate + .22f * Vector3.up, Vector3.down,
                out var floor, .45f, Ground, Ignore) || floor.normal.y < .85f ||
                Mathf.Abs(floor.point.y - candidate.y) > .15f) return false;
            feet = floor.point;
            return true;
        }

        // Only static boxes are copied. Moving vehicles have their own contact event and must
        // not leave a stationary car collider in the private world after they drive away.
        internal bool SeedObstacles(QuadrupedSolver body)
        {
            Vector3 start = root.position;
            int n = Physics.OverlapBoxNonAlloc(start + Vector3.up, new Vector3(4, 1.25f, 4),
                nearby, Quaternion.identity, Ground, Ignore);
            int count = 0;
            for (int i = 0; i < n && count < scenery.Length; ++i)
            {
                if (!(nearby[i] is BoxCollider box) || box.attachedRigidbody ||
                    box.bounds.max.y <= start.y + .08f) continue;
                Transform t = box.transform;
                var size = Vector3.Scale(t.lossyScale, box.size) * .5f;
                size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
                if (size.x <= 0 || size.y <= 0 || size.z <= 0 || size.x > 100 ||
                    size.y > 100 || size.z > 100) continue;
                scenery[count++] = new QuadrupedSolver.Obstacle(t.TransformPoint(box.center), size, t.rotation);
            }
            System.Array.Clear(nearby, 0, n);
            return count == 0 || body.TrySetObstacles(scenery, count);
        }

        // Native worlds own dynamics and the contact plane. Map travel onto the school terrain.
        // An overlapping vehicle can push the body out, but blocks standing until it moves away.
        internal bool AdvanceImpact(Vector3 travel)
        {
            Vector3 start = root.position;
            travel.y = 0;
            float distance = travel.magnitude;
            if (distance > .00001f)
            {
                Vector3 dir = travel / distance;
                int mask = Occupied(start) ? Ground : Cover;
                if (Physics.BoxCast(start + offset, half, dir, out var hit, Quaternion.identity,
                    distance + .005f, mask, Ignore))
                    distance = Mathf.Max(0, hit.distance - .005f);
                Vector3 current = start;
                for (float d = 0; d < distance;)
                {
                    d = Mathf.Min(distance, d + .12f);
                    if (!Floor(start + dir * d, out var next) ||
                        Physics.CheckBox(next + offset, half, Quaternion.identity, mask, Ignore)) break;
                    current = next;
                }
                root.position = current;
            }
            Vector3 gap = player.position - root.position;
            gap.y = 0;
            return gap.sqrMagnitude >= separation * separation && TryGround(root.position, out _);
        }

        bool Occupied(Vector3 feet) =>
            Physics.CheckBox(feet + offset, half, Quaternion.identity, Cover, Ignore);

        public void Move(Vector3 goal, float speed, float dt, bool lunging)
        {
            if (!(dt > 0)) return;
            dt = Mathf.Min(dt, .1f);
            Vector3 start = root.position;
            Vector3 delta = goal - start;
            delta.y = 0;
            float range = delta.magnitude;
            if (range < .001f) return;
            Vector3 direction = delta / range;
            if (lunging || speed <= 0) Reset();
            if (!lunging) retry -= dt;
            if (speed > 0 && retry <= 0 && !Occupied(start))
            {
                float step = Mathf.Min(range, Mathf.Min(speed * dt, .9f));
                if (Advance(start, direction, step, out var next, out var normal))
                {
                    side = 0;
                    root.position = next;
                }
                else if (!lunging)
                {
                    if (Detour(start, direction, normal, step, out var heading, out next))
                    {
                        root.position = next;
                        direction = heading;
                    }
                    else
                    {
                        side = -side;
                        retry = .22f;
                    }
                }
            }
            root.rotation = Quaternion.RotateTowards(root.rotation,
                Quaternion.LookRotation(direction), 540f * dt);
        }

        // Keep the selected side while skirting a parked vehicle or the edge of the road.
        bool Detour(Vector3 start, Vector3 direct, Vector3 normal, float step,
            out Vector3 heading, out Vector3 next)
        {
            // Missing floor at the driveway lip has no wall normal.
            if (normal.sqrMagnitude < .01f)
                normal = Mathf.Abs(direct.z) > Mathf.Abs(direct.x)
                    ? -Mathf.Sign(direct.z) * Vector3.forward : -Mathf.Sign(direct.x) * Vector3.right;
            Vector3 tangent = Vector3.Cross(normal, Vector3.up).normalized;
            if (side == 0) side = Vector3.Dot(tangent, direct) < 0 ? -1 : 1;
            heading = side * tangent;
            if (Advance(start, heading, step, out next, out _)) return true;
            side = -side;
            heading = -heading;
            return Advance(start, heading, step, out next, out _);
        }

        bool Advance(Vector3 start, Vector3 heading, float distance, out Vector3 next, out Vector3 normal)
        {
            next = start;
            normal = default;
            Vector3 toward = player.position - start;
            toward.y = 0;
            float along = Vector3.Dot(toward, heading);
            float chord2 = separation * separation - (toward.sqrMagnitude - along * along);
            if (along > 0 && chord2 > 0) distance = Mathf.Min(distance, along - Mathf.Sqrt(chord2));
            if (distance <= .001f) return false;
            if (Physics.BoxCast(start + offset, half, heading, out var hit,
                Quaternion.identity, distance, Cover, Ignore))
            {
                normal = hit.normal;
                normal.y = 0;
                return false;
            }
            for (float d = .24f; d < distance; d += .24f)
                if (!TryGround(start + heading * d, out _)) return false;
            return TryGround(start + heading * distance, out next);
        }
    }
}
