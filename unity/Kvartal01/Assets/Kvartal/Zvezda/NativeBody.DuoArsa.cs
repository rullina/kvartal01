using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Kvartal.I13
{
    public sealed partial class NativeBody
    {
        // Playground Pistol (9 mm) and punch, in N*s. No implicit Hit on rejection.
        const uint DuoPistol = 0;
        const float DuoPunchStrength = 140f;

        [DllImport(A, CallingConvention = CallingConvention.Cdecl)]
        static extern int kv_duo_arsa_part(IntPtr world, float ox, float oy, float oz,
            float dx, float dy, float dz, uint pistol);

        [DllImport(A, CallingConvention = CallingConvention.Cdecl)]
        static extern int arsa_world_fire_weapon(IntPtr world, float ox, float oy, float oz,
            float dx, float dy, float dz, uint kind);

        [DllImport(A, CallingConvention = CallingConvention.Cdecl)]
        static extern int arsa_world_apply_punch(IntPtr world, float ox, float oy, float oz,
            float dx, float dy, float dz, float strength);

        public bool DuoArsaShot(int slot, Vector3 from, Vector3 at, Vector3 dir, out string status)
            => DuoArsaContact(true, slot, from, at, dir, out status);

        public bool DuoArsaPunch(int slot, Vector3 from, Vector3 at, Vector3 dir, out string status)
            => DuoArsaContact(false, slot, from, at, dir, out status);

        bool DuoArsaContact(bool pistol, int slot, Vector3 from, Vector3 at, Vector3 dir, out string status)
        {
            if (open || w == IntPtr.Zero) { status = "ARSA world unavailable"; return false; }
            if ((uint)slot >= MapA.Length) { status = "invalid Officer slot"; return false; }

            // 'at' belongs to the Unity proxy. Keep the actual incoming ray, even
            // when the proxy surface and ARSA capsule do not coincide.
            float along = Vector3.Dot(at - from, dir);
            if (!float.IsFinite(along) || along < 0 || !(Mathf.Abs(dir.sqrMagnitude - 1f) < .001f))
            {
                status = "invalid contact ray";
                return false;
            }

            // Inverse of RawPoint for this stage. from is already spawn-relative.
            from.z = -from.z;
            dir.z = -dir.z;
            int expected = MapA[slot];
            try
            {
                // Same host thread and unchanged world for both calls. The stock
                // pistol returns a count, so establish the exact bone BEFORE firing.
                int actual = kv_duo_arsa_part(w, from.x, from.y, from.z, dir.x, dir.y, dir.z, pistol ? 1u : 0u);
                if (actual < 0) { status = "ARSA miss"; return false; }
                if (actual != expected)
                {
                    status = $"ARSA mismatch part={actual} expected={expected}";
                    return false;
                }

                if (pistol)
                {
                    int hits = arsa_world_fire_weapon(w, from.x, from.y, from.z, dir.x, dir.y, dir.z, DuoPistol);
                    status = $"ARSA pistol part={actual} hits={hits}";
                    return hits == 1;
                }
                int part = arsa_world_apply_punch(w, from.x, from.y, from.z, dir.x, dir.y, dir.z, DuoPunchStrength);
                status = $"ARSA punch part={part} expected={expected}";
                return part == expected;
            }
            catch (EntryPointNotFoundException e)
            {
                status = "ARSA Duo export missing: " + e.Message;
                return false;
            }
        }
    }
}
