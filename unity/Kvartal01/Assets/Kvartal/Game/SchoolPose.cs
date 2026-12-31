#if KVARTAL_SCHOOL
using System;
using Kvartal.DemoCompare.Contracts;

namespace Kvartal.Game
{
    // School flat-lab coordinates, metres above Y=0. These are geometric cues only.
    internal readonly struct SchoolPose
    {
        const float HighHip = .69f, LowHip = .55f, NearFloor = .22f;
        const float Upright = .90f, MaxOffset = .25f, RiseDelta = .04f;

        readonly string backendId;
        internal readonly long Tick;
        internal readonly Vec3 Pelvis, Chest;
        internal readonly float FootY, TorsoUp;
        internal readonly double? SupportOffset;

        internal bool OnFeet => Pelvis.Y > HighHip && FootY < NearFloor;
        internal bool Standing => OnFeet && TorsoUp >= Upright && SupportOffset <= MaxOffset;
        internal bool Leaning => OnFeet && !Standing;
        internal bool Grounded => backendId != null && Pelvis.Y < LowHip && Chest.Y < HighHip;

        // Compare samples of the same actor and epoch 6-12 native ticks apart.
        // A rise can start while the torso is still low. Completion uses Standing.
        internal bool GettingUpFrom(in SchoolPose earlier) =>
            backendId != null && backendId == earlier.backendId &&
            Tick - earlier.Tick >= 6 && Tick - earlier.Tick <= 12 &&
            earlier.Pelvis.Y <= HighHip && !Standing && FootY < NearFloor && TorsoUp >= .5f &&
            Pelvis.Y - earlier.Pelvis.Y >= RiseDelta && Chest.Y - earlier.Chest.Y >= RiseDelta;

        SchoolPose(NativeSnapshot frame, Vec3 pelvis, Vec3 chest, Vec3 left, Vec3 right, float up)
        {
            backendId = frame.BackendId;
            Tick = frame.Tick;
            Pelvis = pelvis;
            Chest = chest;
            FootY = Math.Min(left.Y, right.Y);
            TorsoUp = up;
            SupportOffset = Offset(pelvis, left, right);
        }

        // Horizontal distance to the segment between low feet, or to the sole low foot.
        static double? Offset(Vec3 pelvis, Vec3 left, Vec3 right)
        {
            if (left.Y >= NearFloor && right.Y >= NearFloor) return null;
            if (left.Y >= NearFloor) left = right;
            if (right.Y >= NearFloor) right = left;
            double x = (double)pelvis.X - left.X, z = (double)pelvis.Z - left.Z;
            double dx = (double)right.X - left.X, dz = (double)right.Z - left.Z;
            double span = dx * dx + dz * dz;
            double t = span > 0 ? Math.Max(0, Math.Min(1, (x * dx + z * dz) / span)) : 0;
            x -= t * dx;
            z -= t * dz;
            return Math.Sqrt(x * x + z * z);
        }

        // Use the snapshot already returned by DemoSession. PartId is independent of list order.
        internal static bool TryMeasure(NativeSnapshot frame, out SchoolPose pose)
        {
            pose = default;
            if (frame == null || frame.Tick < 0) return false;
            bool arsa = frame.BackendId == "arsa";
            if (!arsa && frame.BackendId != "open") return false;
            int count = arsa ? ArsaTuning.Parts : OpenTuning.Parts;
            if (frame.Parts.Count != count) return false;

            int chestId = arsa ? 2 : 10, leftId = arsa ? 13 : 3, rightId = arsa ? 16 : 6;
            Vec3 pelvis = default, chest = default, left = default, right = default;
            int seen = 0;
            for (int i = 0; i < count; i++)
            {
                var part = frame.Parts[i];
                int id = part.PartId;
                if ((uint)id >= (uint)count || (seen & (1 << id)) != 0 || !part.Position.IsFinite)
                    return false;
                seen |= 1 << id;
                if (id == 0) pelvis = part.Position;
                else if (id == chestId) chest = part.Position;
                else if (id == leftId) left = part.Position;
                else if (id == rightId) right = part.Position;
            }

            float x = chest.X - pelvis.X, y = chest.Y - pelvis.Y, z = chest.Z - pelvis.Z;
            float lengthSq = x * x + y * y + z * z;
            if (lengthSq < .01f || float.IsInfinity(lengthSq)) return false;
            pose = new SchoolPose(frame, pelvis, chest, left, right, y / (float)Math.Sqrt(lengthSq));
            return true;
        }
    }
}
#endif
