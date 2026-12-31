using System;
using System.Collections.Generic;

namespace Kvartal.DemoCompare.Contracts
{
    // This is a managed port, not a P/Invoke layout. Each adapter owns its native ABI.
    public static class Schema
    {
        public const int Major = 1, Minor = 0;
        public static bool Supports(int major, int minor) =>
            major == Major && minor >= 0 && minor <= Minor;
        internal static bool Finite(float x) => !float.IsNaN(x) && !float.IsInfinity(x);
    }

    public readonly struct Vec3
    {
        public readonly float X, Y, Z;
        public Vec3(float x, float y, float z) { X=x; Y=y; Z=z; }
        public bool IsFinite => Schema.Finite(X) && Schema.Finite(Y) && Schema.Finite(Z);
    }

    public readonly struct Rotation
    {
        public readonly float X, Y, Z, W;
        public Rotation(float x,float y,float z,float w) { X=x; Y=y; Z=z; W=w; }
        public bool IsUnit => Math.Abs((double)X*X + (double)Y*Y + (double)Z*Z + (double)W*W - 1) <= 0.002;
    }

    public enum Status { Invalid, Accepted, Miss, Unsupported, Unavailable, Failed }

    public sealed class SessionConfig
    {
        public readonly int Major, Minor, TickHz, Seed;
        public readonly string Scenario, NativeProfile, PresentationProfile;
        public SessionConfig(int tickHz, int seed, string scenario, string nativeProfile,
            string presentationProfile, int major = Schema.Major, int minor = Schema.Minor)
        {
            TickHz=tickHz; Seed=seed; Scenario=scenario; NativeProfile=nativeProfile;
            PresentationProfile=presentationProfile; Major=major; Minor=minor;
        }
        internal bool IsValid => TickHz > 0 && !string.IsNullOrWhiteSpace(Scenario) &&
            !string.IsNullOrWhiteSpace(NativeProfile) && !string.IsNullOrWhiteSpace(PresentationProfile);
    }

    public readonly struct ContactCommand
    {
        public readonly int Epoch;
        public readonly long Tick, Sequence;
        public readonly Vec3 From, To;
        public readonly float Strength;
        public ContactCommand(int epoch, long tick, long sequence, Vec3 from, Vec3 to, float strength)
        { Epoch=epoch; Tick=tick; Sequence=sequence; From=from; To=to; Strength=strength; }
    }

    // Produced only by the adapter on a confirmed native contact, never by the presenter.
    public readonly struct ContactEvent
    {
        public readonly int PartId;
        public readonly Vec3? Point;
        public ContactEvent(int partId, Vec3? point=null) { PartId=partId; Point=point; }
    }

    public readonly struct Reply
    {
        public readonly Status Status;
        public readonly string Reason;
        public readonly ContactEvent? Event;
        public bool Ok => Status == Status.Accepted;
        private Reply(Status status, string reason, ContactEvent? e) { Status=status; Reason=reason; Event=e; }
        public static Reply Accept() => new Reply(Status.Accepted, null, null);
        public static Reply Hit(ContactEvent e) => new Reply(Status.Accepted, null, e);
        public static Reply Reject(Status status, string reason)
        {
            if (status == Status.Accepted || (status != Status.Miss && !Enum.IsDefined(typeof(Status),status)) ||
                string.IsNullOrWhiteSpace(reason))
                throw new ArgumentException("Rejection requires a non-success status and a reason.");
            return new Reply(status,reason,null);
        }
    }

    public readonly struct PartPose
    {
        public readonly int PartId;
        public readonly Vec3 Position;
        // Null means the SDK did not report an orientation. Never substitute identity.
        public readonly Rotation? Orientation;
        public PartPose(int partId, Vec3 position, Rotation? orientation=null)
        { PartId=partId; Position=position; Orientation=orientation; }
    }

    public sealed class NativeSnapshot
    {
        public readonly long Tick;
        public readonly string BackendId, Revision;
        public readonly IReadOnlyList<PartPose> Parts;
        public NativeSnapshot(string backendId, string revision, long tick, PartPose[] parts)
        {
            BackendId=backendId; Revision=revision; Tick=tick;
            if(parts==null) throw new ArgumentNullException(nameof(parts));
            Parts=Array.AsReadOnly((PartPose[])parts.Clone());
        }
        internal bool ValidFor(string backendId,long tick)
        {
            if (BackendId!=backendId || string.IsNullOrWhiteSpace(Revision) || Tick!=tick || Parts.Count==0) return false;
            // The 17/21-part rigs fit in a mask. Preserve support for arbitrary nonnegative IDs.
            uint seen = 0;
            HashSet<int> extra = null;
            for (int i = 0; i < Parts.Count; i++)
            {
                var p = Parts[i];
                if (p.PartId<0 || !p.Position.IsFinite ||
                    (p.Orientation.HasValue && !p.Orientation.Value.IsUnit)) return false;
                if (p.PartId < 32)
                {
                    uint bit = 1u << p.PartId;
                    if ((seen & bit) != 0) return false;
                    seen |= bit;
                }
                else
                {
                    if (extra == null) extra = new HashSet<int>();
                    if (!extra.Add(p.PartId)) return false;
                }
            }
            return true;
        }
    }

    public interface IDemoBackend
    {
        string BackendId { get; }
        Reply Init(SessionConfig config);
        Reply Step(long tick);
        Reply Contact(ContactCommand command);
        Reply Snapshot(out NativeSnapshot snapshot);
        Reply Reset();
        Reply Dispose();
    }
}
