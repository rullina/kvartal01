using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Kvartal.DemoReactions;
using Kvartal.OfficerImpactLab;
using RootMotion.Dynamics;
using RootMotion.FinalIK;
using UnityEngine;
using Object = UnityEngine.Object;

namespace I13.RootMotion
{
    // Staged only in the licensed test checkout. The targets preserve the stock D2
    // collider axes, which differ from the skin bones' axes.
    public sealed class RootMotionD2Balance : IOfficerLabMotion
    {
        const string BodyPrefix = "D2 ";
        readonly OfficerLabStage stage;
        readonly SwatRig rig;
        readonly PuppetMaster puppet;
        readonly Rigidbody[] bodies;
        readonly Transform[] bones, targets;
        readonly Quaternion[] bodyAxes;
        readonly Transform[] clipBones;
        readonly Pose[] clipPose;
        readonly Transform wrist, pelvis, head;
        readonly Collider leftFoot, rightFoot;
        readonly IKSolverLimb grip = new IKSolverLimb { goal = AvatarIKGoal.LeftHand };
        // Only subdivide free motion. The tick carrying the input impulse and
        // all active pinning/IK still use exactly the same 60 Hz integration.
        public int PassiveSteps => tuned && rifleBody != null && control <= 0 && stage.Actor.Body.Down ? 4 : 1;
        public float GripBeforeIkCm { get; private set; }
        public float GripAfterIkCm { get; private set; }

        // All offsets are applied to the current clip sample, never to the previous
        // rendered pose. Detect the lateral impulse from measured motion.
        float stepAge = -1, stepWidth, releaseAge, control = 1;
        const float Dt = OfficerTrial.Step;
        readonly bool tuned;
        readonly Transform[] arms;
        readonly Quaternion[] held = new Quaternion[6];
        bool hasHeld;
        readonly Vector3[] heldPositions = new Vector3[6];
        Rigidbody rifleBody;
        BoxCollider rifleShape;
        readonly Collider[] trunk;
        Pose previousGrip, pickup;
        float riseBlend = 1;

        // Once neither hand can keep the grip, let the rifle travel independently.
        // A joint to an unpowered forearm can wedge the stock through the chest
        // when the muzzle hits the ground. D2 has no physical palm or fingers.
        void ReleaseRifle()
        {
            var forearm = Segment("Bip01 R Forearm");
            var weapon = Child(puppet.transform.parent, "Loose rifle");
            // The body excludes its own hitbox layer. Give the prop a separate
            // collision identity without making it an AI obstacle or bullet target.
            weapon.gameObject.layer = LayerMask.NameToLayer("Kvartal.Debris");
            weapon.SetPositionAndRotation(rig.Rifle.position, rig.Rifle.rotation);
            var shape = rifleShape = weapon.gameObject.AddComponent<BoxCollider>();
            shape.size = new Vector3(.068f, .10f, .86f);
            shape.center = new Vector3(0, -.03f, .19f);
            rifleBody = weapon.gameObject.AddComponent<Rigidbody>();
            rifleBody.mass = 3.2f;
            rifleBody.includeLayers = (1 << forearm.gameObject.layer) | (1 << stage.Floor.gameObject.layer);
            shape.includeLayers = rifleBody.includeLayers;
            shape.layerOverridePriority = 10;
            rifleBody.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            // No high-friction pivot on the muzzle when the stock swings down.
            shape.sharedMaterial = stage.RifleMaterial;
            Physics.IgnoreCollision(shape, forearm.GetComponent<Collider>());
            rifleBody.solverIterations = 18;
            rifleBody.solverVelocityIterations = 6;
            rifleBody.maxDepenetrationVelocity = 8f;
            rifleBody.angularDamping = 2.4f;
            // Transfer motion of the visible grip, including its rotation. Cap
            // angular speed during the transition from IK to the physical pose.
            var delta = rig.Rifle.rotation * Quaternion.Inverse(previousGrip.rotation);
            delta.ToAngleAxis(out float angle, out var axis);
            var spin = axis * (Mathf.DeltaAngle(0, angle) * Mathf.Deg2Rad / Dt);
            rifleBody.angularVelocity = Vector3.ClampMagnitude(spin, 5f);
            var hand = arms[2].position;
            rifleBody.linearVelocity = Vector3.ClampMagnitude((hand - previousGrip.position) / Dt, 5f)
                + Vector3.Cross(rifleBody.angularVelocity, rifleBody.worldCenterOfMass - hand);
        }

        void Balance()
        {
            if (stage.Trial.Gameplay || stage.Trial.Walk) return;
            if (stepAge < 0)
            {
                float speed = stage.ChestBody.linearVelocity.x;
                if (Mathf.Abs(speed) < .23f) return;
                stepAge = 0;
                stepWidth = Mathf.Sign(speed) * Mathf.Clamp(Mathf.Abs(speed) * .34f, .16f, .30f);
                if (stage.Block.gameObject.activeSelf)
                {
                    var boot = stepWidth > 0 ? rightFoot : leftFoot;
                    float gap = Mathf.Abs(stage.Block.bounds.center.x - boot.bounds.center.x)
                        - stage.Block.bounds.extents.x - boot.bounds.extents.x;
                    stepWidth = Mathf.Sign(stepWidth) * Mathf.Clamp(gap - .04f, 0, Mathf.Abs(stepWidth));
                }
            }
            stepAge += Dt;
            float effort = Mathf.Lerp(.6f, 1, Mathf.InverseLerp(.14f, .30f, Mathf.Abs(stepWidth)));
            float phase = Mathf.Clamp01((stepAge - .065f) / .32f);
            float shift = Mathf.SmoothStep(0, 1, stepAge / .52f);
            float load = Mathf.Sin(Mathf.PI * Mathf.Clamp01(stepAge / .60f));
            float sway = stepWidth * .21f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(stepAge / .31f));
            var left = rig.Bone("Bip01 L Foot");
            var right = rig.Bone("Bip01 R Foot");
            Vector3 a = left.position, b = right.position;
            pelvis.position += new Vector3(stepWidth * .46f * shift + sway, (-.075f * load - .025f * shift) * effort, 0);
            var chest = rig.Bone("Bip01 Spine2");
            chest.rotation = Quaternion.AngleAxis(-stepWidth * 40 * load, Vector3.forward) * chest.rotation;
            var stride = new Vector3(stepWidth * Mathf.SmoothStep(0, 1, phase),
                .105f * effort * Mathf.Sin(Mathf.PI * phase), 0);
            Leg("L", a + (stepWidth < 0 ? stride : Vector3.zero));
            Leg("R", b + (stepWidth > 0 ? stride : Vector3.zero));
        }

        void Leg(string side, Vector3 ankle)
        {
            string key = "Bip01 " + side + " ";
            var hip = rig.Bone(key + "Thigh");
            var knee = rig.Bone(key + "Calf");
            var foot = rig.Bone(key + "Foot");
            var rotation = foot.rotation;
            float a = Vector3.Distance(hip.position, knee.position);
            float b = Vector3.Distance(knee.position, foot.position);
            var axis = (ankle - hip.position).normalized;
            float d = Mathf.Clamp(Vector3.Distance(ankle, hip.position), Mathf.Abs(a - b) + .001f, a + b - .001f);
            float x = (a * a + d * d - b * b) / (2 * d);
            var bend = Vector3.ProjectOnPlane(rig.transform.forward, axis).normalized;
            var thigh = axis * x + bend * Mathf.Sqrt(Mathf.Max(0, a * a - x * x));
            hip.rotation = Quaternion.FromToRotation(knee.position - hip.position, thigh) * hip.rotation;
            knee.rotation = Quaternion.FromToRotation(foot.position - knee.position, ankle - knee.position) * knee.rotation;
            foot.rotation = rotation;
        }

        void Drive()
        {
            bool down = stage.Actor.Body.Down;
            releaseAge = down ? releaseAge + Dt : 0;
            control = down ? Mathf.Clamp01(1 - releaseAge / .135f) : Mathf.MoveTowards(control, 1, Dt * 2.5f);
            float catchWeight = stepAge < 0 ? 1 : Mathf.SmoothStep(.48f, 1, stepAge / .44f);
            // A pin cancels gravity. Let the trunk travel immediately. The joint
            // spring and velocity damper have independent weights in PM 1.5.
            puppet.angularLimits = down;
            puppet.pinWeight = down ? .42f * control : control * catchWeight;
            puppet.muscleWeight = control * control * catchWeight;
            puppet.muscleDamper = Mathf.Lerp(.38f, 6, control);
            if (!down && rifleBody != null)
            {
                pickup = new Pose(rifleBody.position, rifleBody.rotation);
                rifleBody.gameObject.SetActive(false);
                Object.Destroy(rifleBody.gameObject);
                rifleBody = null;
                riseBlend = 0;
            }
        }

        void Hold()
        {
            var body = stage.Actor.Body;
            if (body.Down)
            {
                if (!hasHeld) return;
                // Hands are skin bones, not separate rigidbodies on D2. Let go
                // with the support hand first and the dominant hand as drive fades.
                float loose = Mathf.SmoothStep(0, 1, releaseAge / .18f);
                for (int i = 0; i < arms.Length; i++)
                {
                    // Mapping overwrites both components of the local pose.
                    // Blending just rotations caused a one-tick jump in reach.
                    arms[i].localPosition = Vector3.Lerp(heldPositions[i], arms[i].localPosition, loose);
                    arms[i].localRotation = Quaternion.Slerp(held[i], arms[i].localRotation, i == 2 && rifleBody == null ? 0 : loose);
                }
                if (control < .4f && rifleBody == null) ReleaseRifle();
                if (rifleBody != null)
                    rig.Rifle.SetPositionAndRotation(rifleBody.position, rifleBody.rotation);
                else
                    previousGrip = new Pose(arms[2].position, rig.Rifle.rotation);
                return;
            }
            if (riseBlend < 1)
            {
                // D2 does not have a pickup animation. Return the prop over the
                // first part of the existing get-up, before shooting is allowed.
                riseBlend = Mathf.MoveTowards(riseBlend, 1, Dt / .65f);
                float t = Mathf.SmoothStep(0, 1, riseBlend);
                rig.Rifle.SetPositionAndRotation(Vector3.Lerp(pickup.position, rig.Rifle.position, t),
                    Quaternion.Slerp(pickup.rotation, rig.Rifle.rotation, t));
            }
            if (body.Rising || !stage.Actor.IsAlive) return;
            float weight = stage.Trial.Gameplay ? stage.Actor.Aim : 1;
            if (weight > 0)
            {
                for (int i = 0; i < arms.Length; ++i) held[i] = arms[i].localRotation;
                rig.AimFromChest(stage.AimPoint);
                for (int i = 0; i < arms.Length; ++i)
                    arms[i].localRotation = Quaternion.Slerp(held[i], arms[i].localRotation, weight);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            var args = Environment.GetCommandLineArgs();
            if (!args.Contains("-kvOfficerRootMotion")) return;
            bool improved = !args.Contains("-kvOfficerLegacy");
            OfficerLab.Variant = improved ? "PM 1.5 + IK 2.5" : "PM 1.5 / 4140c1a";
            OfficerLab.MotionFactory = lab => new RootMotionD2Balance(lab, improved);
        }

        RootMotionD2Balance(OfficerLabStage stage, bool improved = true)
        {
            tuned = improved;
            this.stage = stage;
            rig = stage.Actor.Rig;
            clipBones = rig.Skins[0].bones;
            clipPose = new Pose[clipBones.Length];
            arms = new[] { "R UpperArm", "R Forearm", "R Hand", "L UpperArm", "L Forearm", "L Hand" }
                .Select(name => rig.Bone("Bip01 " + name)).ToArray();
            SaveClipPose();
            bodies = stage.Actor.GetComponentsInChildren<SwatSegment>()
                .Select(segment => segment.GetComponent<Rigidbody>()).ToArray();
            trunk = bodies.Where(rb => rb.name.Contains("Spine") || rb.name.EndsWith("Pelvis"))
                .Select(rb => rb.GetComponent<Collider>()).ToArray();
            var parents = new Dictionary<Rigidbody, Transform>();
            var room = stage.Actor.transform.parent;
            var targetRoot = Child(Child(room, "Targets"), "D2 clip pose");
            puppet = Child(room, "PuppetMaster").gameObject.AddComponent<PuppetMaster>();
            puppet.targetRoot = targetRoot;
            puppet.mode = PuppetMaster.Mode.Active;
            puppet.fixTargetTransforms = false;
            puppet.angularPinning = true;
            puppet.muscleDamper = 25;
            puppet.solverIterationCount = 18;
            puppet.visualizeTargetPose = false;
            puppet.muscles = new Muscle[bodies.Length];
            bones = new Transform[bodies.Length];
            targets = new Transform[bodies.Length];
            bodyAxes = new Quaternion[bodies.Length];

            for (int i = 0; i < bodies.Length; ++i)
            {
                var body = bodies[i];
                string slot = body.name.Substring(BodyPrefix.Length);
                var bone = bones[i] = rig.Bone(slot);
                bodyAxes[i] = Quaternion.Inverse(bone.rotation) * body.rotation;
                body.transform.SetParent(puppet.transform, true);
                var joint = body.GetComponent<ConfigurableJoint>();
                if (joint == null)
                {
                    joint = body.gameObject.AddComponent<ConfigurableJoint>();
                    joint.xMotion = joint.yMotion = joint.zMotion = ConfigurableJointMotion.Free;
                    joint.angularXMotion = joint.angularYMotion = joint.angularZMotion = ConfigurableJointMotion.Free;
                }
                // PhysX Slerp drive requires all angular axes to be free or limited.
                // Preserve the passive hinges as near-zero limits when the puppet drops.
                if (joint.angularYMotion == ConfigurableJointMotion.Locked)
                {
                    joint.angularYMotion = ConfigurableJointMotion.Limited;
                    joint.angularYLimit = new SoftJointLimit { limit = .25f };
                }
                if (joint.angularZMotion == ConfigurableJointMotion.Locked)
                {
                    joint.angularZMotion = ConfigurableJointMotion.Limited;
                    joint.angularZLimit = new SoftJointLimit { limit = .25f };
                }
                var target = targets[i] = Child(joint.connectedBody != null ? parents[joint.connectedBody] : targetRoot, slot);
                target.SetPositionAndRotation(body.position, body.rotation);
                parents.Add(body, target);
                puppet.muscles[i] = new Muscle { joint = joint, target = target };
            }

            if (tuned)
            {
                // SwatBody created the joints in bind pose. PM also needs that
                // frame when it caches the rest rotation for its slerp drives.
                rig.BindPose();
                for (int i = 0; i < bones.Length; i++)
                {
                    var t = targets[i];
                    t.SetPositionAndRotation(bones[i].position, bones[i].rotation * bodyAxes[i]);
                    bodies[i].transform.SetPositionAndRotation(t.position, t.rotation);
                    var joint = puppet.muscles[i].joint;
                    if (bones[i] == arms[1] || bones[i] == arms[4])
                    {
                        // The D2 forearm represents both the elbow and forearm
                        // twist. A near-locked transverse axis in the bind frame
                        // violently straightens the aimed arm when limits return.
                        joint.angularYLimit = new SoftJointLimit { limit = 65 };
                        joint.angularZLimit = new SoftJointLimit { limit = 25 };
                    }
                    if (bones[i] == arms[0] || bones[i] == arms[3])
                    {
                        joint.lowAngularXLimit = new SoftJointLimit { limit = -110 };
                        joint.highAngularXLimit = new SoftJointLimit { limit = 110 };
                        joint.angularYLimit = joint.angularZLimit = new SoftJointLimit { limit = 115 };
                    }
                }
                Physics.SyncTransforms();
            }
            puppet.Start();
            puppet.enabled = false;
            if (!puppet.initiated || !puppet.isActive || bodies.Any(body => body.isKinematic))
                throw new InvalidOperationException("PuppetMaster did not activate all D2 segments.");

            if (tuned)
            {
                RestoreClipPose();
                for (int i = 0; i < bones.Length; i++)
                {
                    var t = targets[i];
                    t.SetPositionAndRotation(bones[i].position, bones[i].rotation * bodyAxes[i]);
                    bodies[i].position = t.position;
                    bodies[i].rotation = t.rotation;
                    puppet.muscles[i].ClearVelocities();
                }
                Physics.SyncTransforms();
            }

            wrist = rig.Bone("Bip01 L Hand");
            pelvis = rig.Bone("Bip01 Pelvis");
            head = rig.Bone("Bip01 Head");
            leftFoot = Segment("Bip01 L Foot").GetComponent<Collider>();
            rightFoot = Segment("Bip01 R Foot").GetComponent<Collider>();
            if (!grip.SetChain(rig.Bone("Bip01 L UpperArm"), rig.Bone("Bip01 L Forearm"), wrist, rig.transform))
                throw new InvalidOperationException("Final IK rejected the D2 left arm.");
        }

        Rigidbody Segment(string slot) => bodies.Single(body => body.name == BodyPrefix + slot);

        static Transform Child(Transform parent, string name)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        public void RestoreClipPose()
        {
            // The prop is a child of the right hand. Restore its attachment
            // before sampling the clip or evaluating a new gameplay shot.
            if (rifleBody != null || riseBlend < 1)
            {
                var gripRotation = Quaternion.Inverse(rig.Profile.rightGrip);
                rig.Rifle.SetLocalPositionAndRotation(-(gripRotation * rig.Profile.rightWrist), gripRotation);
            }
            // The mapped skin and the IK hand never become inputs to the next clip sample.
            for (int i = 0; i < clipBones.Length; ++i)
                clipBones[i].SetLocalPositionAndRotation(clipPose[i].position, clipPose[i].rotation);
        }

        public void BeforePhysics()
        {
            SaveClipPose();
            if (tuned) Balance();
            if (OfficerLab.Pairs) stage.Add("pose", "clip", point: rig.Muzzle.position, vector: rig.Muzzle.forward);
            for (int i = 0; i < bones.Length; ++i)
                targets[i].SetPositionAndRotation(bones[i].position, bones[i].rotation * bodyAxes[i]);

            // Apply the game decision after BulletSimulator has delivered its hit.
            // Standing trials have no damage or scripted down transition.
            if (tuned) Drive();
            else
            {
                puppet.angularLimits = stage.Actor.Body.Down;
                puppet.pinWeight = stage.Actor.Body.Down ? 0 : Mathf.MoveTowards(puppet.pinWeight, 1, OfficerTrial.Step * 3);
                puppet.muscleWeight = puppet.pinWeight;
            }
            Physics.SyncTransforms();
            puppet.OnPreSimulate(OfficerTrial.Step, updateAnimator: false);
        }

        public void AfterPhysics()
        {
            puppet.OnPostSimulate();
            for (int i = 0; i < bones.Length; ++i)
                bones[i].SetPositionAndRotation(targets[i].position, targets[i].rotation * Quaternion.Inverse(bodyAxes[i]));

            if (OfficerLab.Pairs) stage.Add("pose", "mapped", point: rig.Muzzle.position, vector: rig.Muzzle.forward);
            if (tuned) Hold();
            Vector3 target = stage.Grip;
            GripBeforeIkCm = Vector3.Distance(wrist.position, target) * 100;
            if (stage.Actor.IsAlive && !stage.Actor.Body.Down && !stage.Actor.Body.Rising)
            {
                grip.IKPosition = target;
                grip.IKRotation = rig.Rifle.rotation * rig.Profile.leftGrip;
                grip.Update();
                if (tuned)
                {
                    for (int i = 0; i < arms.Length; i++)
                    {
                        held[i] = arms[i].localRotation;
                        heldPositions[i] = arms[i].localPosition;
                    }
                    hasHeld = true;
                    previousGrip = new Pose(arms[2].position, rig.Rifle.rotation);
                }
            }
            if (OfficerLab.Pairs)
            {
                if (rifleBody != null)
                {
                    float depth = 0;
                    foreach (var shape in trunk) depth = Mathf.Max(depth, Penetration(rifleShape, shape));
                    stage.Add("pose", "rifle", point: rifleBody.position, vector: rifleBody.rotation * Vector3.forward,
                        angle: Vector3.Angle(rig.Muzzle.forward, rifleBody.rotation * Vector3.forward));
                    stage.Add("clearance", "rifle_trunk", vector: Vector3.up * depth);
                }
                var chest = rig.Bone("Bip01 Spine2");
                stage.Add("pose", "torso", point: chest.position, vector: chest.position - pelvis.position);
                stage.Add("pose", "arms", point: arms[2].position, vector: wrist.position - arms[2].position);
                stage.Add("pose", "drive", point: head.position,
                    vector: new Vector3(puppet.pinWeight, puppet.muscleWeight, puppet.muscleDamper));
            }
            GripAfterIkCm = Vector3.Distance(wrist.position, target) * 100;
            if (!float.IsFinite(GripBeforeIkCm) || !float.IsFinite(GripAfterIkCm) || !float.IsFinite(pelvis.position.y))
                throw new InvalidOperationException($"{stage.Trial.Id} produced a non-finite pose at tick {stage.Tick}.");
        }

        void SaveClipPose()
        {
            for (int i = 0; i < clipBones.Length; ++i)
                clipPose[i] = new Pose(clipBones[i].localPosition, clipBones[i].localRotation);
        }

        static float Penetration(Collider part, Collider obstacle)
        {
            if (!obstacle.gameObject.activeSelf || !part.bounds.Intersects(obstacle.bounds)) return 0;
            return Physics.ComputePenetration(part, part.transform.position, part.transform.rotation,
                obstacle, obstacle.transform.position, obstacle.transform.rotation, out _, out float depth) ? depth : 0;
        }

        void Record(OfficerTrial trial, StringBuilder csv)
        {
            var chest = stage.ChestBody;
            float accepted = 0;
            bool clear = true;
            Vector3 point = Vector3.zero;
            for (int tick = -OfficerTrial.PreRoll; tick <= trial.EndTick; ++tick)
            {
                if (tick == 0)
                {
                    clear = bodies.All(body => Penetration(body.GetComponent<Collider>(), stage.Block) <= .001f);
                    point = chest.transform.TransformPoint(OfficerTrial.LocalPoint);
                }

                stage.Advance();
                if (tick == 0 && trial.Impulse > 0)
                {
                    var impulse = stage.Events.Single(entry => entry.Kind == "impulse" && entry.Detail == "balance");
                    accepted = Vector3.Dot(impulse.Vector, trial.ImpulseVector.normalized);
                    if (Mathf.Abs(accepted - trial.Impulse) > .01f)
                        throw new InvalidOperationException($"{trial.Id} accepted {accepted} of {trial.Impulse} N s.");
                }

                var axis = rig.Muzzle.forward;
                var l = leftFoot.bounds.center;
                var r = rightFoot.bounds.center;
                var hip = pelvis.position;
                float tilt = Vector3.Angle(Vector3.up, head.position - hip);
                csv.AppendLine(FormattableString.Invariant($"{trial.Id},{tick},{stage.ActualPhase:F5},{trial.Impulse:F2},{accepted:F2},{clear},{point.x:F5},{point.y:F5},{point.z:F5},{hip.x:F5},{hip.y:F5},{hip.z:F5},{tilt:F3},{l.x:F5},{l.y:F5},{l.z:F5},{r.x:F5},{r.y:F5},{r.z:F5},{leftFoot.bounds.min.y:F5},{rightFoot.bounds.min.y:F5},{Penetration(leftFoot, stage.Block):F5},{Penetration(rightFoot, stage.Block):F5},{axis.x:F5},{axis.y:F5},{axis.z:F5},{GripBeforeIkCm:F3},{GripAfterIkCm:F3}"));
            }
        }

        public static string RecordBalance()
        {
            var previous = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            var csv = new StringBuilder();
            try
            {
                foreach (var trial in OfficerTrial.All.Where(trial => !trial.Gameplay))
                {
                    var host = new GameObject("I-13 RootMotion balance");
                    try
                    {
                        using var stage = new OfficerLabStage(host.transform);
                        stage.Reset(trial);
                        var candidate = new RootMotionD2Balance(stage);
                        stage.UseMotion(candidate);
                        if (csv.Length == 0)
                        {
                            var rig = stage.Actor.Rig;
                            var animator = rig.GetComponent<Animator>();
                            var clips = new[] { rig.Profile.idle, rig.Profile.walk, rig.Profile.run, rig.Profile.crouch, rig.Profile.aim };
                            if (animator.isHuman || clips.Any(clip => clip == null || clip.humanMotion))
                                throw new InvalidOperationException("Expected the original D2 Generic clip bindings.");
                            csv.AppendLine(FormattableString.Invariant($"I13_RIG bones={rig.Profile.slots.Length} avatar={(animator.avatar != null)} valid={(animator.avatar != null && animator.avatar.isValid)} human={animator.isHuman} generic_clips={clips.Length} muscles={candidate.bodies.Length} mass_kg={stage.Mass:F2} step={OfficerTrial.Step:F8}"));
                            csv.AppendLine("trial,tick,phase,scheduled_ns,accepted_ns,clear,point_x,point_y,point_z,pelvis_x,pelvis_y,pelvis_z,tilt_deg,left_x,left_y,left_z,right_x,right_y,right_z,left_floor_gap,right_floor_gap,left_block_depth,right_block_depth,axis_x,axis_y,axis_z,grip_before_cm,grip_after_cm");
                        }
                        candidate.Record(trial, csv);
                    }
                    finally
                    {
                        Object.DestroyImmediate(host);
                    }
                }
            }
            finally
            {
                Physics.simulationMode = previous;
            }
            return csv.ToString();
        }
    }
}
