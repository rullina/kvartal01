using System;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Kvartal.OfficerImpactLab
{
    internal sealed class OfficerLabFiles : IDisposable
    {
        public static readonly int CaptureStride = OfficerLab.Pairs ? 2 : 4;
        public static readonly int CaptureFps = 60 / CaptureStride;
        readonly StreamWriter inputs, frames, events, checks;
        public readonly string Folder;
        readonly string variant;

        public OfficerLabFiles(string folder, string variant)
        {
            this.variant = variant;
            Folder = Path.GetFullPath(folder);
            if (File.Exists(Path.Combine(Folder, "inputs.csv")))
                Folder = Path.Combine(Folder, DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-ffff", CultureInfo.InvariantCulture));
            Directory.CreateDirectory(Folder);
            inputs = Open("inputs.csv", "id,variant,method,control,pose,phase_requested,phase_actual,side,block,holdout,impulse_ns,damage,hit_ticks,rehit_on_rise,end_tick");
            frames = Open("frames.csv", "id,tick,mode,hp,dynamic,hits,marks,rounds,aim,crouch,speed,grip_required," +
                "left_gap_m,right_gap_m,left_depth_m,right_depth_m,left_ground,right_ground,left_block,right_block," +
                "grip_before_ik_cm,grip_after_ik_cm," +
                Columns("root", "pelvis", "physical_pelvis", "left", "right", "wrist", "grip", "muzzle", "axis", "right_wrist", "right_grip") + ",rise_ik,left_gap_before_ik_m");
            events = Open("events.csv", "id,tick,kind,detail,part,damage,hp,angle_deg,flag," + Columns("point", "vector"));
            checks = Open("checks.csv", "id,passed,value");
        }

        static string Columns(params string[] names) =>
            string.Join(",", names.SelectMany(name => new[] { name + "_x", name + "_y", name + "_z" }));

        StreamWriter Open(string name, string header)
        {
            var writer = new StreamWriter(Path.Combine(Folder, name), false);
            writer.WriteLine(header);
            return writer;
        }

        public void Input(OfficerLabStage stage)
        {
            var trial = stage.Trial;
            Row(inputs, trial.Id, stage.Active ? "D2-active" : variant, trial.Gameplay ? "B" : "A", trial.Control,
                trial.Walk ? "walk" : "aim", trial.Phase, stage.ActualPhase, trial.Side,
                trial.Blocked, trial.Holdout, trial.Impulse, trial.Damage,
                string.Join(" ", trial.HitTicks), trial.RepeatOnRise, trial.EndTick);
        }

        public void Sample(string id, OfficerLabStage.Frame f) =>
            Row(frames, id, f.Tick, f.Mode, f.Hp, f.Dynamic, f.Hits, f.Marks, f.Rounds, f.Aim, f.Crouch, f.Speed,
                f.GripRequired, f.LeftGap, f.RightGap, f.LeftDepth, f.RightDepth, f.LeftGround, f.RightGround,
                f.LeftBlock, f.RightBlock, f.GripBeforeIkCm, f.GripAfterIkCm, f.Root, f.Pelvis, f.PhysicalPelvis, f.LeftFoot, f.RightFoot,
                f.Wrist, f.Grip, f.Muzzle, f.Axis, f.RightWrist, f.RightGrip, f.RiseIK, f.RawLeftGap);

        public void RecordEvents(OfficerLabStage stage)
        {
            foreach (var e in stage.Events)
                Row(events, stage.Trial.Id, e.Tick, e.Kind, e.Detail, e.Part, e.Damage, e.Hp, e.Angle, e.Flag,
                    e.Point, e.Vector);
            foreach (var writer in new[] { inputs, frames, events }) writer.Flush();
        }

        public void Check(string id, bool ok, string detail)
        {
            Row(checks, id, ok, detail);
            checks.Flush();
        }

        static void Row(TextWriter writer, params object[] fields) =>
            writer.WriteLine(string.Join(",", fields.Select(Csv)));

        static string Csv(object value)
        {
            if (value is Vector3 v) return FormattableString.Invariant($"{v.x:R},{v.y:R},{v.z:R}");
            if (value is bool b) return b ? "1" : "0";
            if (value is IFormattable f) return f.ToString(null, CultureInfo.InvariantCulture);
            string s = (string)value;
            return s.IndexOfAny(new[] { ',', '"', '\r', '\n' }) < 0 ? s : "\"" + s.Replace("\"", "\"\"") + "\"";
        }

        public void RigAndSettings(OfficerLabStage stage, OfficerLabView view, string source, int? fps = null, bool fullB50 = false)
        {
            var rig = stage.Actor.Rig;
            var p = rig.Profile;
            var avatar = rig.GetComponent<Animator>().avatar;
            var clips = new[] { p.idle, p.walk, p.run, p.crouch, p.aim };
            var settings = new Settings
            {
                source = source,
                unity = Application.unityVersion,
                os = SystemInfo.operatingSystem,
                cpu = SystemInfo.processorType,
                gpu = SystemInfo.graphicsDeviceName,
                graphics = SystemInfo.graphicsDeviceType.ToString(),
                resolution = $"{Screen.width} × {Screen.height}",
                rig = p.name,
                rifle = rig.Rifle.name,
                bones = p.names,
                slots = p.slots,
                skinBindPoses = p.body.bindposeCount,
                avatar = avatar != null ? avatar.name : "absent",
                avatarValidity = avatar != null ? avatar.isValid.ToString() : "n/a",
                avatarHuman = avatar != null ? avatar.isHuman.ToString() : "n/a",
                clips = clips.Select(clip => clip.name).ToArray(),
                clipLengths = clips.Select(clip => clip.length).ToArray(),
                clipHuman = clips.Select(clip => clip.humanMotion).ToArray(),
                walkStride = p.walkStride,
                bodyMass = stage.Mass,
                chestMass = stage.ChestBody.mass,
                segmentCount = stage.Actor.Body.SegmentCount,
                solverPosition = stage.ChestBody.solverIterations,
                solverVelocity = stage.ChestBody.solverVelocityIterations,
                defaultSolverPosition = Physics.defaultSolverIterations,
                defaultSolverVelocity = Physics.defaultSolverVelocityIterations,
                step = OfficerTrial.Step,
                floorDynamicFriction = stage.Floor.sharedMaterial.dynamicFriction,
                floorStaticFriction = stage.Floor.sharedMaterial.staticFriction,
                frictionCombine = stage.Floor.sharedMaterial.frictionCombine.ToString(),
                physicsGravity = Physics.gravity,
                pointChestLocal = OfficerTrial.LocalPoint,
                blockSize = stage.Block.size,
                blockCenter = stage.Block.transform.position,
                captureFps = fps ?? CaptureFps,
                fullB50 = fullB50,
                captureStartTick = -OfficerTrial.PreRoll,
                player = view.PlayerCamera,
                side = view.SideCamera
            };
            File.WriteAllText(Path.Combine(Folder, "settings.json"), JsonUtility.ToJson(settings, true));
        }

        [Serializable]
        sealed class Settings
        {
            public string source, unity, os, cpu, gpu, graphics, resolution, rig, rifle, avatar,
                avatarValidity, avatarHuman, frictionCombine;
            public string[] bones, slots, clips;
            public bool[] clipHuman;
            public bool fullB50;
            public float[] clipLengths;
            public int skinBindPoses, segmentCount, solverPosition, solverVelocity, defaultSolverPosition,
                defaultSolverVelocity, captureFps, captureStartTick;
            public float walkStride, bodyMass, chestMass, step, floorDynamicFriction, floorStaticFriction;
            public Vector3 pointChestLocal, blockSize, blockCenter, physicsGravity;
            public OfficerLabView.Shot player, side;
        }

        public void Dispose()
        {
            foreach (var writer in new[] { inputs, frames, events, checks }) writer.Dispose();
        }
    }
}
