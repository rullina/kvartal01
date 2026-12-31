using System;
using System.Numerics;
using Kvartal.DemoCompare.Contracts;

namespace Kvartal.DemoCompare.BackendOpen
{
    public sealed partial class OpenBackend : IRoomBackend
    {
        public const int PartCount = 21;
        public const string Flat = "flat-lab", Lead = "open-own-lead";
        const float LeashLength = .08f;

        readonly OpenSdk sdk;
        readonly float[] raw = new float[PartCount * 7];
        // Per-world scratch only. Published NativeSnapshots retain their own immutable copies.
        readonly PartPose[] parts = new PartPose[PartCount];
        readonly float[] rayFrom = new float[3], rayTo = new float[3];
        readonly float[] point = new float[3];
        readonly float[] normal = new float[3];
        IntPtr world, agent;
        long tick, sequence;
        int epoch, grabbed = -1;
        bool used, disposed;

        readonly bool prepareDuringRise;

        public OpenBackend(OpenSdk sdk) : this(sdk, false) { }

        // Opt in only for actors whose host calls FollowGround every snapshot.
        public OpenBackend(OpenSdk sdk, bool prepareDuringRise)
        {
            this.sdk = sdk ?? throw new ArgumentNullException(nameof(sdk));
            this.prepareDuringRise = prepareDuringRise;
        }

        public string BackendId => "open";
        bool Live => !disposed && agent != IntPtr.Zero;

        public Reply Init(SessionConfig config)
        {
            if (disposed || Live || config == null) return Invalid("Invalid startup state.");
            if (!Schema.Supports(config.Major, config.Minor) || config.TickHz != 60 || config.Seed != 0
                || config.Scenario != Flat || config.NativeProfile != Lead)
                return Reply.Reject(Status.Unsupported, "Open Delirium++: Requires Flat Lab, LEAD and 60 Hz.");
            try
            {
                sdk.CreatePair(out world, out agent);
                Remember();
                return Reply.Accept();
            }
            catch (InvalidOperationException e) { return Failed(e.Message); }
        }

        public Reply Step(long next)
        {
            if (!Live || tick == long.MaxValue || next != tick + 1) return Invalid("Expected the next simulation tick.");
            try
            {
                // Fighters step on several threads at once: only this world is touched here.
                if (rising > 0) rising = Math.Min(rising + 1, RiseTicks);
                else
                {
                    if (pinPart >= 0)
                    {
                        var prepare = PreparePin();
                        if (!prepare.Ok) return prepare;
                    }
                    sdk.Check(sdk.Step(agent, world, 1f / 60));
                    if (pinPart >= 0 && !ReadPinFrame()) return Failed("Open pin pose unavailable.");
                }
            }
            catch (InvalidOperationException e) { return Failed(e.Message); }
            tick = next;
            used = true;
            return Reply.Accept();
        }

        public Reply Snapshot(out NativeSnapshot snapshot)
        {
            snapshot = null;
            if (!Live) return Invalid("The world is not running.");
            try
            {
                if (rising > 0) RisingPose(raw);
                else if (sdk.Check(sdk.Snapshot(agent, raw, PartCount)) != PartCount)
                    return Failed("Open Delirium++: Incomplete native snapshot.");
            }
            catch (InvalidOperationException e) { return Failed(e.Message); }
            for (int i = 0; i < parts.Length; i++)
            {
                int j = i * 7;
                var p = new Vec3(raw[j], raw[j + 2], raw[j + 1]);
                var q = new Rotation(-raw[j + 3], -raw[j + 5], -raw[j + 4], raw[j + 6]);
                if (!p.IsFinite || !q.IsUnit) return Failed("Open Delirium++: Invalid body part frame.");
                parts[i] = new PartPose(i, p, q);
            }
            snapshot = new NativeSnapshot(BackendId, OpenSdk.Revision, tick, parts);
            return Reply.Accept();
        }

        public Reply Probe(Vec3 from, Vec3 to)
        {
            if (!Live || !from.IsFinite || !to.IsFinite) return Invalid("Invalid segment or world state.");
            var delta = new Vec3(to.X - from.X, to.Y - from.Y, to.Z - from.Z);
            float length = Length(delta);
            if (!(length > 0) || float.IsInfinity(length)) return Invalid("Invalid segment length.");
            if (length > 100f) return Reply.Reject(Status.Unsupported, "Open Delirium++: The maximum segment length is 100 m.");
            // The room probes every fighter for one target: a miss must not end a rise.
            if (rising > 0) return ProbeRising(from, delta, length);
            rayFrom[0] = from.X; rayFrom[1] = from.Z; rayFrom[2] = from.Y;
            rayTo[0] = to.X; rayTo[1] = to.Z; rayTo[2] = to.Y;
            int part = sdk.Probe(agent, rayFrom, rayTo, point, normal);
            if (part == -1) return Reply.Reject(Status.Miss, "The ray missed the dummy.");
            var at = new Vec3(point[0], point[2], point[1]);
            if (part < 0 || part >= PartCount || !at.IsFinite)
                return Failed("Open Delirium++: Invalid native raycast result.");
            return Reply.Hit(new ContactEvent(part, at));
        }

        public Reply Contact(ContactCommand command) => Strike(command, null, null);

        public Reply Strike(ContactCommand command, int? expectedPart, Vec3? visiblePlate)
        {
            if (!Live || command.Epoch != epoch || command.Tick != tick || command.Sequence <= sequence)
                return Invalid("Stale or duplicate command.");
            if (!(command.Strength > 0f) || float.IsInfinity(command.Strength) ||
                !command.From.IsFinite || !command.To.IsFinite)
                return Invalid("Invalid impulse or segment.");
            sequence = command.Sequence;
            used = true;
            if (command.Strength > 190f)
                return Reply.Reject(Status.Unsupported, "Open Delirium++: Impulse outside the demo range.");

            var segment = new Vec3(command.To.X - command.From.X, command.To.Y - command.From.Y, command.To.Z - command.From.Z);
            float length = Length(segment);
            if (!(length > 0f) || length > 100f) return Invalid("Invalid segment.");
            var direction = new Vec3(segment.X / length, segment.Y / length, segment.Z / length);
            var impulse = new Vec3(direction.X * command.Strength, direction.Y * command.Strength, direction.Z * command.Strength);
            try
            {
                if (rising > 0) return StrikeRising(command, expectedPart, impulse);
                if (visiblePlate.HasValue) return PlateContact(command.From, direction, length, expectedPart, visiblePlate.Value, impulse);
                var reply = Probe(command.From, command.To);
                if (!reply.Ok) return reply;
                var hit = reply.Event.Value;
                if (expectedPart.HasValue && hit.PartId != expectedPart.Value)
                    return Failed("Open Delirium++: The native raycast hit a different body part.");
                sdk.Check(sdk.Impulse(agent, hit.PartId, Coordinates(hit.Point.Value), Coordinates(impulse)));
                return reply;
            }
            catch (InvalidOperationException e) { return Failed(e.Message); }
        }

        Reply PlateContact(Vec3 origin, Vec3 direction, float length, int? expected, Vec3 at, Vec3 impulse)
        {
            const int chest = 10; // Spine3 in the pinned SDK
            if (expected != chest || !at.IsFinite)
                return Invalid("Open Delirium++: The plate surface must belong to the chest.");
            var offset = new Vec3(at.X - origin.X, at.Y - origin.Y, at.Z - origin.Z);
            float depth = offset.X * direction.X + offset.Y * direction.Y + offset.Z * direction.Z;
            var across = new Vec3(offset.X - direction.X * depth, offset.Y - direction.Y * depth, offset.Z - direction.Z * depth);
            if (depth < 0f || depth > length + .0001f || Length(across) > .002f)
                return Invalid("Open Delirium++: The plate lies outside the segment.");
            if (sdk.Check(sdk.Snapshot(agent, raw, PartCount)) != PartCount)
                return Failed("Open Delirium++: Missing chest frame.");
            var center = new Vec3(raw[70], raw[72], raw[71]);
            if (Length(new Vec3(at.X - center.X, at.Y - center.Y, at.Z - center.Z)) > .46f)
                return Invalid("Open Delirium++: The plate contact point lies outside the chest.");
            if (depth > .004f)
            {
                var cutoff = depth - .004f;
                var occluder = Probe(origin, new Vec3(origin.X + cutoff * direction.X, origin.Y + cutoff * direction.Y,
                    origin.Z + cutoff * direction.Z));
                if (occluder.Ok && occluder.Event.Value.PartId != chest)
                    return Invalid("Open Delirium++: Another body part blocks the plate.");
                if (!occluder.Ok && occluder.Status != Status.Miss) return occluder;
            }
            sdk.Check(sdk.Impulse(agent, chest, Coordinates(center), Coordinates(impulse)));
            return Reply.Hit(new ContactEvent(chest, at));
        }

        // Fixed shaft. The SDK owns motion. Track the entry in the struck part's
        // local frame, independently of the rendered mesh and the wall tip.
        int pinPart = -1, braceTicks;
        Vector3 pinEntry, pinDelta, transfer;
        Quaternion pinRotation;
        Vector3 pinLocal;
        static Vector3 Vector(Vec3 p) => new Vector3(p.X, p.Y, p.Z);
        static Vec3 Point(Vector3 p) => new Vec3(p.X, p.Y, p.Z);
        Vec3 PinCenter(int part) => At(raw, part);

        public bool TryGetPinError(out int part, out float metres)
        {
            part = pinPart;
            metres = part < 0 ? 0f : pinDelta.Length();
            return part >= 0;
        }

        public Reply Pin(Vec3 from, Vec3 to, int expectedPart, float strikeImpulse = 0f)
        {
            if (pinPart >= 0 || expectedPart < 0 || expectedPart >= PartCount ||
                !(strikeImpulse >= 0f && strikeImpulse <= 190f)) return Invalid("Invalid or duplicate pin.");
            if (rising > 0) return Reply.Reject(Status.Miss, "No native anchor during rise.");
            var probe = Probe(from, to);
            if (!probe.Ok) return probe;
            if (probe.Event.Value.PartId != expectedPart)
                return Reply.Reject(Status.Miss, "Pin ray no longer reaches the struck part.");
            var hold = Grab(from, to, .015f);
            if (!hold.Ok) return hold;
            var hit = hold.Event.Value;
            if (hit.PartId != expectedPart)
            {
                var release = EndGrab();
                return release.Ok ? Reply.Reject(Status.Miss, "Native pin changed part.") : release;
            }

            pinEntry = Vector(hit.Point.Value);
            pinPart = expectedPart;
            pinDelta = pinLocal = transfer = Vector3.Zero;
            braceTicks = 0;
            try
            {
                if (ReadPinFrame())
                {
                    pinLocal = Vector3.Transform(pinEntry - Vector(PinCenter(pinPart)), Quaternion.Inverse(pinRotation));
                    pinDelta = Vector3.Zero;
                    // A trapped lower leg transmits part of the incoming load to
                    // the hips. Equal and opposite impulses, once before stepping.
                    if (pinPart == 2 || pinPart == 5)
                        transfer = Vector3.Normalize(Vector(to) - Vector(from)) * Math.Min(18f, strikeImpulse * .35f);
                    if (pinPart == 10 && strikeImpulse > 0f) braceTicks = 18;
                    return hold;
                }
            }
            catch (InvalidOperationException e) { var end = EndGrab(); return end.Ok ? Failed(e.Message) : end; }
            var cleanup = EndGrab();
            return cleanup.Ok ? Reply.Reject(Status.Failed, "Invalid native pin frame.") : cleanup;
        }

        bool ReadPinFrame()
        {
            if (sdk.Check(sdk.Snapshot(agent, raw, PartCount)) != PartCount) return false;
            int i = pinPart * 7;
            pinRotation = new Quaternion(-raw[i+3], -raw[i+5], -raw[i+4], raw[i+6]);
            if (!(Math.Abs(pinRotation.LengthSquared() - 1f) <= .002f)) return false;
            pinDelta = pinEntry - (Vector(PinCenter(pinPart)) + Vector3.Transform(pinLocal, pinRotation));
            return Point(pinDelta).IsFinite;
        }

        Reply PreparePin()
        {
            if (transfer != Vector3.Zero)
            {
                var impulse = transfer;
                transfer = Vector3.Zero;
                var unload = Assist(pinPart, PinCenter(pinPart), Point(-impulse));
                return unload.Ok ? Assist(0, PinCenter(0), Point(impulse)) : unload;
            }
            // Brief bilateral stance response only while upright and alive.
            // Both feet are free. The solver decides how far they actually move.
            if (braceTicks <= 0) return Reply.Accept();
            const int left = 3, right = 6;
            Vec3 l = PinCenter(left), r = PinCenter(right);
            if (Down || PinCenter(0).Y < .68f || PinCenter(pinPart).Y < PinCenter(0).Y + .2f ||
                Math.Max(l.Y, r.Y) > .25f)
            {
                braceTicks = 0;
                return Reply.Accept();
            }
            braceTicks--;
            var axis = Vector(r) - Vector(l);
            axis.Y = 0f;
            float width = axis.Length();
            const float supportWidth = .75f;
            if (width < .01f || width >= supportWidth) return Reply.Accept();
            var spread = axis * (Math.Min(8f, (supportWidth - width) * 36f) / width);
            // Share the lateral load between calf and foot to avoid a large
            // ankle torque on this rig. Each pair has zero net impulse.
            var leftLeg = Assist(left - 1, PinCenter(left - 1), Point(-spread * .5f));
            if (!leftLeg.Ok) return leftLeg;
            var rightLeg = Assist(right - 1, PinCenter(right - 1), Point(spread * .5f));
            if (!rightLeg.Ok) return rightLeg;
            spread *= .65f;
            var first = Assist(left, l, Point(-spread));
            return first.Ok ? Assist(right, r, Point(spread)) : first;
        }

        public Reply BeginGrab(Vec3 from, Vec3 to) => Grab(from,to,LeashLength);
        public Reply Pin(Vec3 from, Vec3 to) => Grab(from,to,.015f);
        Reply Grab(Vec3 from, Vec3 to, float slack)
        {
            if (grabbed >= 0) return Invalid("The dummy is already grabbed.");
            var reply = Probe(from, to);
            if (!reply.Ok) return reply;
            var result = reply.Event.Value;
            try
            {
                if (rising > 0) result = new ContactEvent(result.PartId, EndRise(result.PartId));
            }
            catch (InvalidOperationException e) { return Failed(e.Message); }
            var at = Coordinates(result.Point.Value);
            try { sdk.Check(sdk.Grab(agent, result.PartId, at, at, slack)); }
            catch (InvalidOperationException e) { return Failed(e.Message); }
            grabbed = result.PartId;
            used = true;
            return Reply.Hit(result);
        }

        public Reply MoveGrab(Vec3 target)
        {
            if (pinPart >= 0) return Invalid("A fixed pin cannot be dragged.");
            if (!Live || grabbed < 0 || !target.IsFinite) return Invalid("Invalid target or inactive grab.");
            try { sdk.Check(sdk.Grab(agent, grabbed, null, Coordinates(target), LeashLength)); }
            catch (InvalidOperationException e) { return Failed(e.Message); }
            return Reply.Accept();
        }

        public Reply EndGrab()
        {
            if (!Live || grabbed < 0) return Invalid("No active grab.");
            try { sdk.Check(sdk.Release(agent, grabbed)); }
            catch (InvalidOperationException e) { return Failed(e.Message); }
            pinPart = grabbed = -1;
            return Reply.Accept();
        }

        public Reply Reset()
        {
            if (!Live || !used || epoch == int.MaxValue) return Invalid("Run a new command or simulation step before resetting.");
            try
            {
                sdk.CreatePair(out var nextWorld, out var nextAgent, tuning);
                sdk.DestroyPair(world, agent);
                world = nextWorld;
                agent = nextAgent;
                pinPart = grabbed = -1;
                Revive();
                Remember();
            }
            catch (InvalidOperationException e) { return Failed(e.Message); }
            tick = sequence = 0;
            epoch++;
            used = false;
            return Reply.Accept();
        }

        public Reply Dispose()
        {
            if (disposed) return Invalid("The world has already been disposed.");
            disposed = true;
            DiscardPreparation();
            sdk.DestroyPair(world, agent);
            world = agent = IntPtr.Zero;
            pinPart = grabbed = -1;
            return Reply.Accept();
        }

        static float Length(Vec3 v) => (float)Math.Sqrt((double)v.X * v.X + (double)v.Y * v.Y + (double)v.Z * v.Z);
        static float[] Coordinates(Vec3 p) => new[] { p.X, p.Z, p.Y };
        static Reply Invalid(string detail) => Reply.Reject(Status.Invalid, detail);
        static Reply Failed(string detail) => Reply.Reject(Status.Failed, detail);
    }
}
