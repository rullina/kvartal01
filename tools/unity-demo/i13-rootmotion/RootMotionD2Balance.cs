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
        public float GripBeforeIkCm { get; private set; }
        public float GripAfterIkCm { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            if (Environment.GetCommandLineArgs().Contains("-kvOfficerRootMotion"))
                OfficerLab.MotionFactory = lab => new RootMotionD2Balance(lab);
        }

        RootMotionD2Balance(OfficerLabStage stage)
        {
            this.stage = stage;
            rig = stage.Actor.Rig;
            clipBones = rig.Skins[0].bones;
            clipPose = new Pose[clipBones.Length];
            SaveClipPose();
            bodies = stage.Actor.GetComponentsInChildren<SwatSegment>()
                .Select(segment => segment.GetComponent<Rigidbody>()).ToArray();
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

            puppet.Start();
            puppet.enabled = false;
            if (!puppet.initiated || !puppet.isActive || bodies.Any(body => body.isKinematic))
                throw new InvalidOperationException("PuppetMaster did not activate all D2 segments.");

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
            // The mapped skin and the IK hand never become inputs to the next clip sample.
            for (int i = 0; i < clipBones.Length; ++i)
                clipBones[i].SetLocalPositionAndRotation(clipPose[i].position, clipPose[i].rotation);
        }

        public void BeforePhysics()
        {
            SaveClipPose();
            for (int i = 0; i < bones.Length; ++i)
                targets[i].SetPositionAndRotation(bones[i].position, bones[i].rotation * bodyAxes[i]);

            // Apply the game decision after BulletSimulator has delivered its hit.
            // Standing trials have no damage or scripted down transition.
            puppet.angularLimits = stage.Actor.Body.Down;
            puppet.pinWeight = stage.Actor.Body.Down ? 0 : Mathf.MoveTowards(puppet.pinWeight, 1, OfficerTrial.Step * 3);
            puppet.muscleWeight = puppet.pinWeight;
            Physics.SyncTransforms();
            puppet.OnPreSimulate(OfficerTrial.Step, updateAnimator: false);
        }

        public void AfterPhysics()
        {
            puppet.OnPostSimulate();
            for (int i = 0; i < bones.Length; ++i)
                bones[i].SetPositionAndRotation(targets[i].position, targets[i].rotation * Quaternion.Inverse(bodyAxes[i]));

            Vector3 target = stage.Grip;
            GripBeforeIkCm = Vector3.Distance(wrist.position, target) * 100;
            if (stage.Actor.IsAlive && !stage.Actor.Body.Down && !stage.Actor.Body.Rising)
            {
                grip.IKPosition = target;
                grip.IKRotation = rig.Rifle.rotation * rig.Profile.leftGrip;
                grip.Update();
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
