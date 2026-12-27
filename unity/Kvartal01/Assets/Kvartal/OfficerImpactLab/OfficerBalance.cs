using System;
using System.Collections.Generic;
using Kvartal.DemoReactions;
using UnityEngine;

namespace Kvartal.OfficerImpactLab
{
    // Only installed for the lab's active B50. SwatBody still owns damage, momentum,
    // the 14 dynamic bodies, the skin and the handoff into the normal get-up.
    internal sealed class OfficerBalance : IDisposable
    {
        readonly SwatRig rig;
        readonly Rigidbody[] parts;
        readonly Rigidbody rifle, chest, pelvis, rearFoot;
        readonly List<Muscle> muscles = new List<Muscle>();
        readonly Transform weapon, right, left;
        readonly Pose grip;
        readonly GameObject gun;
        readonly OfficerLabStage stage;
        Vector3 support;
        int count;
        readonly Quaternion upright;
        float load;
        int age;

        // The stock angular reference is the bind pose. Projecting an aiming elbow
        // onto its bind hinge causes a large first-step correction. Keep the stock
        // linear linkage, but centre the angular constraints on the actual hit pose.
        sealed class Muscle
        {
            readonly ConfigurableJoint stock, motor;
            readonly ConfigurableJointMotion x, y, z;
            readonly Vector3 anchor;
            readonly JointProjectionMode projection;
            readonly float stiffness, damping, torque;
            readonly bool arm;

            public Muscle(Rigidbody segment)
            {
                stock = segment.GetComponent<ConfigurableJoint>();
                var parent = stock.connectedBody;
                x = stock.angularXMotion;
                y = stock.angularYMotion;
                z = stock.angularZMotion;
                anchor = stock.connectedAnchor;
                projection = stock.projectionMode;
                stock.projectionMode = JointProjectionMode.None;
                stock.angularXMotion = stock.angularYMotion = stock.angularZMotion = ConfigurableJointMotion.Free;
                stock.connectedAnchor = parent.transform.InverseTransformPoint(segment.position);

                motor = segment.gameObject.AddComponent<ConfigurableJoint>();
                motor.connectedBody = parent;
                motor.rotationDriveMode = RotationDriveMode.Slerp;
                arm = segment.name.EndsWith("Arm") || segment.name.EndsWith("Forearm");
                bool hinge = y == ConfigurableJointMotion.Locked;
                bool leg = segment.name.EndsWith("Thigh") || segment.name.EndsWith("Calf");
                float cone = hinge ? 9 : arm || leg ? 68 : 26;
                motor.angularXMotion = motor.angularYMotion = motor.angularZMotion = ConfigurableJointMotion.Limited;
                motor.lowAngularXLimit = new SoftJointLimit { limit = hinge ? (arm ? -95 : -110) : -cone };
                motor.highAngularXLimit = new SoftJointLimit { limit = hinge ? (arm ? 75 : 35) : cone };
                motor.angularYLimit = motor.angularZLimit = new SoftJointLimit { limit = cone };
                stiffness = arm ? 125 : leg ? 490 : 360;
                damping = arm ? 10 : leg ? 38 : 30;
                torque = arm ? 45 : leg ? 140 : 110;
            }

            public void Drive(float strength, float hold)
            {
                float gain = arm ? hold : strength;
                motor.slerpDrive = new JointDrive
                {
                    positionSpring = stiffness * gain,
                    positionDamper = damping * Mathf.Sqrt(gain),
                    maximumForce = torque * gain
                };
            }

            public void Restore()
            {
                motor.slerpDrive = default;
                motor.angularXMotion = motor.angularYMotion = motor.angularZMotion = ConfigurableJointMotion.Free;
                OfficerLabStage.Release(motor);
                stock.connectedAnchor = anchor;
                stock.angularXMotion = x;
                stock.angularYMotion = y;
                stock.angularZMotion = z;
                stock.projectionMode = projection;
            }
        }

        public OfficerBalance(OfficerLabStage stage, Rigidbody[] parts)
        {
            this.stage = stage;
            this.parts = parts;
            rig = stage.Actor.Rig;
            chest = stage.ChestBody;
            pelvis = Find("Pelvis");
            rearFoot = Find("R Foot");
            upright = chest.rotation;
            weapon = rig.Rifle;
            left = rig.Bone("Bip01 L Hand");
            right = rig.Bone("Bip01 R Hand");
            grip = new Pose(weapon.localPosition, weapon.localRotation);
            foreach (var rb in parts)
                if (rb != pelvis) muscles.Add(new Muscle(rb));

            gun = new GameObject("I-13 Rifle") { layer = chest.gameObject.layer };
            // Recovery must ignore this officer's held gear but keep checking the obstacle and other actors.
            gun.transform.SetParent(stage.Actor.transform, true);
            gun.transform.SetPositionAndRotation(weapon.position, weapon.rotation);
            var shape = gun.AddComponent<BoxCollider>();
            shape.center = new Vector3(0, -.025f, .17f);
            shape.size = new Vector3(.074f, .115f, .9f);
            rifle = gun.AddComponent<Rigidbody>();
            stage.Listen(shape);
            rifle.mass = 3.2f;
            rifle.solverIterations = chest.solverIterations;
            rifle.solverVelocityIterations = chest.solverVelocityIterations;
            rifle.includeLayers = chest.includeLayers;
            rifle.excludeLayers = chest.excludeLayers;
            rifle.linearVelocity = chest.GetPointVelocity(rifle.worldCenterOfMass);
            rifle.angularVelocity = chest.angularVelocity;
            Attach(Find("L Forearm"), rig.Profile.leftWrist);
            Attach(Find("R Forearm"), rig.Profile.rightWrist);
            var stock = gun.AddComponent<ConfigurableJoint>();
            stock.connectedBody = chest;
            stock.rotationDriveMode = RotationDriveMode.Slerp;
            stock.slerpDrive = new JointDrive { positionSpring = 58, positionDamper = 6, maximumForce = 17 };
        }

        Rigidbody Find(string bone) => Array.Find(parts, rb => rb.name == "D2 Bip01 " + bone);

        void Attach(Rigidbody arm, Vector3 point)
        {
            var joint = gun.AddComponent<ConfigurableJoint>();
            joint.connectedBody = arm;
            joint.autoConfigureConnectedAnchor = false;
            joint.anchor = point;
            joint.connectedAnchor = arm.transform.InverseTransformPoint(gun.transform.TransformPoint(point));
            joint.xMotion = joint.yMotion = joint.zMotion = ConfigurableJointMotion.Locked;
        }

        // SwatBody samples the previous simulation at Actor.Tick. Show the matching
        // weapon state and orient the palms, without moving either wrist by IK.
        public void PoseWeapon()
        {
            right.rotation = rifle.rotation * rig.Profile.rightGrip;
            left.rotation = rifle.rotation * rig.Profile.leftGrip;
            weapon.SetPositionAndRotation(rifle.position, rifle.rotation);
        }

        public void BeforeActor() => weapon.SetLocalPositionAndRotation(grip.position, grip.rotation);

        public void Contact(string part, ContactPoint c, bool block)
        {
            if (block)
            {
                stage.Add("contact", "block", part, point: c.point, vector: c.normal);
                if (c.normal.y > .45f) load = 1;
            }
            if (c.normal.y > .45f && (part.EndsWith("Foot") || block))
            {
                support += c.point;
                count++;
            }
        }

        public void Drive()
        {
            float t = age++ * OfficerTrial.Step;
            Vector3 com = rifle.worldCenterOfMass * rifle.mass;
            Vector3 momentum = rifle.linearVelocity * rifle.mass;
            foreach (var rb in parts)
            {
                com += rb.worldCenterOfMass * rb.mass;
                momentum += rb.linearVelocity * rb.mass;
            }
            float total = stage.Mass + rifle.mass;
            com /= total;
            Vector3 predicted = com + momentum / total * .22f;
            load = Mathf.MoveTowards(load, 0, OfficerTrial.Step * 6);
            var error = count == 0 ? Vector3.zero : Vector3.ProjectOnPlane(predicted - support / count, Vector3.up);
            float reach = Mathf.InverseLerp(.11f, .44f, error.magnitude);
            float stability = count > 0 ? (1 - reach) * Mathf.InverseLerp(.48f, .8f, pelvis.position.y) : 0;
            float fatigue = Mathf.Max(stability, Mathf.SmoothStep(1, 0, Mathf.InverseLerp(.26f, 1.02f, t)));
            float effort = fatigue * (1 - .55f * reach) * (count > 0 || age <= 2 ? 1 : .44f);
            float hold = Mathf.SmoothStep(1, 0, Mathf.InverseLerp(.38f, 1.3f, t));
            foreach (var muscle in muscles) muscle.Drive(effort, Mathf.Max(hold, load * fatigue));
            // Unload the rear boot when momentum carries the centre beyond the
            // planted feet. Pull it under the projected mass, reacting against
            // the pelvis. No scripted foot placement or change of root position.
            if (count > 0 && reach > 0 && pelvis.position.y > .5f && load <= 0)
            {
                var target = predicted + stage.Actor.transform.right * .15f;
                target.y = .065f + .105f * reach;
                var force = Vector3.ClampMagnitude((target - rearFoot.worldCenterOfMass) * 520
                    - rearFoot.linearVelocity * 48, 260) * effort * reach;
                rearFoot.AddForce(force);
                pelvis.AddForce(-force);
            }
            support = Vector3.zero;
            count = 0;
            if (effort <= 0 || age == 1) return;
            // Counter-rotate the trunk against the hips. Ground friction and weight
            // determine whether the feet can carry this correction.
            var lean = Vector3.Cross(chest.rotation * Vector3.up, upright * Vector3.up);
            var torque = Vector3.ClampMagnitude(lean * 240 - Vector3.Cross(Vector3.up, error) * 175
                - chest.angularVelocity * 18, 95) * effort;
            chest.AddTorque(torque);
            pelvis.AddTorque(-torque);
        }

        public void Dispose()
        {
            BeforeActor();
            gun.SetActive(false);
            OfficerLabStage.Release(gun);
            foreach (var muscle in muscles) muscle.Restore();
        }
    }
}
