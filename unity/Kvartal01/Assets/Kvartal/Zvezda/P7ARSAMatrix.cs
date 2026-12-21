using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Kvartal.I13
{
    public partial class Bench
    {
        // Standalone command. Keep the regular Tick, BoxCast, ContactGate, Script,
        // chassis and all native substeps. Never mix these rows into cars.csv.
        IEnumerator Start()
        {
            if (!Arg("-p7ArsaMatrix") || auto || error != null || Arg("-probe")) yield break;
            enabled = false;
            auto = true;
            scene = 2;
            side = true;
            Directory.CreateDirectory(Folder);
            samples = new StreamWriter(Stream.Null);
            using (var summary = new StreamWriter(Path.Combine(Folder, "arsa.csv")))
            using (var joints = new StreamWriter(Path.Combine(Folder, "arsa-joints.csv")))
            using (var path = new StreamWriter(Path.Combine(Folder, "arsa-hip.csv")))
            {
                summary.WriteLine("case,seed,mode,contact,kph,hits,steps,changed,display_m,raw_m,slot,frame,sub,raw_slot,raw_frame,raw_sub,end_m,hip_m,fall,ground,recovery,lateral_m,yaw_deg,flags");
                joints.WriteLine("mode,frame,slot,x,y,z");
                path.WriteLine("case,seed,mode,frame,sub,x,y,z");
                var cases = new[] {"direct80","edge80","direct30","pass",
                    "left30","right30","yawL30","yawR30","left80","right80","yawL80","yawR80"};
                var modes = new[] {"baseline","split","moving","pose","panels","linear"};
                foreach (var name in cases)
                for (int s = 1301; s <= 1303; s++)
                foreach (var mode in modes)
                {
                    if ((mode == "panels" || mode == "linear") && name != "direct80") continue;
                    try
                    {
                        P7Run(name, s, mode, summary, path, joints);
                        summary.Flush();
                    }
                    catch (Exception e) { Fail(e); yield break; }
                    yield return null;
                }
            }
            Debug.Log("I13 ARSA MATRIX complete");
            Application.Quit();
        }

        void P7Run(string name, int runSeed, string mode, StreamWriter summary, StreamWriter path, StreamWriter joints)
        {
            bool slowCar = name.EndsWith("30", StringComparison.Ordinal);
            trial = slowCar ? 12 : name == "edge80" ? 11 : name == "pass" ? 13 : 10;
            study = false;
            pair = runSeed - 1300;
            ResetRun(false); // regular seed initialization before selecting the study variant
            study = true;
            pair = mode == "baseline" ? 1 : mode == "split" ? 2 : 3;
            int count = pair == 1 ? 1 : 4;
            var t = car.transform;
            float offset = name.StartsWith("left") ? -.88f : name.StartsWith("right") ? .88f : 0;
            float angle = name.StartsWith("yawL") ? -10 : name.StartsWith("yawR") ? 10 : 0;
            // At 174 m a 10 degree heading starts outside the 44 m road.
            // Rotate the street with the car about the stationary officer.
            var heading = Quaternion.Euler(0, angle, 0);
            transform.rotation = heading;
            if (offset != 0 || angle != 0)
            {
                t.SetPositionAndRotation(heading * t.position + Vector3.right * offset, heading);
            }
            Physics.SyncTransforms();
            var rb = car.GetComponent<Rigidbody>();
            int calls = 0, changes = 0, sub = 0, peakSlot = -1, peakFrame = -1, peakSub = -1;
            int rawSlot = -1, rawFrame = -1, rawSub = -1;
            float display = 0, raw = 0, endDepth = 0;
            float lateral = 0, yawAtHit = 0;
            Pose start = default;
            Vector3 hip = default;
            body.P7ArsaBeforePanel = () =>
            {
                if (sub > 0) Observe(frame);
                sub++;
                hip = body.P[0];
                if (mode == "panels") body.P7ArsaTranslationOnly = Vector3.zero;
                if (mode == "linear") body.P7ArsaTranslationOnly = rb.linearVelocity;
            };
            while (true)
            {
                sub = 0;
                start = new Pose(t.position, t.rotation);
                Tick(Script());
                if (contact >= 0)
                {
                    if (sub != count) throw new InvalidDataException("Unexpected ARSA step count");
                    if (frame == contact + 1)
                    {
                        lateral = t.InverseTransformPoint(Vector3.zero).x;
                        yawAtHit = Mathf.DeltaAngle(0, t.eulerAngles.y);
                    }
                    Observe(frame - 1);
                    if (frame - contact == 240) break;
                }
                else if (t.position.z > 15 || frame >= 1500) break;
            }
            body.P7ArsaBeforePanel = null;
            string recovery = !fell ? "NA" : recovered < 0 ? "not_observed" : recovered.ToString();
            flags = flags.Replace("penetration ", "");
            if (display > .08f) Flag("penetration");
            summary.WriteLine($"{name},{seed},{mode},{contact},{impactSpeed:F2},{hits},{calls},{changes},{display:F6},{raw:F6},{peakSlot},{peakFrame},{peakSub},{rawSlot},{rawFrame},{rawSub},{endDepth:F6},{peak:F4},{fell},{ground},{recovery},{lateral:F4},{yawAtHit:F3},{flags.Trim()}");

            void Observe(int f)
            {
                calls++;
                if (!hip.Equals(body.P[0])) changes++;
                float u = (float)sub / count;
                var pos = sub == count ? t.position : Vector3.Lerp(start.position, t.position, u);
                var inv = Quaternion.Inverse(sub == count ? t.rotation : Quaternion.Slerp(start.rotation, t.rotation, u));
                var p = rig.Pos[0];
                path.WriteLine($"{name},{seed},{mode},{f},{sub},{p.x:R},{p.y:R},{p.z:R}");
                var ik = rig.Pos[14];
                if (mode == "pose") P7ArsaPose((f - contact + u) * dt);
                for (int i = 0; i < rig.Pos.Length; i++)
                {
                    if (name == "direct80" && seed == 1301 && sub == count && (mode == "pose" || mode == "moving"))
                    {
                        var joint = rig.Bone[i].position;
                        joints.WriteLine($"{mode},{f},{i},{joint.x:R},{joint.y:R},{joint.z:R}");
                    }
                    var native = origin + body.RawPoint(i);
                    float a = CarDepth(inv * (rig.Pos[i] - pos));
                    float b = CarDepth(inv * (native - pos));
                    if (a > display) { display = a; peakSlot = i; peakFrame = f; peakSub = sub; }
                    if (sub == count) endDepth = Mathf.Max(a, endDepth);
                    if (b > raw) { raw = b; rawSlot = i; rawFrame = f; rawSub = sub; }
                    if (mode == "pose" && name == "direct80" && seed == 1301 && i == 14 && f == 741 && sub == 3)
                        Debug.Log($"I13 ARSA shoulder raw={b:F6} IK={CarDepth(inv * (ik - pos)):F6} pose={a:F6} raw_xyz={native:F5} ik_xyz={ik:F5} pose_xyz={rig.Pos[i]:F5}");
                }
            }
        }
    }
}
