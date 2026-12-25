#if !I13_PORTABLE
using System;
using Kvartal.Contracts;
using Kvartal.DemoPistol;
using Kvartal.Vehicles.Pilot;
using UnityEngine;

namespace Kvartal.I13
{
    [DefaultExecutionOrder(120)]
    public sealed partial class DuoSession : MonoBehaviour
    {
        static bool Flag(string flag) => Array.IndexOf(Environment.GetCommandLineArgs(), flag) >= 0;
        public static bool Requested => Flag("-kvDuo") && !Flag("-kvI13");
        bool probe;
        DuoFighter arsa, open;
        Vector3 left, right;
        bool swap;
        Rigidbody car;
        NivaPilotCar vehicle;
        readonly DuoDrive drive = new DuoDrive();
        DuoDrive.Sample replay;
        bool drawReplay;
        NivaPilot pilot;
        Camera view;
        D1Session gun;
        float originalStep;
        int tick;

        public void Install(Transform courtyard, Camera view, D1Session gun, NivaPilot pilot)
        {
            probe = Flag("-duoCheck");
            traceInput = Flag("-duoTrace");
            originalStep = Time.fixedDeltaTime;
            try
            {
                this.pilot = pilot;
                this.view = view;
                this.gun = gun;
                DuoYard.Install(courtyard, out left, out right);
                vehicle = FindFirstObjectByType<NivaPilotCar>();
                car = vehicle.GetComponent<Rigidbody>();
                Time.fixedDeltaTime = NativeBody.Dt;
                BindControls();
                ResetPair();
                Debug.Log($"DUO START {left} {right} car={car.position}");
            }
            catch (Exception error) { Fail(error); }
        }

        void ResetPair()
        {
            drive.Stop();
            drawReplay = false;
            Release();
            arsa = new DuoFighter(false, swap ? right : left, Shot);
            open = new DuoFighter(true, swap ? left : right, Shot);
            Rebind();
            Physics.SyncTransforms();
        }

        void FixedUpdate()
        {
            try
            {
                if (probe) TestPath();
                if (probe && tick == 8) Command("shot",1);
                if (probe && tick == 28) Command("punch",1);
                if (probe && tick == 46) { Command("arsa.strength",.8f); Command("open.strength",1.2f); }
                if (probe && tick == 54) { Command("defaults",1); ResetPair(); }
                drawReplay = drive.Playing;
                if (drawReplay)
                {
                    replay = drive.Next();
                    arsa.Step(replay.Shift(arsa.Spawn));
                    open.Step(replay.Shift(open.Spawn));
                }
                else
                {
                    bool record = !probe && (pilot.IsDriving || drive.Recording);
                    var current = new DuoDrive.Sample(new Pose(car.position, car.rotation),
                        car.linearVelocity, car.angularVelocity, car.worldCenterOfMass,
                        record ? new DuoDrive.Wheels(vehicle) : default);
                    if (record) drive.Observe(current,left,right);
                    arsa.Step(current);
                    open.Step(current);
                }
                tick++;
                if (probe) CheckPair();
            }
            catch (Exception error) { Fail(error); }
        }

        // Exercise the real replay code with a known 30 km/h path, only under -duoCheck.
        void TestPath()
        {
            if (tick < 55 || tick >= 180) return;
            Vector3 v = Vector3.forward * (30f / 3.6f);
            var p = left + v * ((tick - 93) * NativeBody.Dt);
            drive.Observe(new DuoDrive.Sample(new Pose(p, Quaternion.identity),v,Vector3.zero,p,
                new DuoDrive.Wheels(vehicle)), left,right);
        }

        void CheckPair()
        {
            if (tick == 180)
            {
                if (!drive.Ready || arsa.Rig.Pos[0].x >= open.Rig.Pos[0].x ||
                    arsa.Rig.Pos[0].y < .5f || open.Rig.Pos[0].y < .5f)
                    throw new InvalidOperationException("Invalid starting poses or missing recording");
                CheckRig(arsa);
                CheckRig(open);
                Debug.Log($"DUO STAND tick={tick} arsa={arsa.Rig.Pos[0]} open={open.Rig.Pos[0]}");
                swap = true;
                ResetPair();
                drive.Replay();
            }
            if (tick != 250) return;
            var a = arsa.Rig.Pos[0] - arsa.Spawn;
            var b = open.Rig.Pos[0] - open.Spawn;
            if (arsa.Spawn != right || open.Spawn != left || a.z < .15f || b.z < .15f)
                throw new InvalidOperationException($"Invalid swap or car response {a} {b}");
            Debug.Log($"DUO OK tick={tick} arsa={a} open={b}");
            Application.Quit(0);
            enabled = false;
        }

        static void CheckRig(DuoFighter fighter)
        {
            var rig = fighter.Rig;
            // Both D2s face -Z. The left shoulder must be on the +X side of the rig.
            if (rig.Bone[14].position.x <= rig.Bone[18].position.x)
                throw new InvalidOperationException("Mirrored D2 " + fighter.Body.Name);
            for (int arm = 14; arm <= 18; arm += 4)
            {
                float wrist = Vector3.Distance(rig.Bone[arm+2].position, rig.Pos[arm+2]);
                var mid = (rig.Bone[arm].position + rig.Bone[arm+1].position) * .5f;
                float upper = Vector3.Distance(mid, rig.Pos[arm]);
                Debug.Log($"DUO RIG engine={fighter.Body.Name} arm={arm} upper={upper:F3} wrist={wrist:F3}");
                // The hand target is at the centre of the palm, not on the wrist joint.
                if (!(wrist < .13f && upper < .09f))
                    throw new InvalidOperationException("D2 arm outside native pose " + fighter.Body.Name);
            }
        }

        void Fail(Exception error)
        {
            Debug.LogError("DUO FAILED " + error);
            enabled = false;
            if (probe) Application.Quit(2);
        }

        void Release()
        {
            arsa?.Dispose(); arsa = null;
            open?.Dispose(); open = null;
        }

        void OnDisable()
        {
            Release();
            ReleaseControls();
            if (originalStep > 0) Time.fixedDeltaTime = originalStep;
        }
    }
}
#endif
