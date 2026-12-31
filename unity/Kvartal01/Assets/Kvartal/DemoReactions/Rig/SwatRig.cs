using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;

namespace Kvartal.DemoReactions
{
    // One writer for the animated pose. The actor advances the graph before the physical
    // adapter. During a fall it skips Pose(), leaving the whole hierarchy to SwatBody.
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class SwatRig : MonoBehaviour
    {
        public Transform Muzzle { get; private set; }
        public Transform Rifle { get; private set; }
        public SkinnedMeshRenderer[] Skins { get; private set; }
        public SwatProfile Profile { get; private set; }
        public Transform Bone(string name) => slots[name];

        readonly Dictionary<string, Transform> slots = new Dictionary<string, Transform>();
        readonly AnimationClipPlayable[] players = new AnimationClipPlayable[5];
        AnimationClip[] clips;
        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        Animator animator;
        Transform[] bones;
        Transform chest, head, leftFoot, rightFoot;
        Arm left, right;
        float clock, cycle, moving, running, swivel;

        public static SwatRig Create(Transform parent) => Create(parent, Resources.Load<SwatProfile>("D2Swat"));

        public static SwatRig Create(Transform parent, SwatProfile profile)
        {
            if (!profile) throw new InvalidOperationException("Missing imported D2Swat profile");
            var root = Child(parent, profile.name);
            var rig = root.gameObject.AddComponent<SwatRig>();
            rig.Initialize(profile);
            return rig;
        }

        static Transform Child(Transform parent, string name)
        {
            var obj = new GameObject(name) { layer = parent.gameObject.layer };
            obj.transform.SetParent(parent, false);
            return obj.transform;
        }

        void Initialize(SwatProfile p)
        {
            Profile = p;
            bones = new Transform[p.names.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                var parent = p.parents[i] < 0 ? transform : bones[p.parents[i]];
                slots.Add(p.slots[i], bones[i] = Child(parent, p.names[i]));
            }
            BindPose();
            chest = Bone("Bip01 Spine2");
            head = Bone("Bip01 Head");
            leftFoot = Bone("Bip01 L Foot");
            rightFoot = Bone("Bip01 R Foot");
            left = new Arm(this, "L", p.leftWrist, p.leftGrip);
            right = new Arm(this, "R", p.rightWrist, p.rightGrip);
            var skin = Child(transform, p.body.name).gameObject.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh = p.body;
            skin.sharedMaterials = p.uniform;
            skin.bones = bones;
            skin.rootBone = Bone("Bip01 Pelvis");
            skin.quality = SkinQuality.Bone4;
            skin.updateWhenOffscreen = true;
            skin.shadowCastingMode = ShadowCastingMode.On;
            skin.receiveShadows = true;
            Skins = new[] { skin };

            // Rigid in the dominant hand even when the animated rig gives way to physics.
            Rifle = Child(right.hand, p.rifle.name);
            Rifle.localRotation = Quaternion.Inverse(p.rightGrip);
            Rifle.localPosition = -(Rifle.localRotation * p.rightWrist);
            Rifle.gameObject.AddComponent<MeshFilter>().sharedMesh = p.rifle;
            var weapon = Rifle.gameObject.AddComponent<MeshRenderer>();
            weapon.sharedMaterials = p.weapon;
            weapon.shadowCastingMode = ShadowCastingMode.On;
            Muzzle = Child(Rifle, "Muzzle");
            Muzzle.localPosition = p.muzzle;

            animator = gameObject.AddComponent<Animator>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.applyRootMotion = false;
            clips = new[] { p.idle, p.walk, p.run, p.crouch, p.aim };
            ResetPose();
        }

        void Connect()
        {
            graph = PlayableGraph.Create("D2 SWAT");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(graph, "D2 pose", animator);
            mixer = AnimationMixerPlayable.Create(graph, clips.Length);
            for (int i = 0; i < clips.Length; i++)
            {
                players[i] = AnimationClipPlayable.Create(graph, clips[i]);
                players[i].SetSpeed(0);
                graph.Connect(players[i], 0, mixer, i);
            }
            output.SetSourcePlayable(mixer);
            graph.Play();
        }

        void OnDisable()
        {
            if (graph.IsValid()) graph.Destroy();
        }

        public void BindPose()
        {
            for (int i = 0; i < bones.Length; i++)
                bones[i].SetLocalPositionAndRotation(Profile.bindPositions[i], Profile.bindRotations[i]);
        }

        public void ResetPose()
        {
            clock = cycle = moving = running = swivel = 0;
            Pose(0, 0, 0, 0, 0, 0);
        }

        void Sample(int slot, float time, float weight)
        {
            players[slot].SetTime(time);
            mixer.SetInputWeight(slot, weight);
        }

        // Metres per second, yaw speed in degrees/sec, crouch and aim in [0,1], pitch positive up.
        public void Pose(float dt, float speed, float turn, float crouch, float aim, float pitch)
        {
            if (!graph.IsValid()) Connect();
            clock += dt;
            crouch = Mathf.Clamp01(crouch);
            aim = Mathf.Clamp01(aim);
            swivel = Mathf.MoveTowards(swivel, Mathf.Clamp(turn / 230f, -1, 1), dt * 8);
            float pivot = Mathf.Abs(swivel) * Mathf.Clamp01(1 - speed);
            moving = Mathf.MoveTowards(moving, Mathf.Clamp01(speed + .24f * pivot), dt * 6);
            running = Mathf.MoveTowards(running, Mathf.InverseLerp(1.75f, 3.2f, speed), dt * 5);
            // Walk and run both start on the left heel. A single distance clock preserves
            // that support foot through acceleration and the return to idle.
            float stride = Mathf.Lerp(Profile.walkStride, Profile.runStride, running);
            cycle = Mathf.Repeat(cycle + dt * (speed / stride + 1.45f * pivot), 1f);
            float travel = moving * (1 - crouch);
            float stand = (1 - moving) * (1 - crouch);
            Sample(0, clock % clips[0].length, stand * (1 - aim));
            Sample(1, cycle * clips[1].length, travel * (1 - running));
            Sample(2, cycle * clips[2].length, travel * running);
            Sample(3, clock % clips[3].length, crouch);
            Sample(4, clock % clips[4].length, stand * aim);
            graph.Evaluate(0);

            // Estimate the soles from the heel and toe hinge of each boot in its own frame.
            // Retain the short aerial phase of the running clip.
            float floor = Mathf.Min(Sole(leftFoot), Sole(rightFoot));
            bones[0].localPosition += Vector3.up * (.003f - Mathf.Min(floor, .003f + running * .046f));
            // School adults use a hidden officer rig for hit reactions only.
            var carry = travel > 0 && aim < .9f && Rifle.gameObject.activeSelf
                ? new RifleCarry(cycle, travel, running, swivel, aim) : default;
            var yaw = Quaternion.AngleAxis(swivel * 7, transform.up);
            var breathe = Mathf.Sin(clock * 2.45f);
            chest.rotation = yaw * Quaternion.AngleAxis(-pitch * .45f + breathe * .6f, transform.right) * chest.rotation;
            if (carry.Bank != 0)
            {
                var bank = Quaternion.AngleAxis(carry.Bank, transform.forward);
                chest.rotation = bank * chest.rotation;
                head.rotation = Quaternion.AngleAxis(-.7f * carry.Bank, transform.forward) * head.rotation;
            }
            head.rotation = Quaternion.AngleAxis(-pitch * .35f - breathe * .3f, transform.right) * head.rotation;
            float down = Mathf.Lerp(33f - crouch * 17f + breathe * .85f, -pitch, aim);
            var direction = transform.rotation * Quaternion.Euler(
                down + carry.Pitch, -7f * (1 - aim) + swivel * 5 + carry.Yaw, carry.Roll);
            var anchor = Vector3.Lerp(Profile.lowReady, Profile.shouldered, aim);
            anchor.y += carry.Lift;
            anchor.z -= carry.Tuck;
            var mount = chest.position + transform.rotation * anchor;
            // Move the whole weapon inwards when the support hand would leave the fore-end.
            // This happens at full stride and at the end of an upward aim.
            mount = left.WithinReach(mount, direction);
            right.Solve(mount, direction, transform.right * .55f - transform.up);
            left.Solve(Rifle.position, Rifle.rotation, -transform.right * .55f - transform.up);
        }

        // A second pass for a physical chest. The rifle always stays parented to
        // the dominant wrist. Both arms use the same reach limits as the clip.
        public void AimFromChest(Vector3 target)
        {
            Vector3 mount = chest.position + transform.rotation * Profile.shouldered;
            Quaternion direction = Quaternion.LookRotation(target - mount, transform.up);
            for (int i = 0; i < 3; i++)
            {
                mount = left.WithinReach(mount, direction);
                mount = right.WithinReach(mount, direction);
                direction = Quaternion.LookRotation(target - mount - direction * Profile.muzzle, transform.up);
            }
            right.Solve(mount, direction, transform.right * .55f - transform.up);
            left.Solve(Rifle.position, Rifle.rotation, -transform.right * .55f - transform.up);
        }

        float Sole(Transform foot)
        {
            var heel = foot.TransformPoint(.102f, -.06f, 0);
            var ball = foot.TransformPoint(.102f, .14f, 0);
            return Mathf.Min(heel.y, ball.y) - transform.position.y;
        }

        // Analytic two-link IK. Use the actual forearm lengths of the current pose.
        sealed class Arm
        {
            public readonly Transform hand;
            readonly Transform upper, forearm;
            readonly Vector3 wrist;
            readonly Quaternion orientation;

            public Arm(SwatRig rig, string side, Vector3 wrist, Quaternion orientation)
            {
                string key = "Bip01 " + side + " ";
                upper = rig.Bone(key + "UpperArm");
                forearm = rig.Bone(key + "Forearm");
                hand = rig.Bone(key + "Hand");
                this.wrist = wrist;
                this.orientation = orientation;
            }

            public Vector3 WithinReach(Vector3 mount, Quaternion rotation)
            {
                Vector3 offset = mount + rotation * wrist - upper.position;
                float reach = Vector3.Distance(upper.position, forearm.position)
                    + Vector3.Distance(forearm.position, hand.position) - .002f;
                return mount + (Vector3.ClampMagnitude(offset, reach) - offset);
            }

            public void Solve(Vector3 mount, Quaternion rotation, Vector3 pole)
            {
                Vector3 shoulder = upper.position;
                var toWrist = mount + rotation * wrist - shoulder;
                float a = Vector3.Distance(shoulder, forearm.position);
                float b = Vector3.Distance(forearm.position, hand.position);
                float d = Mathf.Clamp(toWrist.magnitude, Mathf.Abs(a - b) + .002f, a + b - .002f);
                var axis = toWrist.normalized;
                var bend = Vector3.ProjectOnPlane(pole, axis).normalized;
                float along = (a * a + d * d - b * b) / (2 * d);
                var elbow = axis * along + bend * Mathf.Sqrt(Mathf.Max(0, a * a - along * along));
                upper.rotation = Quaternion.FromToRotation(forearm.position - shoulder, elbow) * upper.rotation;
                var target = shoulder + axis * d;
                forearm.rotation = Quaternion.FromToRotation(hand.position - forearm.position,
                    target - forearm.position) * forearm.rotation;
                hand.rotation = rotation * orientation;
            }
        }
    }
}
