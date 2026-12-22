// Standalone host. Read the real native state both before and after the host's Step.
using System;
using System.Linq;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Kvartal.I13
{
    public sealed partial class NativeBody
    {
        [DllImport(A)]
        static extern UIntPtr arsa_world_get_joint_motor_targets(IntPtr world, [Out] float[] data, UIntPtr size);

        static void CheckProbe(bool ok, string message)
        {
            if (!ok) throw new Exception(message);
        }

        static float[] Run(string name, int target = 10, int slot = 10, bool punch = false,
                           float legacy = 0, bool miss = false, bool rejected = false)
        {
            const int seed = 1301;
            using var body = new NativeBody(false, seed);
            var at = body.P[target];
            if (miss) at.y += 3;
            var dir = Vector3.forward;
            var from = at - dir * (punch ? .7f : 3f);
            var initial = body.P[slot];
            var pose = body.raw.ToArray();
            CheckProbe(body.telemetry[11] == 100 && body.telemetry[12] == 0, "dirty reset");
            string status;
            bool accepted;
            if (name == "idle" || (miss && legacy > 0))
            {
                status = "no contact";
                accepted = false;
            }
            else if (legacy > 0)
            {
                status = $"Hit kv_impulse part={body.Part(slot)} Ns={legacy}";
                body.Hit(slot, dir * legacy);
                accepted = true;
            }
            else
            {
                accepted = punch ? body.DuoArsaPunch(slot, from, at, dir, out status)
                                 : body.DuoArsaShot(slot, from, at, dir, out status);
            }
            Console.Error.WriteLine($"{name} seed={seed} pre_step=45 slot={slot} MapA={body.Part(slot)} from=({from}) at=({at}) dir=({dir}) accepted={accepted} {status}");
            CheckProbe(accepted == !rejected, name);
            if (rejected && name != "idle" && legacy == 0)
                CheckProbe(status.Contains(miss ? "miss" : $"mismatch part={body.Part(target)} "), status);
            if (accepted && legacy == 0)
                CheckProbe(status.Contains($"part={body.Part(slot)} ") && (punch || status.EndsWith("hits=1")), status);
            var motors = new float[128];
            var t = body.telemetry;
            bool wound = accepted && !punch && legacy == 0;
            int region = wound ? (slot == 15 ? 1 : 3) : 0;
            for (int step = 0; step <= 60; ++step)
            {
                if (step > 0) body.Step();
                else
                {
                    CheckProbe(arsa_world_get_ragdoll_telemetry(body.w, t, (UIntPtr)16) == (UIntPtr)16, "telemetry");
                    CheckProbe(arsa_world_get_transforms(body.w, body.raw, (UIntPtr)147) == (UIntPtr)119
                               && pose.SequenceEqual(body.raw), "unexpected step");
                    if (wound) CheckProbe(-t[15] < at.z && MathF.Abs(t[13]-at.x) < .0001f, "wrong wound side");
                }
                CheckProbe(arsa_world_get_joint_motor_targets(body.w, motors, (UIntPtr)128) == (UIntPtr)128, "motors");
                int joint = slot switch { 8 => 0, 10 => 1, 14 => 4, 15 => 5, _ => throw new ArgumentException() };
                float scale = motors[joint*8+7];
                CheckProbe(t[11] == (wound ? 78 : 100) && t[12] == region, "health/region");
                if (step == 1) CheckProbe(MathF.Abs(scale - (wound ? 1f-.72f*.58f*.85f : 1f)) < 1e-5f, "damage_scale");
                var delta = body.P[slot] - initial;
                Console.WriteLine($"{name},{step},{slot},{body.Part(slot)},{t[11]},{t[12]},{t[13]},{t[14]},{-t[15]},{scale},{t[7]},{delta},{body.P[16]},{body.P[20]}");
            }
            return body.raw.Concat(t).Concat(motors).ToArray();
        }

        public static void Main()
        {
            Console.WriteLine("case,step,slot,expected_part,hp,region,wound_x,wound_y,wound_z,damage_scale,state,dx,dy,dz,left_x,left_y,left_z,right_x,right_y,right_z");
            var idle = Run("idle", rejected:true);
            var shot = Run("chest");
            Run("chest_old", legacy:7.5f);
            Run("chest_equal_Ns", legacy:38);
            Run("arm", 15, 15);
            Run("arm_old", 15, 15, legacy:7.5f);
            Run("punch", punch:true);
            Run("punch_old", punch:true, legacy:11);
            Run("punch_equal_Ns", punch:true, legacy:140);
            Run("arm_punch", 15, 15, punch:true);
            Run("arm_punch_old", 15, 15, punch:true, legacy:11);
            Run("arm_punch_equal_Ns", 15, 15, punch:true, legacy:140);
            CheckProbe(idle.SequenceEqual(Run("miss", miss:true, rejected:true)), "miss mutated world");
            CheckProbe(idle.SequenceEqual(Run("punch_miss", punch:true, miss:true, rejected:true)), "punch miss");
            CheckProbe(idle.SequenceEqual(Run("miss_old", legacy:7.5f, miss:true, rejected:true)), "old miss");
            CheckProbe(idle.SequenceEqual(Run("wrong_spine", slot:8, rejected:true)), "wrong spine");
            CheckProbe(idle.SequenceEqual(Run("wrong_arm", 15, 14, punch:true, rejected:true)), "wrong arm");
            CheckProbe(idle.SequenceEqual(Run("wrong_forearm", 15, 14, rejected:true)), "same region, wrong bone");
            CheckProbe(shot.SequenceEqual(Run("restart")), "restart failed");
            using var body = new NativeBody(false, 1301);
            var at = body.P[10];
            var d = Vector3.forward;
            CheckProbe(!body.DuoArsaShot(-1, at-d, at, d, out _) && !body.DuoArsaPunch(21, at-d, at, d, out _), "bounds");
            CheckProbe(!body.DuoArsaShot(10, at-d, at, Vector3.zero, out _) &&
                       !body.DuoArsaPunch(10, at-d, at, d*float.NaN, out _) &&
                       !body.DuoArsaShot(10, at+d, at, d, out _), "invalid ray");
            body.Dispose();
            CheckProbe(!body.DuoArsaShot(10, at-d, at, d, out _), "disposed");
            Console.Error.WriteLine("PASS resets, exact parts, side, wound, motor scales, no implicit step, rejected controls, bounds, invalid rays, disposal");
        }
    }
}
