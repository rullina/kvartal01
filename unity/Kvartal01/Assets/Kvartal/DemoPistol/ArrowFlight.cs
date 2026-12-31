using System;
using System.Collections.Generic;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using UnityEngine;

namespace Kvartal.DemoPistol
{
#if KVARTAL_SCHOOL
    public interface ISchoolContact : IBulletCollider
    {
        Transform Anchor { get; }
        Transform Root { get; }
        bool ExitWithin(Ray reverse, float distance);
        Action Hold();
    }
#endif

    // Owned and stepped by D1Session. No second physics clock or projectile colliders.
    public sealed class ArrowFlight
    {
        const int Limit = 24;
        readonly BulletSimulator simulation;
        readonly Func<bool, bool> recover;
        readonly List<Shaft> shafts = new List<Shaft>(Limit);
        readonly ArrowArt art = new ArrowArt();
        public Func<Collider, Vector3, ArrowWound> BindWound { get; set; }
        readonly ArrowClearance clearance = new ArrowClearance();
        readonly WallPinProbe pinProbe = new WallPinProbe();
        readonly HashSet<Rigidbody> resisted = new HashSet<Rigidbody>();
        public event Action<Rigidbody, Vector3> Resistance;
        public int ActiveCount => shafts.Count;

        sealed class Shaft
        {
            public ArrowPath Path;
            public Transform Model;
            public Collider Host;
            public Vector3 LocalPoint, LocalNormal;
            public Quaternion LocalRotation;

            public LodgedArrow Body;
            public bool Valid => Model && (Body != null ? Body.Valid :
                Host && Host.enabled && Host.gameObject.activeInHierarchy);

            public void Attach(Func<Collider, Vector3, ArrowWound> bind, bool localBolt, WallPinProbe probe)
            {
                var hit = Path.Contact;
#if KVARTAL_SCHOOL
                if (hit.Collider is ISchoolContact part)
                {
                    var bone = part.Anchor;
                    var entry = UnityAxes.ToUnity(hit.Position);
                    var offset = bone.InverseTransformPoint(entry);
                    var attachment = new ArrowWound(part.Root, () => bone,
                        () => bone.TransformPoint(offset), part.Hold);
                    Body = new LodgedArrow(attachment, bone, Model, offset,
                        bone.InverseTransformDirection(UnityAxes.ToUnity(hit.Normal)),
                        Quaternion.Inverse(bone.rotation) * Model.rotation, Path.Bolt, localBolt);
                    Body.TryNativePin(probe, part, entry, Model.forward);
                    return;
                }
#endif
                Host = (hit.Collider as UnityBulletCollider)?.Collider;
                if (!Host) return;
                var anchor = Host.transform;
                LocalPoint = anchor.InverseTransformPoint(UnityAxes.ToUnity(hit.Position));
                LocalNormal = anchor.InverseTransformDirection(UnityAxes.ToUnity(hit.Normal));
                LocalRotation = Quaternion.Inverse(anchor.rotation) * Model.rotation;
                var wound = bind?.Invoke(Host, UnityAxes.ToUnity(hit.Position));
                if (wound == null) return;
                Body = new LodgedArrow(wound, anchor, Model, LocalPoint, LocalNormal, LocalRotation, Path.Bolt, localBolt);
                Body.TryPin(probe, Host, UnityAxes.ToUnity(hit.Position), Model.forward);
            }

            // Reconstruct the pose without inheriting a wall or vehicle's non-uniform scale.
            public Vec3 Follow()
            {
                var anchor = Host.transform;
                var point = anchor.TransformPoint(LocalPoint);
                var rotation = anchor.rotation * LocalRotation;
                Model.SetPositionAndRotation(point + rotation * Vector3.forward * .035f, rotation);
                return UnityAxes.ToCore(point + anchor.TransformDirection(LocalNormal) * .015f);
            }
        }

        public ArrowFlight(BulletSimulator simulation, Func<bool, bool> recover)
        {
            this.simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
            this.recover = recover ?? throw new ArgumentNullException(nameof(recover));
        }

        public bool Launch(bool bolt, float draw01, Vector3 origin, Vector3 forward)
        {
            var path = ArrowPath.Create(bolt, draw01, UnityAxes.ToCore(origin), UnityAxes.ToCore(forward));
            if (path == null) return false;
            if (shafts.Count == Limit)
            {
                int oldest = shafts.FindIndex(s => s.Path.Stuck);
                if (oldest < 0) return false;
                Remove(oldest);
            }
            shafts.Add(new Shaft { Path = path, Model = art.Create(bolt, origin, forward) });
            return true;
        }

        public void Step(float dt, IBulletWorld world)
        {
            if (!(dt > 0) || !float.IsFinite(dt)) return;
            resisted.Clear();
            for (int i = shafts.Count - 1; i >= 0; i--)
            {
                var shaft = shafts[i];
                if (!shaft.Model) { Remove(i); continue; }
                var path = shaft.Path;
                bool wasStuck = path.Stuck;
                if (!wasStuck)
                {
                    path.Advance(dt, world, simulation);
                    if (i >= shafts.Count || shafts[i] != shaft) return; // Reset during impact.
                    if (path.Expired) { Remove(i); continue; }
                    var direction = UnityAxes.ToUnity(path.Velocity);
                    if (direction.sqrMagnitude > 1e-8f) shaft.Model.rotation = Quaternion.LookRotation(direction);
                    shaft.Model.position = UnityAxes.ToUnity(path.Tip);
                    if (!path.Stuck) continue;
                    shaft.Attach(BindWound, art.HasLocalBolt, pinProbe);
                }
                if (!shaft.Valid)
                {
                    Remove(i);
                    continue;
                }
                // Body poses run after animation. Only the fixed clock ages and recovers arrows.
                shaft.Body?.AdvancePin(dt);
                Vec3 exposed = shaft.Body != null ? shaft.Body.Pickup : shaft.Follow();
                if (wasStuck) path.TryRecover(dt, exposed, world, recover);
                if (path.Expired) Remove(i);
                else shaft.Body?.Resist(resisted, Resistance);
            }
        }

        public void PoseBodies(float dt)
        {
            bool synced = false;
            for (int i = shafts.Count - 1; i >= 0; --i)
            {
                var shaft = shafts[i];
                if (shaft.Body == null) continue;
                if (!shaft.Valid) { Remove(i); continue; }
                if (!synced) { Physics.SyncTransforms(); synced = true; }
                shaft.Body.Pose(clearance, dt);
            }
        }

        void Remove(int index)
        {
            var model = shafts[index].Model;
            shafts[index].Body?.Dispose();
            shafts.RemoveAt(index);
            if (!model) return;
            model.gameObject.SetActive(false);
            ArrowArt.Release(model.gameObject);
        }

#if KVARTAL_SCHOOL
        internal void ClearNativeContacts(Transform root = null)
        {
            // Dispose holds before closing the backend. Leave campaign and scenery shafts alone.
            for (int i = shafts.Count - 1; i >= 0; --i)
                if (shafts[i].Path.Stuck && shafts[i].Path.Contact.Collider is ISchoolContact contact &&
                    (root == null || !contact.Root || contact.Root == root)) Remove(i);
        }
#endif

        public void Clear()
        {
            while (shafts.Count > 0) Remove(shafts.Count - 1);
            art.Clear();
        }
    }
}
