using System;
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
        readonly float[] point = new float[3];
        readonly float[] normal = new float[3];
        IntPtr world, agent;
        long tick, sequence;
        int epoch, grabbed = -1;
        bool used, disposed;

        public OpenBackend(OpenSdk sdk) => this.sdk = sdk ?? throw new ArgumentNullException(nameof(sdk));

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
                else sdk.Check(sdk.Step(agent, world, 1f / 60));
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
            var parts = new PartPose[PartCount];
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
            int part = sdk.Probe(agent, Coordinates(from), Coordinates(to), point, normal);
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

        public Reply BeginGrab(Vec3 from, Vec3 to)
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
            try { sdk.Check(sdk.Grab(agent, result.PartId, at, at, LeashLength)); }
            catch (InvalidOperationException e) { return Failed(e.Message); }
            grabbed = result.PartId;
            used = true;
            return Reply.Hit(result);
        }

        public Reply MoveGrab(Vec3 target)
        {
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
            grabbed = -1;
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
                Revive();
                Remember();
            }
            catch (InvalidOperationException e) { return Failed(e.Message); }
            grabbed = -1;
            tick = sequence = 0;
            epoch++;
            used = false;
            return Reply.Accept();
        }

        public Reply Dispose()
        {
            if (disposed) return Invalid("The world has already been disposed.");
            disposed = true;
            sdk.DestroyPair(world, agent);
            world = agent = IntPtr.Zero;
            grabbed = -1;
            return Reply.Accept();
        }

        static float Length(Vec3 v) => (float)Math.Sqrt((double)v.X * v.X + (double)v.Y * v.Y + (double)v.Z * v.Z);
        static float[] Coordinates(Vec3 p) => new[] { p.X, p.Z, p.Y };
        static Reply Invalid(string detail) => Reply.Reject(Status.Invalid, detail);
        static Reply Failed(string detail) => Reply.Reject(Status.Failed, detail);
    }
}
