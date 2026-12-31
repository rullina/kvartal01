#if KVARTAL_ONE_MAP
using System;
using System.Collections.Generic;
using Kvartal.DemoCompare.ActorView;
using Kvartal.DemoCompare.Contracts;

namespace Kvartal.Game
{
    // All bits identify VisualSlots. Only NativePoseMap translates a native id.
    internal static class SchoolPartRules
    {
        static readonly VisualSlot[][] Chains =
        {
            new[] { VisualSlot.LeftUpperArm, VisualSlot.LeftForearm, VisualSlot.LeftHand },
            new[] { VisualSlot.RightUpperArm, VisualSlot.RightForearm, VisualSlot.RightHand },
            new[] { VisualSlot.LeftThigh, VisualSlot.LeftShin, VisualSlot.LeftFoot },
            new[] { VisualSlot.RightThigh, VisualSlot.RightShin, VisualSlot.RightFoot }
        };

        static int Bit(VisualSlot slot) => 1 << (int)slot;
        internal static bool Contains(int mask, VisualSlot slot) =>
            slot >= VisualSlot.LeftUpperArm && slot <= VisualSlot.RightFoot && (mask & Bit(slot)) != 0;

        internal static bool Missing(int mask, PoseSource source, int id) =>
            mask != 0 && NativePoseMap.TrySlot(source, id, out var slot) && Contains(mask, slot);

        internal static int Cut(PoseSource source, int id, int removed)
        {
            if (!NativePoseMap.TrySlot(source, id, out var slot) || Contains(removed, slot)) return 0;
            foreach (var chain in Chains)
            {
                int k = Array.IndexOf(chain, slot);
                if (k < 0) continue;
                int mask = 0;
                for (; k < chain.Length; ++k) mask |= Bit(chain[k]);
                return mask & ~removed;
            }
            return 0;
        }

        internal static VisualSlot Parent(VisualSlot slot)
        {
            foreach (var chain in Chains)
            {
                int k = Array.IndexOf(chain, slot);
                if (k > 0) return chain[k - 1];
                if (k == 0) return slot == VisualSlot.LeftThigh || slot == VisualSlot.RightThigh
                    ? VisualSlot.Pelvis : VisualSlot.Chest;
            }
            throw new ArgumentException("Unknown limb slot");
        }

        // Approximate prop masses in kg. The actor's native mass stays under SDK control.
        internal static float Mass(int mask)
        {
            float sum = 0;
            for (int i = 0; i < Chains.Length; i++)
            {
                var chain = Chains[i];
                if (Contains(mask, chain[0])) sum += i < 2 ? 2f : 7.5f;
                if (Contains(mask, chain[1])) sum += i < 2 ? 1.2f : 3.5f;
                if (Contains(mask, chain[2])) sum += i < 2 ? .45f : 1f;
            }
            return sum;
        }

        // Preserve winding, triangle count and submesh ownership. Use the same dominant
        // bone as ArsaModelView. A mixed triangle follows its majority.
        internal static void Partition(int[] indices, VisualSlot[] vertices, int cut,
            out int[] retained, out int[] released)
        {
            if (indices.Length % 3 != 0) throw new ArgumentException("Expected triangles");
            var keep = new List<int>(indices.Length);
            var loose = new List<int>();
            for (int i = 0; i < indices.Length; i += 3)
            {
                int a = indices[i], b = indices[i + 1], c = indices[i + 2];
                int count = (Contains(cut, vertices[a]) ? 1 : 0) +
                    (Contains(cut, vertices[b]) ? 1 : 0) + (Contains(cut, vertices[c]) ? 1 : 0);
                var target = count >= 2 ? loose : keep;
                target.Add(a);
                target.Add(b);
                target.Add(c);
            }
            retained = keep.ToArray();
            released = loose.ToArray();
        }

        // A hidden native volume may still be first along the segment. Continue along
        // the same ray and use that exact shortened segment for the eventual strike.
        internal static Reply Probe(IRoomBackend backend, PoseSource source, int removed, ref Vec3 from, Vec3 to)
        {
            var first = from;
            var hit = backend.Probe(first, to);
            if (removed == 0 || !hit.Ok) return hit;
            double x = to.X - first.X, y = to.Y - first.Y, z = to.Z - first.Z;
            double length = Math.Sqrt(x*x + y*y + z*z);
            if (!(length > 0) || double.IsInfinity(length)) return Reply.Reject(Status.Invalid, "Invalid ray");
            x /= length;
            y /= length;
            z /= length;
            double start = 0;
            for (int retry = 0; retry <= 96; ++retry)
            {
                if (!hit.Ok) return hit;
                if (!(hit.Event is ContactEvent e) || !(e.Point is Vec3 p) || !p.IsFinite ||
                    !NativePoseMap.TrySlot(source, e.PartId, out var slot))
                    return Reply.Reject(Status.Failed, "Incomplete native contact");
                if (!Contains(removed, slot)) return hit;
                if (retry == 96) break;
                // Inside-volume probes can report the ray origin repeatedly.
                double depth = (p.X-first.X)*x + (p.Y-first.Y)*y + (p.Z-first.Z)*z;
                start = Math.Max(depth, start) + .015;
                if (start >= length - .00001) break;
                from = new Vec3((float)(first.X+x*start), (float)(first.Y+y*start), (float)(first.Z+z*start));
                hit = backend.Probe(from, to);
            }
            return Reply.Reject(Status.Miss, "No attached part in the filtered segment");
        }
    }
}
#endif
