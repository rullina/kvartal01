using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace Kvartal.Game.Predators
{
    public sealed partial class QuadrupedSolver
    {
        const string A = "kv_quad_arsa", O = "delirium_physics";
        const CallingConvention C = CallingConvention.Cdecl;
        IntPtr world, build, agent;
        [DllImport(A, CallingConvention=C)] static extern int kq_abi();
        [DllImport(A, CallingConvention=C)] static extern IntPtr kq_create([In] float[] rows, int length);
        [DllImport(A, CallingConvention=C)] static extern int kq_sample(IntPtr w, int advance, [Out] float[] pose, int length);
        [DllImport(A, CallingConvention=C)] static extern int kq_impulse(IntPtr w, int index, float[] point, float[] impulse);
        [DllImport(A, CallingConvention=C)] static extern int kq_set_boxes(IntPtr w, [In] float[] boxes, int count);
        [DllImport(A, CallingConvention=C)] static extern void kq_destroy(IntPtr w);

        [DllImport(O, CallingConvention=C)] static extern int nm_version();
        [DllImport(O, CallingConvention=C)] static extern int nm_unlock_own(IntPtr profile);
        [DllImport(O, CallingConvention=C)] static extern int nm_numbers_are_provisional();
        [DllImport(O, CallingConvention=C)] static extern IntPtr nm_build_from_text(byte[] dump);
        [DllImport(O, CallingConvention=C)] static extern int nm_build_part_count(IntPtr b);
        [DllImport(O, CallingConvention=C)] static extern IntPtr nm_world_create();
        [DllImport(O, CallingConvention=C)] static extern int nm_world_add_floor(IntPtr w, float x, float y, float z, float half);
        [DllImport(O, CallingConvention=C)] static extern int nm_world_set_boxes(IntPtr w, [In] float[] boxes, int count);
        [DllImport(O, CallingConvention=C)] static extern IntPtr nm_agent_create(IntPtr b, IntPtr pos, float yaw, float seed);
        [DllImport(O, CallingConvention=C)] static extern float nm_agent_get_mass(IntPtr a);
        [DllImport(O, CallingConvention=C)] static extern int nm_agent_set_mode(IntPtr a, int mode);
        [DllImport(O, CallingConvention=C)] static extern int nm_agent_step(IntPtr a, IntPtr w, float dt);
        [DllImport(O, CallingConvention=C)] static extern int nm_agent_get_part_transforms(IntPtr a, [Out] float[] p, int count);
        [DllImport(O, CallingConvention=C)] static extern int nm_agent_apply_impulse(IntPtr a, int part, float[] point, float[] impulse);
        [DllImport(O, CallingConvention=C)] static extern void nm_agent_destroy(IntPtr a);
        [DllImport(O, CallingConvention=C)] static extern void nm_build_destroy(IntPtr b);
        [DllImport(O, CallingConvention=C)] static extern void nm_world_destroy(IntPtr w);

        static void Check(bool ok, string operation)
        {
            if (!ok) throw new InvalidOperationException(operation);
        }

        void OpenNative()
        {
            if (Backend == QuadrupedBackend.Arsa)
            {
                Check(kq_abi() == 0x2000e, "kq_abi");
                kq_destroy(IntPtr.Zero); // verify cleanup export before allocating
                float[] rows = new float[13 * Parts];
                int j = 0;
                foreach (Box b in boxes)
                {
                    rows[j++] = b.Parent; rows[j++] = b.Mass;
                    rows[j++] = -b.Center.x; rows[j++] = b.Center.y; rows[j++] = b.Center.z;
                    rows[j++] = b.Half.x; rows[j++] = b.Half.y; rows[j++] = b.Half.z;
                    rows[j++] = -b.Pivot.x; rows[j++] = b.Pivot.y; rows[j++] = b.Pivot.z;
                    rows[j++] = b.Swing; rows[j++] = b.Twist;
                }
                world = kq_create(rows, rows.Length);
                Check(world != IntPtr.Zero, "kq_create");
                return;
            }
            Check(nm_version() == 100, "nm_version");
            nm_agent_destroy(IntPtr.Zero);
            nm_build_destroy(IntPtr.Zero);
            nm_world_destroy(IntPtr.Zero);
            // The no-game SDK returns a nonnegative count of unfilled slots, not an error code.
            Check(nm_unlock_own(IntPtr.Zero) >= 0 && nm_numbers_are_provisional() == 1, "Open own-data profile");
            build = nm_build_from_text(OpenDump());
            Check(build != IntPtr.Zero && nm_build_part_count(build) == Parts, "Open custom 14-part build");
            world = nm_world_create();
            Check(world != IntPtr.Zero && nm_world_add_floor(world, 0, 0, 0, 80) >= 0, "Open floor");
            agent = nm_agent_create(build, IntPtr.Zero, 0, .3f);
            Check(agent != IntPtr.Zero && nm_agent_set_mode(agent, 0) >= 0, "Open LEAD");
            float kg = 0;
            foreach (Box b in boxes) kg += b.Mass;
            Check(Math.Abs(nm_agent_get_mass(agent)-kg) < .01f, "Open mass");
        }

        // Build::dump layout in delirium/src/ragdoll.rs. Only generated numeric fields, never user text.
        static string F(float value) => value.ToString("R", CultureInfo.InvariantCulture);
        static string XYZ(Vector3 v) => F(v.x) + " " + F(v.z) + " " + F(v.y);
        byte[] OpenDump()
        {
            var dump = new StringBuilder(4096);
            for (int i = 0; i < Parts; ++i)
            {
                Box b = boxes[i];
                float r = Math.Min(b.Half.x, Math.Min(b.Half.y,b.Half.z));
                Vector3 parent = boxes[Math.Max(0,b.Parent)].Center;
                dump.Append("Canine").Append(i).Append(' ').Append(b.Parent.ToString(CultureInfo.InvariantCulture))
                    .Append(' ').Append(F(b.Mass)).Append(' ').Append(F(r)).Append(' ').Append(F(b.Half.y-r))
                    .Append(" 0 0 0 0 0 0 1 0 0 0 1 ").Append(XYZ(Sub(b.Pivot,parent)))
                    .Append(' ').Append(XYZ(Sub(b.Pivot,b.Center)))
                    .Append(" c ").Append(F(b.Swing)).Append(' ').Append(F(b.Twist))
                    .Append(" 0 0 0 0 0 0 ").Append(XYZ(b.Center)).Append(" 0 0 0 1 b ")
                    .Append(XYZ(b.Half)).Append(" i 0 0 0 L 0 B 0 0 0 1\n");
            }
            return Encoding.ASCII.GetBytes(dump.Append('\0').ToString());
        }

        internal readonly struct Obstacle
        {
            internal readonly Vector3 Center, Half;
            internal readonly Quaternion Rotation;
            internal Obstacle(Vector3 center, Vector3 half, Quaternion rotation)
            {
                Center = center;
                Half = half;
                Rotation = rotation;
            }
        }

        // The local SDK worlds use different handedness. Transform the box into the
        // same yaw-only frame as the animal, then reflect both basis and extents.
        internal bool TrySetObstacles(Obstacle[] obstacles, int count)
        {
            if (closed) return false;
            if (obstacles == null || count < 0 || count > 32 || count > obstacles.Length)
                return Fail("Invalid obstacle list");
            bool arsa = Backend == QuadrupedBackend.Arsa;
            float[] rows = new float[13 * Math.Max(count, 1)];
            var undo = new Quaternion(0, -yaw.y, 0, yaw.w);
            for (int i = 0; i < count; ++i)
            {
                var box = obstacles[i];
                Vector3 h = box.Half;
                Quaternion q = undo * box.Rotation;
                float sq = q.x*q.x + q.y*q.y + q.z*q.z + q.w*q.w;
                if (!Finite(box.Center) || !Finite(h) || !(Math.Abs(sq-1) < .001f) ||
                    h.x <= 0 || h.y <= 0 || h.z <= 0 || h.x > 100 || h.y > 100 || h.z > 100)
                    return Fail("Invalid obstacle pose or dimensions");
                int j = i * 13;
                NativeVector(Sub(box.Center, origin), at);
                Array.Copy(at, 0, rows, j, 3);
                rows[j+3] = arsa ? q.x : -q.x;
                rows[j+4] = arsa ? -q.y : -q.z;
                rows[j+5] = arsa ? -q.z : -q.y;
                rows[j+6] = q.w;
                rows[j+7] = h.x;
                rows[j+8] = arsa ? h.y : h.z;
                rows[j+9] = arsa ? h.z : h.y;
            }
            try
            {
                int result = arsa ? kq_set_boxes(world, rows, count) : nm_world_set_boxes(world, rows, count);
                Check(result >= 0, "Native obstacle snapshot");
                return true;
            }
            catch (Exception ex) { return Fail(ex.Message); }
        }

        void ApplyNative(int index)
        {
            int status = Backend == QuadrupedBackend.Arsa
                ? kq_impulse(world,index,at,push) : nm_agent_apply_impulse(agent,index,at,push);
            Check(status >= 0, "Native point impulse");
        }

        void ReadNative(bool advance)
        {
            if (Backend == QuadrupedBackend.Arsa)
                Check(kq_sample(world,advance ? 1 : 0,raw,raw.Length) == Parts, "kq_sample");
            else
            {
                if (advance) Check(nm_agent_step(agent,world,Dt) >= 0, "nm_agent_step");
                Check(nm_agent_get_part_transforms(agent,raw,Parts) == Parts, "nm_agent_get_part_transforms");
            }
        }

        void CloseNative()
        {
            if (agent != IntPtr.Zero) nm_agent_destroy(agent);
            if (world != IntPtr.Zero)
            {
                if (Backend == QuadrupedBackend.Arsa) kq_destroy(world);
                else nm_world_destroy(world);
            }
            if (build != IntPtr.Zero) nm_build_destroy(build);
            world = build = agent = IntPtr.Zero;
        }
    }
}
