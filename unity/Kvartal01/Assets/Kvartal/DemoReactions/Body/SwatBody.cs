using System;
using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.DemoReactions
{
    // One flat physical rig, as in #126. Only this adapter writes to the bones after Pose.
    public sealed class SwatBody : IDisposable
    {
        const int Pelvis = 0, Spine = 1, Chest = 2, Head = 3, Hip = 8, Foot = 12;
        const float LieTime = 2.4f, SettleLimit = 5, RiseTime = 1.15f;
        readonly SwatSegment[] targets = new SwatSegment[14];
        readonly Rigidbody[] parts = new Rigidbody[14];
        readonly Transform[] bones = new Transform[14];
        readonly Quaternion[] alignment = new Quaternion[14];
        readonly Pose[] previous = new Pose[14];
        readonly Vector3[] velocity = new Vector3[14], spin = new Vector3[14];
        readonly Vector3[] recoil = new Vector3[14], kick = new Vector3[14];
        readonly Transform[] limbs;
        readonly Pose[] saved;
        readonly Transform root;
        Vector3 feetAtRest;
        readonly Func<BulletHitInfo, bool> onContact;
        readonly SkinContacts marks;
        readonly Footing footing = new Footing();
        readonly int world;
        float elapsed, flinchTime;
        bool dead, disposed;

        public bool Down { get; private set; }
        public bool Rising { get; private set; }
        // The isolated I-13 candidate owns the active rigidbodies. The actor still
        // decides damage, collapse, rising and fire through the usual game path.
        public bool ExternalMotion { get; set; }
        public bool NeedsPose => !Down;
        /// <summary>1 is steady on both feet, 0 has lost them.</summary>
        public float Balance => 1 - (float)footing.Load;
        /// <summary>A plated torso shrugs off single rounds. Civilians wear none.</summary>
        public bool Armored { get; set; } = true;
        /// <summary>Fighting to stay up: no aimed fire, steps with the push.</summary>
        public bool Staggered => !Down && !Rising && footing.Stumbling;
        /// <summary>Any visible hit reaction, including a light flinch.</summary>
        public bool Reacting => Staggered || flinchTime > 0;
        /// <summary>Recovery step speed along the facing, negative when pushed backwards.</summary>
        public float StepSpeed
        {
            get
            {
                if (!Staggered) return 0;
                var drift = UnityAxes.ToUnity(footing.Drift);
                return Vector3.Dot(drift, root.forward) < 0 ? -drift.magnitude : drift.magnitude;
            }
        }
        public float SwayPitch => (float)footing.SwayPitch;
        /// <summary>Bend a shot direction by the current unsteadiness.</summary>
        public Vector3 Sway(Vector3 direction) =>
            Quaternion.AngleAxis((float)footing.SwayYaw, Vector3.up) *
            Quaternion.AngleAxis(-SwayPitch, Vector3.Cross(Vector3.up, direction).normalized) * direction;
        public float RiseCrouch => Rising ? Mathf.Sin(Mathf.PI * Mathf.Clamp01(elapsed / RiseTime)) : 0;
        public int HitCount { get; private set; }
        public int SegmentCount => parts.Length;
        public int DynamicCount
        {
            get
            {
                int count = 0;
                foreach (var rb in parts) if (!rb.isKinematic) ++count;
                return count;
            }
        }
        public int MarkCount => marks.Count;
        public int GroundCount => marks.GroundCount;
        public Vector3 LastMark => marks.LastMark;
        public float LastProjectionError => marks.Error;
        public string LastSurface => marks.Surface;
        public Vector3 MarkPoint(int i) => marks.Point(i);
        public float MarkDrift(int i) => marks.Drift(i);
        public Vector3 GroundPoint(int i) => marks.GroundPoint(i);

        // Serialized by JsonUtility from Actors/Bodies/rocketbox-joint-map.json.
#pragma warning disable CS0649
        [Serializable] sealed class Map { public Bone[] bones; public Profile[] profiles; }
        [Serializable] sealed class Bone { public string bone, connectedBone, endBone, profile; public float massKg; }
        [Serializable] sealed class Profile
        {
            public string name, godotType;
            public float lowAngularXLimitDeg, highAngularXLimitDeg, angularYLimitDeg, angularZLimitDeg;
        }
#pragma warning restore CS0649

        public SwatBody(Transform root, SwatRig rig, TextAsset jointMap,
            Func<BulletHitInfo, bool> onContact, int worldMask)
        {
            this.root = root;
            this.onContact = onContact;
            world = worldMask & ~(1 << root.gameObject.layer);
            var map = JsonUtility.FromJson<Map>(jointMap.text);
            if (map.bones.Length != parts.Length) throw new ArgumentException("Expected 14 body segments");
            rig.BindPose();
            for (int i = 0; i < parts.Length; ++i)
            {
                var spec = map.bones[i];
                var bone = bones[i] = rig.Bone(spec.bone);
                var go = new GameObject("D2 " + spec.bone) { layer = root.gameObject.layer };
                go.transform.SetParent(root, false);
                Vector3 delta = string.IsNullOrEmpty(spec.endBone) ? Vector3.zero
                    : rig.Bone(spec.endBone).position - bone.position;
                var dir = delta.sqrMagnitude > .00001f ? delta.normalized : root.up;
                // Local Y follows the limb. Foot boxes stay parallel to the sole in the rest pose.
                var rot = i >= Foot ? Quaternion.LookRotation(Vector3.ProjectOnPlane(dir, root.up), root.up)
                    : Quaternion.LookRotation(Vector3.ProjectOnPlane(root.forward, dir), dir);
                alignment[i] = Quaternion.Inverse(bone.rotation) * rot;
                go.transform.SetPositionAndRotation(bone.position, rot);
                var target = targets[i] = go.AddComponent<SwatSegment>();
                target.Owner = this;
                target.Index = i;
                target.Zone = i < Head ? "torso" : i == Head ? "head" : i < Hip ? "arm" : "leg";
                var shape = Shape(go, i, delta.magnitude);
                var rb = parts[i] = go.AddComponent<Rigidbody>();
                rb.mass = spec.massKg;
                rb.isKinematic = true;
                // Include world contacts even on a ray-only hitbox layer. An explicit exclusion
                // survives disable/enable, which can discard per-collider IgnoreCollision pairs.
                int self = 1 << go.layer;
                rb.includeLayers = worldMask & ~self;
                rb.excludeLayers = self;
                rb.solverIterations = 18;
                rb.solverVelocityIterations = 6;
                rb.maxAngularVelocity = 10;
                rb.maxDepenetrationVelocity = 2;
                rb.linearDamping = .18f;
                rb.angularDamping = 2;
                for (int j = 0; j < i; ++j) Physics.IgnoreCollision(shape, targets[j].GetComponent<Collider>());
                if (i == Pelvis) continue;
                int parent = Array.FindIndex(map.bones, b => b.bone == spec.connectedBone);
                if (parent < 0 || parent >= i) throw new ArgumentException("Joint order: " + spec.bone);
                Join(rb, parts[parent], Array.Find(map.profiles, p => p.name == spec.profile));
            }
            limbs = bones[Pelvis].GetComponentsInChildren<Transform>(true);
            saved = new Pose[limbs.Length];
            marks = new SkinContacts(rig.Skins, rig.Profile, worldMask & ~(1 << root.gameObject.layer));
            rig.ResetPose();
            Reset();
        }

        static Collider Shape(GameObject go, int i, float length)
        {
            // actor.gd RAG sizes, padded headgear and soles for ground contact.
            if (i == Head)
            {
                var head = go.AddComponent<SphereCollider>();
                head.radius = .132f;
                head.center = new Vector3(0, .098f, .022f);
                return head;
            }
            if (i < Head || i >= Foot)
            {
                var box = go.AddComponent<BoxCollider>();
                box.center = i >= Foot ? new Vector3(0, -.048f, .058f)
                    : Vector3.up * (i == Pelvis ? -.02f : .5f * length);
                box.size = i >= Foot ? new Vector3(.116f, .105f, .247f) : i == Pelvis
                    ? new Vector3(.32f, .2f, .22f) : new Vector3(i == Chest ? .36f : .30f, length + .04f, .235f);
                return box;
            }
            var capsule = go.AddComponent<CapsuleCollider>();
            if (i == 6 || i == 7) length += .09f;
            capsule.radius = i < 6 ? .055f : i < Hip ? .047f : i < 10 ? .085f : .062f;
            capsule.height = length + .6f * capsule.radius;
            capsule.center = Vector3.up * (.5f * length);
            return capsule;
        }

        static void Join(Rigidbody child, Rigidbody parent, Profile profile)
        {
            var joint = child.gameObject.AddComponent<ConfigurableJoint>();
            bool hinge = profile.godotType == "hinge";
            joint.connectedBody = parent;
            joint.autoConfigureConnectedAnchor = false;
            joint.connectedAnchor = parent.transform.InverseTransformPoint(child.transform.position);
            joint.axis = hinge ? Vector3.right : Vector3.up;
            joint.secondaryAxis = hinge ? Vector3.up : Vector3.forward;
            joint.xMotion = joint.yMotion = joint.zMotion = ConfigurableJointMotion.Locked;
            joint.angularXMotion = ConfigurableJointMotion.Limited;
            joint.angularYMotion = joint.angularZMotion = hinge
                ? ConfigurableJointMotion.Locked : ConfigurableJointMotion.Limited;
            joint.lowAngularXLimit = new SoftJointLimit { limit = profile.lowAngularXLimitDeg };
            joint.highAngularXLimit = new SoftJointLimit { limit = profile.highAngularXLimitDeg };
            if (!hinge)
            {
                joint.angularYLimit = new SoftJointLimit { limit = profile.angularYLimitDeg };
                joint.angularZLimit = new SoftJointLimit { limit = profile.angularZLimitDeg };
            }
            joint.projectionMode = JointProjectionMode.PositionAndRotation;
            joint.projectionDistance = .023f;
            joint.projectionAngle = 9;
        }

        internal void Contact(int index, BulletHitInfo info)
        {
            var at = UnityAxes.ToUnity(info.Position);
            var dir = UnityAxes.ToUnity(info.Velocity).normalized;
            var normal = UnityAxes.ToUnity(info.Normal).normalized;
            if (dir.sqrMagnitude < .01f) dir = normal.sqrMagnitude > .01f ? -normal : -root.forward;
            marks.Apply(at, dir, normal.sqrMagnitude > .01f ? normal : -dir);
            HitCount++;
            info.IsTarget = !dead;
            info.Killed = onContact != null && onContact(info);
            dead |= info.Killed;
            var reaction = dead || Down || Rising ? HitReaction.Fall
                : footing.Hit(info.Zone, info.Damage, Armored, UnityAxes.ToCore(dir));
            if (reaction == HitReaction.Fall)
            {
                if (!Down) Fall(dir);
                elapsed = 0;
                // A local impulse, capped by the affected mass, avoids launching wrists or ankles.
                var rb = parts[index];
                rb.AddForceAtPosition(dir * Mathf.Min(12, rb.mass * 1.9f), at, ForceMode.Impulse);
                return;
            }
            // pose_fx.gd spring, plus signed yaw for off-centre hits.
            var axis = Vector3.Cross(Vector3.up, dir);
            if (axis.sqrMagnitude < .01f) axis = root.right;
            float side = Mathf.Clamp(Vector3.Dot(at - bones[Chest].position, root.right) * 5, -1, 1);
            kick[Spine] += axis * 1.25f;
            kick[Chest] += axis * 2.6f + Vector3.up * (side * 2.5f);
            kick[index] += axis * (index >= Hip ? 1.6f : 3.5f);
            flinchTime = .35f;
        }

        public void Collapse()
        {
            dead = true;
            elapsed = 0;
            if (!Down) Fall(-root.forward);
        }

        void Fall(Vector3 direction)
        {
            Down = true;
            Rising = false;
            footing.Lose();
            ClearSprings();
            Physics.SyncTransforms();
            if (!ExternalMotion)
            {
                for (int i = 0; i < parts.Length; ++i)
                {
                    var rb = parts[i];
                    rb.isKinematic = false;
                    rb.linearVelocity = velocity[i];
                    rb.angularVelocity = spin[i];
                }
            }
            parts[Chest].AddForce(direction * 32, ForceMode.Impulse);
            parts[Pelvis].AddForce(direction * 13, ForceMode.Impulse);
        }

        public void Tick(float dt)
        {
            elapsed += dt;
            flinchTime -= dt;
            if (Down)
            {
                for (int i = 0; i < parts.Length; ++i)
                    bones[i].SetPositionAndRotation(parts[i].position, parts[i].rotation * Quaternion.Inverse(alignment[i]));
                // Wait out a body that is still sliding, down stairs for example.
                if (!dead && elapsed >= LieTime &&
                    (elapsed >= SettleLimit || parts[Pelvis].linearVelocity.sqrMagnitude < .12f)) BeginRise();
                return;
            }
            footing.Step(dt);
            if (Rising) BlendFromFloor();
            else
            {
                if (Staggered && !ExternalMotion) Stumble(dt);
                if (Down) return;
                Spring(dt);
                if (Staggered) Lean();
            }
            if (!ExternalMotion) Follow(dt);
        }

        // Recovery steps along the push. A wall takes the weight, a drop takes the feet away.
        void Stumble(float dt)
        {
            Vector3 step = UnityAxes.ToUnity(footing.Drift) * dt;
            float length = step.magnitude;
            if (length < 1e-5f) return;
            Vector3 at = root.position, direction = step / length;
            if (Physics.CapsuleCast(at + Vector3.up * .32f, at + Vector3.up * 1.52f, .24f, direction,
                    length + .025f, world, QueryTriggerInteraction.Ignore))
            {
                footing.Brace();
                return;
            }
            Vector3 next = at + step;
            if (Floor(next, at.y + .35f, .7f, out float height)) next.y = height;
            else if (Floor(at, at.y + .35f, .7f, out _))
            {
                Fall(direction);
                elapsed = 0;
                return;
            }
            root.position = next;
        }

        // Trunk thrown with the push while the legs catch up.
        void Lean()
        {
            Vector3 push = UnityAxes.ToUnity(footing.Drift);
            var axis = Vector3.Cross(Vector3.up, push.sqrMagnitude > .01f ? push : -root.forward).normalized;
            bones[Spine].rotation = Quaternion.AngleAxis((float)footing.Load * 14, axis) * bones[Spine].rotation;
        }

        bool Floor(Vector3 point, float from, float depth, out float height)
        {
            point.y = from;
            bool found = Physics.Raycast(point, Vector3.down, out var hit, depth, world,
                QueryTriggerInteraction.Ignore) && hit.normal.y > .7f;
            height = found ? hit.point.y : 0;
            return found;
        }

        // Where he lies, unless that is inside a wall, beyond one, or on top of furniture.
        Vector3 StandAt(Vector3 pelvis, Vector3 before)
        {
            bool Ground(Vec3 above, out float height) =>
                Floor(UnityAxes.ToUnity(above), pelvis.y + .3f, 2, out height) && height <= before.y + .35f;
            bool Free(Vec3 feet)
            {
                var at = UnityAxes.ToUnity(feet);
                return !Physics.CheckCapsule(at + Vector3.up * .32f, at + Vector3.up * 1.52f, .24f,
                    world, QueryTriggerInteraction.Ignore);
            }
            bool Reach(Vec3 from, Vec3 to) => !Physics.Linecast(UnityAxes.ToUnity(from),
                UnityAxes.ToUnity(to), world, QueryTriggerInteraction.Ignore);
            return StandSpot.TryFind(UnityAxes.ToCore(pelvis), Ground, Free, Reach, out var spot)
                ? UnityAxes.ToUnity(spot) : before;
        }

        void Spring(float dt)
        {
            int steps = Mathf.Clamp(Mathf.CeilToInt(dt * 60), 1, 60);
            float h = Mathf.Min(dt, 1) / steps;
            for (int i = 0; i < parts.Length; ++i)
            {
                if (kick[i].sqrMagnitude + recoil[i].sqrMagnitude < 1e-7f) continue;
                for (int s = 0; s < steps; ++s)
                {
                    kick[i] -= (90 * recoil[i] + 9 * kick[i]) * h;
                    recoil[i] = Vector3.ClampMagnitude(recoil[i] + h * kick[i], .33f);
                }
                bones[i].rotation = Quaternion.AngleAxis(recoil[i].magnitude * Mathf.Rad2Deg,
                    recoil[i].normalized) * bones[i].rotation;
            }
        }

        void BeginRise()
        {
            elapsed = 0;
            Down = false;
            Rising = true;
            feetAtRest = (bones[Foot].position + bones[Foot + 1].position) * .5f;
            for (int i = 0; i < limbs.Length; ++i)
            {
                Transform t = limbs[i];
                saved[i] = t == bones[Pelvis] ? new Pose(t.position, t.rotation)
                    : new Pose(t.localPosition, t.localRotation);
            }
            if (!ExternalMotion) Kinematic();

            // Resume locomotion where the physics body stopped. Preserve the floor pose
            // while moving its parent, so the first frame of the blend cannot jump.
            Transform pelvis = bones[Pelvis];
            var floorPose = new Pose(pelvis.position, pelvis.rotation);
            root.position = StandAt(floorPose.position, root.position);
            pelvis.SetPositionAndRotation(floorPose.position, floorPose.rotation);
            if (!ExternalMotion) Follow(0);
        }

        void BlendFromFloor()
        {
            float t = Mathf.SmoothStep(0, 1, elapsed / RiseTime);
            var foothold = (bones[Foot].position + bones[Foot + 1].position) * .5f;
            // Interpolate the pelvis in world space, limbs in parent space to preserve length.
            for (int i = 0; i < limbs.Length; ++i)
            {
                var bone = limbs[i];
                var from = saved[i];
                if (bone == bones[Pelvis])
                    bone.SetPositionAndRotation(Vector3.Lerp(from.position, bone.position, t),
                        Quaternion.Slerp(from.rotation, bone.rotation, t));
                else
                    bone.SetLocalPositionAndRotation(Vector3.Lerp(from.position, bone.localPosition, t),
                        Quaternion.Slerp(from.rotation, bone.localRotation, t));
            }
            float bottom = float.PositiveInfinity;
            for (int i = Foot; i < parts.Length; ++i)
            {
                var box = (BoxCollider)targets[i].GetComponent<Collider>();
                Quaternion rot = bones[i].rotation * alignment[i];
                var center = bones[i].position + rot * box.center;
                bottom = Mathf.Min(bottom, center.y - .5f * Vector3.Dot(box.size,
                    Abs(Quaternion.Inverse(rot) * Vector3.up)));
            }
            // Tuck the feet into the crouch first. Extend over that support instead of
            // dragging both soles towards the authored cover point throughout the rise.
            var anchor = Vector3.Lerp(feetAtRest, foothold, Mathf.SmoothStep(0, 1, t * 1.8f));
            var feet = (bones[Foot].position + bones[Foot + 1].position) * .5f;
            var correction = (anchor - feet) * Mathf.SmoothStep(0, 1, t * 3);
            correction.y = Mathf.Max(0, root.position.y - bottom) *
                (1 - Mathf.SmoothStep(0, 1, (t - .85f) / .15f));
            bones[Pelvis].position += correction;
            if (t >= 1)
            {
                Rising = false;
                footing.Stand();
            }
        }

        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        void Follow(float dt)
        {
            for (int i = 0; i < parts.Length; ++i)
            {
                var t = parts[i].transform;
                Quaternion next = bones[i].rotation * alignment[i];
                Vector3 point = bones[i].position;
                if (dt > .0001f)
                {
                    var q = next * Quaternion.Inverse(previous[i].rotation);
                    q.ToAngleAxis(out float angle, out Vector3 axis);
                    spin[i] = Vector3.ClampMagnitude(axis * (Mathf.DeltaAngle(0, angle) * Mathf.Deg2Rad / dt), 7);
                    var com = parts[i].centerOfMass;
                    var motion = point - previous[i].position + next * com - previous[i].rotation * com;
                    velocity[i] = Vector3.ClampMagnitude(motion / dt, 3.5f);
                }
                previous[i] = new Pose(point, next);
                t.SetPositionAndRotation(point, next);
            }
        }

        void Kinematic()
        {
            foreach (var rb in parts)
            {
                if (rb.isKinematic) continue;
                rb.linearVelocity = rb.angularVelocity = Vector3.zero;
                rb.isKinematic = true;
            }
            Array.Clear(spin, 0, parts.Length);
            Array.Clear(velocity, 0, parts.Length);
        }

        void ClearSprings()
        {
            Array.Clear(kick, 0, parts.Length);
            Array.Clear(recoil, 0, parts.Length);
            flinchTime = 0;
        }

        public void Reset()
        {
            Down = Rising = dead = false;
            HitCount = 0;
            elapsed = 0;
            footing.Reset();
            ClearSprings();
            marks.Reset();
            Kinematic();
            Follow(0);
            Physics.SyncTransforms();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            marks.Dispose();
            foreach (var target in targets)
            {
                if (!target) continue;
                target.Owner = null;
                target.gameObject.SetActive(false);
                SkinContacts.Release(target.gameObject);
            }
        }
    }
}
