using UnityEngine;

namespace Kvartal.I13
{
    public partial class Bench
    {
        // The 1.78 m profile has shoulder/elbow offsets of 15 cm (ARSA skeleton.rs).
        // Keep Officer’s native hand target for the forearm.
        // Only rotate the chain. No panel geometry or feedback to the solver.
        void P7ArsaPose(float elapsed)
        {
            float weight = Mathf.SmoothStep(0, 1, elapsed / .1f);
            for (int arm = 14; arm <= 18; arm += 4)
            {
                var upper = body.Q[arm] * Vector3.up * .15f;
                var shoulder = origin + body.P[arm] + upper;
                var elbow = origin + body.P[arm] - upper;
                var hand = origin + body.P[arm + 2];
                var bones = rig.Bone;
                var clavicleIK = bones[arm - 1].rotation;
                var upperIK = bones[arm].rotation;
                var lowerIK = bones[arm + 1].rotation;

                AimAt(arm - 1, shoulder);
                AimAt(arm, elbow);
                AimAt(arm + 1, hand);
                var upperGoal = bones[arm].rotation;
                var lowerGoal = bones[arm + 1].rotation;
                bones[arm - 1].rotation = Quaternion.Slerp(clavicleIK, bones[arm - 1].rotation, weight);
                bones[arm].rotation = Quaternion.Slerp(upperIK, upperGoal, weight);
                bones[arm + 1].rotation = Quaternion.Slerp(lowerIK, lowerGoal, weight);
                for (int i = arm; i <= arm + 2; i++)
                {
                    rig.Pos[i] = i == arm + 2 ? bones[i].position :
                        (bones[i].position + bones[i + 1].position) * .5f;
                    rig.targets[i].transform.position = rig.Pos[i];
                }
            }

            void AimAt(int i, Vector3 goal)
            {
                var joint = rig.Bone[i];
                var from = rig.Bone[i + 1].position - joint.position;
                var to = goal - joint.position;
                if (to.sqrMagnitude > 1e-6f && from.sqrMagnitude > 1e-6f)
                    joint.rotation = Quaternion.FromToRotation(from, to) * joint.rotation;
            }
        }

        readonly bool p7ArsaPose = Arg("-p7ArsaPose");
        int p7ArsaFrame = -1;
        NativeBody p7ArsaBody;
        void LateUpdate()
        {
            if (p7ArsaPose && !auto && movingCar && !sdk && scene == 2 && contact >= 0 && error == null)
            {
                // A paused or slow replay may render the same simulation tick repeatedly.
                if (p7ArsaBody == body && p7ArsaFrame == frame) return;
                p7ArsaFrame = frame;
                p7ArsaBody = body;
                P7ArsaPose((frame - contact) * dt);
            }
        }
    }
}
