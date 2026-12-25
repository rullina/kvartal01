using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Kvartal.I13
{
    public sealed partial class NativeBody
    {
        [DllImport(B)] static extern int nm_agent_nearest_part(IntPtr agent, float[] at);
        [DllImport(B)] static extern int nm_agent_apply_push(IntPtr agent, float[] at, float[] impulse);
        [DllImport(B)] static extern int nm_agent_task_shot(IntPtr agent, IntPtr world,
            [MarshalAs(UnmanagedType.LPUTF8Str)] string set, int part, float[] at, float[] dir, float health);
        [DllImport(B)] static extern int nm_agent_task_melee_hit(IntPtr agent, IntPtr world,
            float[] at, float[] impulse, float[] head, int passive);

        // ClickToFight keeps health on the host. A new NativeBody resets it.
        float duoHealth = 200f;
        const float ShotPush = 40f, ShotDamage = 40f, PunchImpulse = 30f;

        public bool DuoOpenShot(int slot, Vector3 from, Vector3 at, Vector3 dir, out string status)
            => DuoContact(true, slot, from, at, dir, out status);

        public bool DuoOpenPunch(int slot, Vector3 from, Vector3 at, Vector3 dir, out string status)
            => DuoContact(false, slot, from, at, dir, out status);

        static float[] DuoAxes(Vector3 v) => new[] { v.x, v.z, v.y };

        bool DuoContact(bool shot, int slot, Vector3 from, Vector3 at, Vector3 dir, out string status)
        {
            if (!open) { status = "Open only"; return false; }
            if (a == IntPtr.Zero || w == IntPtr.Zero) { status = "Open disposed"; return false; }
            if ((uint)slot >= P.Length) { status = $"invalid slot={slot}"; return false; }
            if (!(at.sqrMagnitude < float.PositiveInfinity && from.sqrMagnitude < float.PositiveInfinity &&
                  Mathf.Abs(dir.sqrMagnitude - 1f) < .001f))
            {
                status = "invalid position or non-unit direction";
                return false;
            }

            bool pushed = false;
            try
            {
                var point = DuoAxes(at);
                // Both SDK pushes select the nearest capsule, even for an explicit shot part.
                int part = nm_agent_nearest_part(a, point);
                if (part < 0) return DuoError("nearest", part, out status);
                if (part != slot) { status = $"mismatch slot={slot} part={part}"; return false; }

                if (shot)
                {
                    // The SDK's shot task needs the bullet push. Do not add a second Hit.
                    var direction = DuoAxes(dir);
                    var impulse = new[] { direction[0] * ShotPush, direction[1] * ShotPush, direction[2] * ShotPush };
                    int push = nm_agent_apply_push(a, point, impulse);
                    if (push != 0) return DuoError("push", push, out status);
                    pushed = true;
                    float health = Mathf.Max(0, duoHealth - ShotDamage);
                    int rc = nm_agent_task_shot(a, w, "POWERFUL_WEAPON", part, point, direction, health);
                    if (rc != 0) return DuoError($"shot part={part} push=0", rc, out status);
                    duoHealth = health;
                    status = $"shot part={part} push={push} rc={rc} hpIn={health}";
                }
                else
                {
                    // Melee includes its own push and chooses flinch or balance.
                    int rc = nm_agent_task_melee_hit(a, w, point, DuoAxes(dir * PunchImpulse), DuoAxes(from), 0);
                    if (rc != 0) return DuoError($"melee part={part}", rc, out status);
                    status = $"melee part={part} rc={rc}";
                }
                return true;
            }
            catch (Exception e) when (e is EntryPointNotFoundException || e is DllNotFoundException ||
                                      e is BadImageFormatException)
            {
                status = $"Open unavailable (pushed={pushed}): {e.Message}";
                return false;
            }
        }

        static bool DuoError(string operation, int code, out string status)
        {
            var error = new byte[1024];
            nm_last_error(error, error.Length);
            status = $"{operation} rc={code} {System.Text.Encoding.UTF8.GetString(error).TrimEnd('\0')}";
            return false;
        }
    }
}
