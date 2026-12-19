using System;
using UnityEngine;

namespace Kvartal.CharacterReactionDemo
{
    // One flat set of physics bodies. Parent indices describe joints and FK, not Transform parenting.
    internal sealed class ReactionRig
    {
        public enum Phase { Idle, Recoil, Fall, Rise }
        public const int Pelvis = 0, Spine = 1, Chest = 2, Head = 3, Arm = 4, Elbow = 6, Hip = 8, Knee = 10, Foot = 12;
        public const float RiseTime = 1.15f;
        public Phase State { get; private set; }
        public float Elapsed { get; private set; }
        public readonly Rigidbody[] Body = new Rigidbody[14];

        [Serializable] sealed class Map { public Bone[] bones; public Profile[] profiles; }
        [Serializable] sealed class Bone { public string bone, connectedBone, profile; public float massKg; }
        [Serializable] sealed class Profile
        {
            public string name, godotType;
            public float lowAngularXLimitDeg, highAngularXLimitDeg, angularYLimitDeg, angularZLimitDeg;
        }

        // All joint frames coincide in the bind pose. +X flexes a hanging arm towards the camera (-Z).
        internal static readonly Vector3[] Rest = {
            new(0, .92f, 0), new(0, .98f, 0), new(0, 1.22f, 0), new(0, 1.50f, 0),
            new(-.227f, 1.408f, 0), new(.227f, 1.408f, 0), new(-.227f, 1.112f, 0), new(.227f, 1.112f, 0),
            new(-.101f, .90f, 0), new(.101f, .90f, 0), new(-.101f, .49f, 0), new(.101f, .49f, 0),
            new(-.101f, .085f, 0), new(.101f, .085f, 0)
        };

        readonly int[] parent = new int[14];
        readonly ConfigurableJoint[] joints = new ConfigurableJoint[14];
        readonly Quaternion[] local = new Quaternion[14], world = new Quaternion[14], saved = new Quaternion[14];
        readonly Vector3[] point = new Vector3[14], savedOffset = new Vector3[14];
        readonly Vector3[] velocity = new Vector3[14], spin = new Vector3[14];
        Vector3 origin, start, feetAtRest;
        float clock;
        bool gettingUp;

        public ReactionRig(Transform root, TextAsset table)
        {
            var map = JsonUtility.FromJson<Map>(table.text);
            if (map.bones.Length != Body.Length) throw new InvalidOperationException("Expected 14 body segments");
            var colliders = new Collider[Body.Length];
            for (int i = 0; i < Body.Length; ++i)
            {
                var spec = map.bones[i];
                var go = new GameObject(spec.bone);
                go.transform.SetParent(root, false);
                go.transform.position = Rest[i];
                colliders[i] = AddShape(go, i);
                var rb = Body[i] = go.AddComponent<Rigidbody>();
                rb.mass = spec.massKg;
                rb.isKinematic = true;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.solverIterations = 18;
                rb.solverVelocityIterations = 6;
                rb.maxAngularVelocity = 12;
                rb.angularDamping = 1.5f;
                for (int k = 0; k < i; ++k) Physics.IgnoreCollision(colliders[i], colliders[k]);
                if (i == Pelvis) continue;
                int p = parent[i] = Array.FindIndex(map.bones, b => b.bone == spec.connectedBone);
                if (p < 0 || p >= i) throw new InvalidOperationException(spec.bone + " needs a preceding parent");
                var profile = Array.Find(map.profiles, j => j.name == spec.profile);
                var joint = joints[i] = go.AddComponent<ConfigurableJoint>();
                joint.connectedBody = Body[p];
                joint.autoConfigureConnectedAnchor = false;
                joint.connectedAnchor = Rest[i] - Rest[p];
                joint.xMotion = joint.yMotion = joint.zMotion = ConfigurableJointMotion.Locked;
                joint.angularXMotion = ConfigurableJointMotion.Limited;
                joint.angularYMotion = joint.angularZMotion = profile.godotType == "hinge"
                    ? ConfigurableJointMotion.Locked : ConfigurableJointMotion.Limited;
                joint.lowAngularXLimit = new SoftJointLimit { limit = profile.lowAngularXLimitDeg };
                joint.highAngularXLimit = new SoftJointLimit { limit = profile.highAngularXLimitDeg };
                joint.angularYLimit = new SoftJointLimit { limit = profile.angularYLimitDeg };
                joint.angularZLimit = new SoftJointLimit { limit = profile.angularZLimitDeg };
                joint.rotationDriveMode = RotationDriveMode.Slerp;
                joint.projectionMode = JointProjectionMode.PositionAndRotation;
                joint.projectionDistance = .025f;
                joint.projectionAngle = 8;
            }
        }

        static Collider AddShape(GameObject go, int i)
        {
            if (i == Pelvis || i == Chest || i >= Foot)
            {
                var box = go.AddComponent<BoxCollider>();
                box.center = i >= Foot ? new Vector3(0, -.031f, -.055f) : Vector3.up * (i == Chest ? .13f : 0);
                box.size = i >= Foot ? new Vector3(.116f, .108f, .248f)
                    : i == Pelvis ? new Vector3(.30f, .16f, .205f) : new Vector3(.34f, .266f, .224f);
                return box;
            }
            var capsule = go.AddComponent<CapsuleCollider>();
            float length = i == Spine ? .24f : i == Head ? .23f : i < Elbow ? -.296f :
                i < Hip ? -.34f : i < Knee ? -.41f : -.405f;
            capsule.center = Vector3.up * (.5f * length);
            capsule.radius = i == Spine ? .105f : i == Head ? .102f : i < Hip ? .052f : i < Knee ? .083f : .062f;
            capsule.height = Mathf.Abs(length) + .032f;
            return capsule;
        }

        public void Reset()
        {
            clock = Elapsed = 0;
            State = Phase.Idle;
            origin = Vector3.zero;
            gettingUp = false;
            foreach (var b in Body)
            {
                if (!b.isKinematic) { b.linearVelocity = Vector3.zero; b.angularVelocity = Vector3.zero; }
                b.isKinematic = true;
            }
            Animate();
            Pose(1, true);
            Physics.SyncTransforms();
        }

        void Animate()
        {
            float breath = Mathf.Sin(3.1f * clock), turn = Mathf.Sin(2.15f * clock);
            local[Pelvis] = Quaternion.Euler(0, 4 * turn, 0);
            local[Spine] = Quaternion.Euler(-2 + breath * 2, 6 * turn, 1.8f * breath);
            local[Chest] = Quaternion.Euler(3 + 3 * breath, 12 * turn, -2 * turn);
            local[Head] = Quaternion.Euler(-3 + 4 * turn, -13 * turn, 2 * breath);
            for (int side = 0; side < 2; ++side)
            {
                float s = side == 0 ? -1 : 1;
                local[Arm + side] = Quaternion.Euler(-6 + s * 12 * turn, -s * 8, s * (12 + 3 * breath));
                local[Elbow + side] = Quaternion.Euler(22 + s * 10 * breath, 0, 0);
                local[Hip + side] = Quaternion.Inverse(local[Spine]) * Quaternion.Inverse(local[Pelvis])
                    * Quaternion.Euler(4, 0, s * 4);
                local[Knee + side] = Quaternion.Euler(-8, 0, 0);
                local[Foot + side] = Quaternion.Euler(4, -s * 6, -s * 4);
            }
        }

        public void Impact(bool knockDown, int side, Vector3 hit)
        {
            bool fall = knockDown || State == Phase.Fall || (State == Phase.Rise && gettingUp);
            State = fall ? Phase.Fall : Phase.Recoil;
            Elapsed = 0;
            for (int i = 0; i < Body.Length; ++i)
            {
                var b = Body[i];
                if (!b.isKinematic || (!fall && (i < Chest || i >= Hip))) continue;
                b.isKinematic = false;
                b.linearVelocity = velocity[i];
                b.angularVelocity = spin[i];
            }
            Vector3 impulse = new Vector3(side * .38f, .10f, 1).normalized * (knockDown ? 62 : 24);
            Body[Chest].AddForceAtPosition(impulse, hit, ForceMode.Impulse);
            if (fall) Body[Pelvis].AddForce(.4f * impulse, ForceMode.Impulse);
            Drive();
        }

        void Drive()
        {
            // A slack fall, or a temporarily weakened upper body that braces after contact.
            float strength = State == Phase.Fall ? .025f : Mathf.SmoothStep(.12f, 1, Elapsed / .52f);
            for (int i = 1; i < Body.Length; ++i)
            {
                if (Body[i].isKinematic) continue;
                float spring = (i == Chest ? 230 : i == Head ? 48 : 25) * strength;
                joints[i].targetRotation = Quaternion.Inverse(local[i]);
                joints[i].slerpDrive = new JointDrive {
                    positionSpring = spring, positionDamper = 1.4f * Mathf.Sqrt(spring * Body[i].mass * .035f),
                    maximumForce = 170
                };
            }
        }

        public void Step(float dt)
        {
            clock += dt;
            Elapsed += dt;
            Animate();
            if (State == Phase.Recoil || State == Phase.Fall)
            {
                if (Elapsed < (State == Phase.Fall ? 1.65f : .66f))
                {
                    Drive();
                    if (State == Phase.Recoil) Pose(1, false);
                    return;
                }
                Capture();
            }
            float t = State == Phase.Rise ? Mathf.Clamp01(Elapsed / (gettingUp ? RiseTime : .45f)) : 1;
            Pose(Mathf.SmoothStep(0, 1, t), false);
            if (t >= 1 && State == Phase.Rise)
            {
                State = Phase.Idle;
                Elapsed = 0;
                gettingUp = false;
            }
        }

        void Capture()
        {
            gettingUp = State == Phase.Fall;
            start = Body[Pelvis].position;
            if (gettingUp)
            {
                feetAtRest = (Body[Foot].position + Body[Foot + 1].position) * .5f;
                // Draw the feet towards the hips and roll the torso over them before straightening.
                origin = Vector3.Lerp(start, feetAtRest, .55f);
                origin.y = 0;
            }
            for (int i = 0; i < Body.Length; ++i)
            {
                var b = Body[i];
                var p = Body[parent[i]];
                saved[i] = i == Pelvis ? b.rotation : Quaternion.Inverse(p.rotation) * b.rotation;
                savedOffset[i] = Quaternion.Inverse(p.rotation) * (b.position - p.position);
                b.isKinematic = true;
            }
            Elapsed = 0;
            State = Phase.Rise;
        }

        static Quaternion Crouch(int i)
        {
            // World rotations of thigh, shin and sole at the support pose: 65, -32 and 0 degrees.
            float pitch = i switch {
                Pelvis => -5, Spine => -13, Chest => -14, Head => 21,
                < Elbow => 58, < Hip => 32, < Knee => 83, < Foot => -97, _ => 32
            };
            float spread = i == Arm ? -16 : i == Arm + 1 ? 16 : 0;
            return Quaternion.Euler(pitch, 0, spread);
        }

        void Pose(float blend, bool snap)
        {
            bool rising = State == Phase.Rise;
            float tuck = rising && gettingUp ? Mathf.Sin(blend * Mathf.PI) : 0;
            float lift = float.NegativeInfinity;
            for (int i = 0; i < Body.Length; ++i)
            {
                var b = Body[i];
                if (!b.isKinematic) { point[i] = b.position; world[i] = b.rotation; continue; }
                int p = parent[i];
                var q = rising ? Quaternion.Slerp(saved[i], local[i], blend) : local[i];
                if (tuck > 0) q = Quaternion.Slerp(q, Crouch(i), tuck);
                world[i] = i == Pelvis ? q : world[p] * q;
                Vector3 offset = Rest[i] - Rest[p];
                if (rising) offset = Vector3.Lerp(savedOffset[i], offset, blend);
                point[i] = i == Pelvis ? (rising ? Vector3.Lerp(start, origin + Rest[i], blend) : origin + Rest[i])
                    : point[p] + world[p] * offset;
                if (i >= Foot)
                {
                    // Lowest of all eight corners, including the toe during the get-up.
                    var r = world[i];
                    float floor = (point[i] + r * new Vector3(0, -.031f, -.055f)).y
                        - .058f * Mathf.Abs((r * Vector3.right).y) - .054f * Mathf.Abs((r * Vector3.up).y)
                        - .124f * Mathf.Abs((r * Vector3.forward).y);
                    lift = Mathf.Max(lift, -floor);
                }
            }
            Vector3 correction = Vector3.up * Mathf.Max(0, lift);
            if (gettingUp && rising)
            {
                // Reach the new foothold halfway through the rise, then extend over the planted feet.
                Vector3 anchor = Vector3.Lerp(feetAtRest, origin, Mathf.SmoothStep(0, 1, blend * 2));
                Vector3 feet = (point[Foot] + point[Foot + 1]) * .5f;
                correction = (anchor - feet) * Mathf.SmoothStep(0, 1, blend * 4);
                correction.y = Mathf.Max(.10f - point[Pelvis].y, lift);
            }
            for (int i = 0; i < Body.Length; ++i)
            {
                var b = Body[i];
                if (!b.isKinematic) continue;
                Vector3 next = point[i] + correction;
                if (snap)
                {
                    b.position = next;
                    b.rotation = world[i];
                    velocity[i] = spin[i] = Vector3.zero;
                    continue;
                }
                float dt = Time.fixedDeltaTime;
                var delta = world[i] * Quaternion.Inverse(b.rotation);
                delta.ToAngleAxis(out float angle, out Vector3 axis);
                spin[i] = Vector3.ClampMagnitude(axis * (Mathf.DeltaAngle(0, angle) * Mathf.Deg2Rad / dt), 10);
                velocity[i] = Vector3.ClampMagnitude((next + world[i] * b.centerOfMass - b.worldCenterOfMass) / dt, 5);
                b.Move(next, world[i]);
            }
        }
    }
}
