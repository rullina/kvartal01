#if KVARTAL_ONE_MAP
using Kvartal.DemoCompare.Contracts;
using Kvartal.Vehicles.Drive;

namespace Kvartal.Game
{
    // The loaded tyre issues one bounded impulse to its winning native part. No damage,
    // global knock, extra force on the chassis, or world-space position correction.
    internal static class RoadWheelReaction
    {
        internal static Reply Apply(ISandboxBody body, NativeSnapshot frame, WheelSupport contact)
        {
            if (frame == null || body == null || !(contact.LoadN > 0))
                return Reply.Reject(Status.Invalid, "Missing wheel support");
            var v = contact.Impulse;
            var impulse = new Vec3(v.X, v.Y, -v.Z);
            if (!impulse.IsFinite || v.LengthSquared() > 36.001f)
                return Reply.Reject(Status.Invalid, "Invalid wheel impulse");
            for (int i = 0; i < frame.Parts.Count; i++)
            {
                var part = frame.Parts[i];
                if (part.PartId == contact.PartId)
                    return body.Assist(part.PartId, part.Position, impulse);
            }
            return Reply.Reject(Status.Invalid, "Unknown wheel contact part");
        }
    }
}
#endif
