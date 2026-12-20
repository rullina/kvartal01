using Kvartal.DemoReactions;
using UnityEngine;

namespace Kvartal.OfficerImpactLab
{
    // Visual correction only while D2 blends its kinematic bones back to the aiming pose.
    // The two forearms already carry the physical rifle during the fall.
    internal sealed class OfficerRiseGrip
    {
        readonly SwatRig rig;
        readonly Arm left, right;

        public OfficerRiseGrip(SwatRig rig)
        {
            this.rig = rig;
            left = new Arm(rig, "L");
            right = new Arm(rig, "R");
        }

        public void Apply()
        {
            var rifle = rig.Rifle;
            var profile = rig.Profile;
            // Keep the stock barrel direction. If the fore-end is out of reach, pull
            // the weapon back with the dominant hand before bending the support arm.
            Vector3 target = rifle.TransformPoint(profile.leftWrist);
            Vector3 shift = left.Reachable(target) - target;
            if (shift.sqrMagnitude > 1e-10f)
                right.Solve(right.Hand.position + shift, right.Hand.rotation);
            left.Solve(rifle.TransformPoint(profile.leftWrist), rifle.rotation * profile.leftGrip);
        }

        sealed class Arm
        {
            readonly Transform shoulder, elbow;
            public readonly Transform Hand;

            public Arm(SwatRig rig, string side)
            {
                string prefix = "Bip01 " + side + " ";
                shoulder = rig.Bone(prefix + "UpperArm");
                elbow = rig.Bone(prefix + "Forearm");
                Hand = rig.Bone(prefix + "Hand");
            }

            public Vector3 Reachable(Vector3 target)
            {
                float reach = Vector3.Distance(shoulder.position, elbow.position)
                            + Vector3.Distance(elbow.position, Hand.position);
                return shoulder.position + Vector3.ClampMagnitude(target - shoulder.position, reach - .001f);
            }

            public void Solve(Vector3 target, Quaternion orientation)
            {
                Vector3 upper = elbow.position - shoulder.position;
                Vector3 forearm = Hand.position - elbow.position;
                Vector3 axis = (target - shoulder.position).normalized;
                if (axis == Vector3.zero) return;
                float a = upper.magnitude, b = forearm.magnitude;
                float distance = Mathf.Clamp(Vector3.Distance(shoulder.position, target),
                    Mathf.Abs(a - b) + .001f, a + b - .001f);
                // Stay on the current bend side, including when the body is on its back.
                Vector3 pole = Vector3.ProjectOnPlane(upper, axis);
                if (pole.sqrMagnitude < 1e-8f) pole = Vector3.ProjectOnPlane(-forearm, axis);
                if (pole.sqrMagnitude < 1e-8f) pole = Vector3.Cross(axis,
                    Mathf.Abs(axis.y) < .9f ? Vector3.up : Vector3.right);
                float along = (a * a - b * b + distance * distance) / (2 * distance);
                var bend = axis * along + pole.normalized * Mathf.Sqrt(Mathf.Max(0, a * a - along * along));
                shoulder.rotation = Quaternion.FromToRotation(upper, bend) * shoulder.rotation;
                elbow.rotation = Quaternion.FromToRotation(Hand.position - elbow.position,
                    axis * distance - bend) * elbow.rotation;
                Hand.rotation = orientation;
            }
        }
    }
}
