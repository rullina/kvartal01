using System;
using UnityEngine;

namespace Kvartal.DemoCompare.ActorView
{
    public enum PoseSource { Arsa, Open }

    // These slots are for drawing only, never for addressing a backend.
    public enum VisualSlot
    {
        AnchorOnly, Pelvis, LowerSpine, Chest, Neck, Head,
        LeftUpperArm, LeftForearm, LeftHand, RightUpperArm, RightForearm, RightHand,
        LeftThigh, LeftShin, LeftFoot, RightThigh, RightShin, RightFoot
    }

    // A real part supplied by one backend at one instant. Position and axes have ALREADY
    // been converted to Unity world space by its adapter. See ANCHORS.md for orientation.
    public readonly struct PartPose
    {
        public readonly int NativeId;
        public readonly Vector3 Position;
        public readonly Quaternion Rotation;
        // Measured rigid offset from the supplied native part frame to the common visual shell.
        // For a canonical test pose (or already aligned frame) identity is correct.
        public readonly Vector3 ShellLocalCenter;
        public readonly Quaternion ShellLocalRotation;
        public PartPose(int nativeId, Vector3 position, Quaternion rotation)
            : this(nativeId, position, rotation, Vector3.zero, Quaternion.identity) { }
        public PartPose(int nativeId, Vector3 position, Quaternion rotation, Vector3 shellLocalCenter, Quaternion shellLocalRotation)
        {
            NativeId = nativeId; Position = position; Rotation = rotation;
            ShellLocalCenter = shellLocalCenter; ShellLocalRotation = shellLocalRotation;
        }
    }

    public static class NativePoseMap
    {
        // ARSA f93b0d8 core/src/skeleton.rs, enum BoneId.
        private static readonly VisualSlot[] Arsa =
        {
            VisualSlot.Pelvis, VisualSlot.LowerSpine, VisualSlot.Chest, VisualSlot.Neck, VisualSlot.Head,
            VisualSlot.LeftUpperArm, VisualSlot.LeftForearm, VisualSlot.LeftHand,
            VisualSlot.RightUpperArm, VisualSlot.RightForearm, VisualSlot.RightHand,
            VisualSlot.LeftThigh, VisualSlot.LeftShin, VisualSlot.LeftFoot,
            VisualSlot.RightThigh, VisualSlot.RightShin, VisualSlot.RightFoot
        };

        // Open 2ff3653: nm_part_name -> delirium_data::nm_asset::PARTS. Extra spine and
        // clavicle anchors are real; they do not create extra visible pieces in this skin.
        private static readonly VisualSlot[] Open =
        {
            VisualSlot.Pelvis, VisualSlot.LeftThigh, VisualSlot.LeftShin, VisualSlot.LeftFoot,
            VisualSlot.RightThigh, VisualSlot.RightShin, VisualSlot.RightFoot,
            VisualSlot.LowerSpine, VisualSlot.AnchorOnly, VisualSlot.AnchorOnly, VisualSlot.Chest,
            VisualSlot.Neck, VisualSlot.Head, VisualSlot.AnchorOnly, VisualSlot.LeftUpperArm,
            VisualSlot.LeftForearm, VisualSlot.LeftHand, VisualSlot.AnchorOnly,
            VisualSlot.RightUpperArm, VisualSlot.RightForearm, VisualSlot.RightHand
        };

        public static int Count(PoseSource source) =>
            source == PoseSource.Arsa ? Arsa.Length : source == PoseSource.Open ? Open.Length : 0;

        public static bool TrySlot(PoseSource source, int id, out VisualSlot slot)
        {
            slot = VisualSlot.AnchorOnly;
            if (id < 0 || id >= Count(source)) return false;
            slot = (source == PoseSource.Arsa ? Arsa : Open)[id];
            return true;
        }

        internal static bool Finite(float x) => !float.IsNaN(x) && !float.IsInfinity(x);
        static bool Finite(Vector3 v) => Finite(v.x) && Finite(v.y) && Finite(v.z);
        static bool ValidRotation(Quaternion q)
        {
            float n = Quaternion.Dot(q, q);
            return Finite(n) && Mathf.Abs(n - 1f) <= 0.002f;
        }
        internal static bool Valid(PartPose p) =>
            Finite(p.Position) && Finite(p.ShellLocalCenter) && ValidRotation(p.Rotation) && ValidRotation(p.ShellLocalRotation);
    }
}
