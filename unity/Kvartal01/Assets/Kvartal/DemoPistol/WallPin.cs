using System;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kvartal.DemoPistol
{
    internal sealed class WallPinProbe
    {
        const float WallGap = .24f;
        const float Exposed = .12f;
        static readonly int WallLayer = CollisionLayers.ToUnityLayer(CollisionLayers.World);
        static readonly int Mask = CollisionLayers.ToUnityMask(LayerMasks.Bullet);
        RaycastHit[] hits = new RaycastHit[16];

        internal WallPin TryCreate(ArrowWound wound, Collider host, Rigidbody body, Transform model,
            Vector3 entry, Vector3 direction, float length)
        {
            Physics.SyncTransforms();
            float reach = length - Exposed - WallPin.Bite;
            if (!FindWall(wound.Root, host, entry, direction, reach, out var hit)) return null;
            Action release = wound.HoldWallPin();
            if (release == null) return null;
            if (!body || body.isKinematic)
            {
                release();
                return null;
            }
            return new WallPin(hit, entry, direction, length, body, model, wound.Skin, release);
        }

        internal bool FindWall(Transform carrier, Collider host, Vector3 entry, Vector3 direction, float reach,
            out RaycastHit wall)
        {
            if (!Support(carrier, entry, direction, reach, out wall)) return false;
            var back = new Ray(wall.point - direction * .004f, -direction);
            return host.Raycast(back, out var exit, wall.distance - .015f) && exit.distance <= WallGap;
        }

#if KVARTAL_SCHOOL
        internal WallPin TryNative(ArrowWound wound, ISchoolContact contact, Transform model,
            Vector3 entry, Vector3 direction, float length)
        {
            Physics.SyncTransforms();
            float reach = length - Exposed - WallPin.Bite;
            // Measure the first support even when the exposed shaft would be too short.
            if (!Support(wound.Root, entry, direction, Mathf.Max(1.5f, reach), out var wall))
            {
                Debug.Log("KV-SUPPORT eligible=False reason=no-support");
                return null;
            }
            var back = new Ray(wall.point - direction * .004f, -direction);
            bool within = wall.distance <= reach;
            bool eligible = within && contact.ExitWithin(back, Mathf.Min(WallGap, wall.distance - .015f));
            Debug.Log(FormattableString.Invariant(
                $"KV-SUPPORT eligible={eligible} distance={wall.distance:F5} reach={reach:F5} within={within}"));
            if (!eligible) return null;
            var release = contact.Hold();
            return release == null ? null :
                new WallPin(wall, entry, direction, length, null, model, wound.Skin, release);
        }
#endif
        bool Support(Transform carrier, Vector3 entry, Vector3 direction, float reach, out RaycastHit wall)
        {
            wall = default;
            // Find the first solid beyond the struck body. Do not skip through another actor or a vehicle.
            int count;
            while ((count = Physics.RaycastNonAlloc(entry, direction, hits, reach, Mask,
                QueryTriggerInteraction.Ignore)) == hits.Length)
                Array.Resize(ref hits, hits.Length * 2);
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.collider.transform.IsChildOf(carrier) || hit.distance >= nearest) continue;
                nearest = hit.distance;
                wall = hit;
            }
            if (nearest <= .015f || !wall.collider || wall.collider.gameObject.layer != WallLayer || wall.rigidbody ||
                Mathf.Abs(wall.normal.y) > .42f || Vector3.Dot(-direction, wall.normal) < .55f)
                return false;
            var surface = new UnityBulletCollider(wall.collider);
            if (surface.IsVehicle || !(surface.SurfaceMeta is null or SurfaceKinds.Stone or SurfaceKinds.Concrete or
                SurfaceKinds.Brick or SurfaceKinds.Wall or SurfaceKinds.Wood))
                return false;

            return true;
        }
    }

    internal sealed class WallPin
    {
        internal const float Bite = .022f;
        const float Lifetime = 12f;
        readonly Collider wall;
        readonly Transform model;
        readonly Func<Vector3?> skin;
        readonly Vector3 point, wallPosition, wallScale, anchor;
        readonly Quaternion wallRotation;
        readonly float length;
        readonly Rigidbody body;
        ConfigurableJoint joint;
        Action release;
        Vector3 aim;
        float age;
        readonly bool external;
        bool Attached => release != null && (external || (joint && body && !body.isKinematic));

        bool WallExists => wall && wall.enabled && wall.gameObject.activeInHierarchy &&
            (wall.transform.position - wallPosition).sqrMagnitude < 1e-6f &&
            Quaternion.Angle(wallRotation, wall.transform.rotation) < .1f &&
            (wall.transform.lossyScale - wallScale).sqrMagnitude < 1e-6f;
        internal Vector3 Pickup => point - aim * (length - Bite + .008f);

        internal WallPin(RaycastHit hit, Vector3 entry, Vector3 direction, float length, Rigidbody body,
            Transform model, Func<Vector3?> skin, Action release)
        {
            wall = hit.collider;
            point = hit.point;
            wallPosition = wall.transform.position;
            wallRotation = wall.transform.rotation;
            wallScale = wall.transform.lossyScale;
            this.skin = skin;
            this.body = body;
            this.model = model;
            this.release = release;
            this.length = length;
            aim = direction;
#if KVARTAL_SCHOOL
            external = ReferenceEquals(body, null);
            if (external)
            {
                // The SDK owns the constraint. Never create a Unity body for the native pose.
                Present();
                return;
            }
#else
            external = false;
#endif
            anchor = body.transform.InverseTransformPoint(entry);
            joint = body.gameObject.AddComponent<ConfigurableJoint>();
            joint.autoConfigureConnectedAnchor = false;
            joint.anchor = anchor;
            // A rigid shaft is represented by its contact at the wall and the fixed entry
            // point on the struck segment. Let the segment and its other joints rotate.
            joint.connectedAnchor = entry;
            joint.xMotion = joint.yMotion = joint.zMotion = ConfigurableJointMotion.Locked;
            joint.angularXMotion = joint.angularYMotion = joint.angularZMotion = ConfigurableJointMotion.Free;
            joint.breakForce = 2400f;
            body.WakeUp();
            Present();
        }

        internal void Advance(float dt)
        {
            age += dt;
            #if KVARTAL_ONE_MAP
            // The support and body own the hold until the shaft is retrieved or the joint breaks.
            if (!WallExists || !Attached) Release();
#else
            if (age >= Lifetime || !WallExists || !Attached) Release();
#endif
        }

        internal bool Pose()
        {
            if (!WallExists || !Attached) return false;
            var current = skin();
            if (external && !current.HasValue) return false;
            Vector3 entry = current ?? body.transform.TransformPoint(anchor);
            Vector3 delta = point - entry;
            if (delta.sqrMagnitude > .0025f && delta.sqrMagnitude < (length - .06f) * (length - .06f) &&
                Vector3.Dot(delta.normalized, aim) > .5f)
                aim = delta.normalized;
            Present();
            return true;
        }

        void Present() => model.SetPositionAndRotation(point + aim * Bite, Quaternion.LookRotation(aim));

        internal void Release()
        {
            if (joint)
            {
                joint.xMotion = joint.yMotion = joint.zMotion = ConfigurableJointMotion.Free;
                if (Application.isPlaying) Object.Destroy(joint);
                else Object.DestroyImmediate(joint);
            }
            joint = null;
            var unlock = release;
            release = null;
            unlock?.Invoke();
        }
    }
}
