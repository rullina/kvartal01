using System;
using System.Collections.Generic;
using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.DemoPistol
{
    public sealed class ArrowWound
    {
        internal readonly Transform Root;
        internal readonly Func<bool> SameLife;
        internal readonly Func<Vector3?> Skin;
        internal readonly Func<Action> HoldWallPin;

        public ArrowWound(Transform root, Func<bool> sameLife, Func<Vector3?> skin, Func<Action> holdWallPin = null)
        {
            Root = root;
            SameLife = sameLife;
            Skin = skin;
            HoldWallPin = holdWallPin;
        }
    }

    // Query the exposed wood and the wider vanes. No collider, joint or impulse on the carrier.
    internal sealed class ArrowClearance
    {
        Collider[] hits = new Collider[24];
        Collider blocker;
        Vector3 near, far;

        // A moving wall can overlap the previous pose. Start the search on the near side.
        public Vector3 AwayFromContact(Vector3 direction)
        {
            if (!(blocker is BoxCollider || blocker is SphereCollider || blocker is CapsuleCollider ||
                blocker is MeshCollider mesh && mesh.convex))
                return Vector3.zero;
            Vector3 a = near - blocker.ClosestPoint(near);
            Vector3 b = far - blocker.ClosestPoint(far);
            float span = Mathf.Clamp(Vector3.Dot(blocker.bounds.center - near, direction), 0, (far - near).magnitude);
            var axis = near + direction * span;
            Vector3 offset = axis - blocker.ClosestPoint(axis);
            if (a.sqrMagnitude < offset.sqrMagnitude && a.sqrMagnitude > 1e-9f) offset = a;
            if (b.sqrMagnitude < offset.sqrMagnitude && b.sqrMagnitude > 1e-9f) offset = b;
            return offset;
        }

        bool Free(Vector3 a, Vector3 b, float radius, Transform carrier)
        {
            int count;
            while ((count = Physics.OverlapCapsuleNonAlloc(a, b, radius, hits, Physics.AllLayers,
                QueryTriggerInteraction.Ignore)) == hits.Length)
                Array.Resize(ref hits, hits.Length * 2);
            for (int i = 0; i < count; ++i)
            {
                if (carrier && hits[i].transform.IsChildOf(carrier)) continue;
                blocker = hits[i];
                near = a;
                far = b;
                return false;
            }
            return true;
        }

        public bool Fits(Vector3 point, Vector3 back, Transform carrier, float tail, float featherRadius, bool loose = false)
        {
            // LocalArrow mesh radii are at most 5.52 mm and 27.37 mm respectively.
            Vector3 start = loose ? point - back * LodgedArrow.Depth : point;
            return Free(start, point + back * (tail - .145f), tail < .5f ? .011f : .009f, carrier) &&
                Free(point + back * (tail - .155f), point + back * tail, featherRadius, carrier);
        }
    }

    internal sealed class LodgedArrow
    {
        internal const float Depth = .035f;
        readonly float tail, featherRadius;
        readonly Rigidbody segment;
        Vector3 pressure;
        const float Step = .012f;
        readonly ArrowWound wound;
        readonly Transform anchor, model;
        readonly Vector3 localPoint, localNormal;
        readonly Quaternion localRotation;
        Vector3 point, back, lastRest;
        bool placed, loose;
        WallPin pin;
        float speed;

        // Lethal hits disable animal hitboxes while their bones keep animating.
        public bool Valid => loose || (anchor && anchor.gameObject.activeInHierarchy &&
            wound.Root && wound.Root.gameObject.activeInHierarchy && wound.SameLife());
        public Vec3 Pickup => UnityAxes.ToCore(pin != null ? pin.Pickup : loose ? point + back * (tail * .5f) :
            anchor.TransformPoint(localPoint) + anchor.TransformDirection(localNormal) * .015f);

        public LodgedArrow(ArrowWound wound, Transform anchor, Transform model,
            Vector3 localPoint, Vector3 localNormal, Quaternion localRotation, bool bolt, bool localBolt)
        {
            tail = (bolt ? .49f : .77f) - Depth;
            // The baked HQ bolt measures 8.84 mm at the vanes. The procedural bolt uses 19 mm.
            featherRadius = !bolt ? .029f : localBolt ? .011f : .021f;
            segment = anchor.GetComponentInParent<Rigidbody>();
            this.wound = wound;
            this.anchor = anchor;
            this.model = model;
            this.localPoint = localPoint;
            this.localNormal = localNormal;
            this.localRotation = localRotation;
        }

        public void TryPin(WallPinProbe probe, Collider host, Vector3 entry, Vector3 direction)
        {
            if (wound.HoldWallPin == null || !segment || !Valid) return;
            pin = probe.TryCreate(wound, host, segment, model, entry, direction, tail + Depth);
        }

#if KVARTAL_SCHOOL
        public void TryNativePin(WallPinProbe probe, ISchoolContact contact, Vector3 entry, Vector3 direction)
        {
            if (Valid) pin = probe.TryNative(wound, contact, model, entry, direction, tail + Depth);
        }
#endif
        public void AdvancePin(float dt) => pin?.Advance(dt);

        public void Dispose() => pin?.Release();

        // Apply only the compression opposing the wound's motion, once per segment per
        // physics tick. Never drive an animated actor, add rebound or wake a resting body.
        public void Resist(HashSet<Rigidbody> resisted, Action<Rigidbody, Vector3> notify)
        {
            var normal = pressure;
            pressure = Vector3.zero;
            if (normal == Vector3.zero || !segment || segment.isKinematic || segment.IsSleeping()) return;
            Vector3 center = segment.worldCenterOfMass;
            Vector3 at = center + Vector3.ClampMagnitude(point - center, .09f);
            float closing = -Vector3.Dot(segment.GetPointVelocity(at), normal);
            if (closing < .05f || !resisted.Add(segment)) return;
            float impulse = Mathf.Min(.65f, segment.mass * Mathf.Min(.16f, closing * .25f));
            segment.AddForceAtPosition(normal * impulse, at, ForceMode.Impulse);
            notify?.Invoke(segment, normal * impulse);
        }

        public void Pose(ArrowClearance space, float dt)
        {
            if (pin != null)
            {
                if (pin.Pose()) return;
                pin.Release();
                pin = null;
                back = -model.forward;
                point = model.position + back * Depth;
                loose = true;
            }
            if (loose) { Drop(space, dt); return; }
            Vector3 next = wound.Skin() ?? anchor.TransformPoint(localPoint);
            var rotation = anchor.rotation * localRotation;
            Vector3 rest = rotation * Vector3.back;
            Vector3 outward = anchor.TransformDirection(localNormal);
            if (!placed)
            {
                back = lastRest = rest;
                point = next;
            }

            // Sample translation and rotation together. A thin post can lie between two clear poses.
            float angle = Vector3.Angle(lastRest, rest) * Mathf.Deg2Rad;
            float relax = Mathf.Min(Vector3.Angle(back, lastRest) * Mathf.Deg2Rad, Mathf.Max(0, dt) * 4f);
            float travel = Vector3.Distance(point, next) + tail * (angle + relax);
            // An abrupt relocation beyond a half-turn is not continuous body motion.
            if (travel > 2.35f)
            {
                loose = true;
                Drop(space, dt);
                return;
            }
            int count = Mathf.Max(1, Mathf.CeilToInt(travel / Step));
            Vector3 start = point;
            for (int i = 1; i <= count; ++i)
            {
                float t = (float)i / count;
                var at = Vector3.Lerp(start, next, t);
                var desired = Vector3.Slerp(lastRest, rest, t);
                var normal = Quaternion.FromToRotation(rest, desired) * outward;
                // Return gently after clearing a wall. Never damp the wound position.
                float turn = (angle + relax) / count;
                var goal = Vector3.RotateTowards(back, desired, turn, 0);
                if (!Pivot(space, at, desired, goal, normal, out var resolved))
                {
                    loose = true;
                    Drop(space, dt);
                    return;
                }
                point = at;
                back = resolved;
                placed = true;
            }
            lastRest = rest;
            model.SetPositionAndRotation(point - back * Depth, Quaternion.FromToRotation(rest, back) * rotation);
        }

        bool Pivot(ArrowClearance space, Vector3 at, Vector3 rest, Vector3 goal, Vector3 normal,
            out Vector3 result)
        {
            // Keep the point inside the entry side, within 75 degrees of the original shaft.
            bool Allowed(Vector3 v) => Vector3.Dot(v, normal) > .025f && Vector3.Dot(v, rest) >= .2588f;
            bool Clear(Vector3 v) => Allowed(v) && space.Fits(at, v, wound.Root, tail, featherRadius);
            result = goal;
            if (Clear(goal)) return true;
            if (Allowed(goal)) pressure = space.AwayFromContact(goal).normalized;
            if (placed && Vector3.Dot(back, rest) < .24f) return false;
            if (placed && Clear(back))
            {
                result = back;
                if (Vector3.Dot(goal, back) > .999999f) return true;
            }
            else
            {
                // Prefer continuing the previous slide. Search near the last contact first.
                var axis = placed ? back : rest;
                var tangent = Allowed(axis) ? Vector3.ProjectOnPlane(space.AwayFromContact(axis), axis)
                    : Vector3.zero;
                bool hasSide = tangent.sqrMagnitude >= .00001f;
                if (!hasSide)
                    tangent = Vector3.ProjectOnPlane(placed ? back - rest : normal, axis);
                if (tangent.sqrMagnitude < .00001f)
                    tangent = Vector3.Cross(axis, Mathf.Abs(axis.y) < .9f ? Vector3.up : Vector3.right);
                tangent.Normalize();
                bool found = false;
                for (float angle = 3; angle <= 75 && !found; angle += angle < 12 ? 3 : 9)
                {
                    var radial = Quaternion.AngleAxis(angle, Vector3.Cross(axis, tangent)) * axis;
                    // Search symmetrically about the separating direction. Do not escape by
                    // crossing a thin face or sliding around its far edge during one frame.
                    for (int j = 0; j < (hasSide ? 5 : 12); ++j)
                    {
                        int sector = j % 2 == 0 ? j / 2 : -(j + 1) / 2;
                        var candidate = Quaternion.AngleAxis(sector * 30, axis) * radial;
                        if (!Clear(candidate)) continue;
                        result = candidate;
                        found = true;
                        break;
                    }
                }
                if (!found) return false;
            }
            // Refine the boundary so contact does not jump between discrete angles.
            for (int i = 0; i < 6; ++i)
            {
                var mid = Vector3.Slerp(result, goal, .5f);
                if (Clear(mid)) result = mid;
                else goal = mid;
            }
            return true;
        }

        // If the wound is pinned, release at the last safe pose. Keep the original pickup and lifetime.
        void Drop(ArrowClearance space, float dt)
        {
            bool Clear(Vector3 p, Vector3 v) => space.Fits(p, v, wound.Root, tail, featherRadius, true);
            if (!Clear(point, back))
            {
                // Withdraw the tip before dropping if it alone would touch the obstruction.
                point += back * Depth;
                if (!Clear(point, back))
                {
                    // A moving solid can overtake even the last safe pose. Slide the released
                    // shaft out on the near side, keeping it available for the usual pickup.
                    var away = space.AwayFromContact(back).normalized;
                    if (away == Vector3.zero) away = -back;
                    for (int i = 1; i <= 64; i++)
                    {
                        var candidate = point + away * (Step * i);
                        if (!Clear(candidate, back)) continue;
                        point = candidate;
                        break;
                    }
                }
            }
            dt = Mathf.Clamp(dt, 0, .1f);
            speed = Mathf.Min(10, speed + 9.81f * dt);
            float distance = speed * dt;
            while (distance > 0)
            {
                float step = Mathf.Min(Step, distance);
                var next = point + Vector3.down * step;
                if (!Clear(next, back))
                {
                    speed = 0;
                    // Settle around the lower end when it reaches the floor.
                    var flat = Vector3.ProjectOnPlane(back, Vector3.up);
                    if (flat.sqrMagnitude < .0001f) flat = Vector3.right;
                    float end = back.y < 0 ? tail : -Depth;
                    var tilted = Vector3.RotateTowards(back, flat.normalized, 4 * dt, 0);
                    var pivot = point + (back - tilted) * end;
                    if (Clear(pivot, tilted)) { point = pivot; back = tilted; }
                    break;
                }
                point = next;
                distance -= step;
            }
            model.SetPositionAndRotation(point - back * Depth, Quaternion.LookRotation(-back));
        }
    }
}
