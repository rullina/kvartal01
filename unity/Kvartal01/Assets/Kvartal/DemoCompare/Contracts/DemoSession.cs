using System;

namespace Kvartal.DemoCompare.Contracts
{
    // One owner, one backend, on the simulation thread. Do not share this object across threads.
    public sealed class DemoSession
    {
        public enum Phase { New, Running, Faulted, Disposed }
        public Phase State { get; private set; }
        public long Tick { get; private set; }
        public int Epoch { get; private set; }
        private long lastSequence;
        private bool hasInput;
        private readonly IDemoBackend backend;
        private readonly string id;

        public DemoSession(IDemoBackend backend)
        {
            this.backend = backend ?? throw new ArgumentNullException(nameof(backend));
            id = backend.BackendId;
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("Missing backend identity.");
        }

        private static Reply Invalid(string reason) => Reply.Reject(Status.Invalid, reason);
        private Reply Fault(string reason)
        {
            State=Phase.Faulted;
            return Reply.Reject(Status.Failed,reason);
        }

        private Reply Checked(Func<Reply> operation, bool contact=false)
        {
            Reply r;
            try { r=operation(); }
            catch (Exception e) { return Fault("Backend exception: "+e.GetType().Name); }
            return Validate(r,contact);
        }

        private Reply Validate(Reply r, bool contact=false)
        {
            if (!r.Ok && string.IsNullOrWhiteSpace(r.Reason)) return Fault("Unspecified rejection.");
            if (r.Event.HasValue)
            {
                ContactEvent value=r.Event.Value;
                if (!contact || !r.Ok || value.PartId<0 || (value.Point.HasValue && !value.Point.Value.IsFinite))
                    return Fault("Invalid native event.");
            }
            if (contact && r.Ok && !r.Event.HasValue) return Fault("Contact accepted without native hit.");
            if (!contact && r.Status==Status.Miss) return Fault("Miss is only valid for contact.");
            if (r.Status==Status.Failed || r.Status==Status.Unavailable) State=Phase.Faulted;
            return r;
        }

        public Reply Init(SessionConfig config)
        {
            if (State!=Phase.New || config==null || !config.IsValid) return Invalid("Invalid init.");
            if (!Schema.Supports(config.Major,config.Minor)) return Reply.Reject(Status.Unsupported,"Schema mismatch.");
            Reply r=Checked(()=>backend.Init(config));
            // If the backend was entered, an init rejection may leave partial resources.
            State=r.Ok ? Phase.Running : Phase.Faulted;
            return r;
        }

        public Reply Step(long tick)
        {
            if (State!=Phase.Running || Tick==long.MaxValue || tick!=Tick+1) return Invalid("Expected next tick.");
            Reply r;
            try { r=backend.Step(tick); }
            catch (Exception e) { return Fault("Backend exception: "+e.GetType().Name); }
            r=Validate(r);
            if (r.Ok) { Tick=tick; hasInput=true; }
            return r;
        }

        public Reply Contact(ContactCommand c)
        {
            if (State!=Phase.Running || c.Epoch!=Epoch || c.Tick!=Tick || c.Sequence<=lastSequence)
                return Invalid("Stale or repeated contact.");
            if (!c.From.IsFinite || !c.To.IsFinite || !Schema.Finite(c.Strength) || c.Strength<=0 ||
                (c.From.X==c.To.X && c.From.Y==c.To.Y && c.From.Z==c.To.Z))
                return Invalid("Invalid contact segment or strength.");
            lastSequence=c.Sequence; hasInput=true;  // Consume exactly once, even on miss/unsupported.
            return Checked(()=>backend.Contact(c),true);
        }

        public Reply Snapshot(out NativeSnapshot snapshot)
        {
            snapshot=null;
            if (State!=Phase.Running) return Invalid("Snapshot requires a live session.");
            NativeSnapshot native;
            Reply r;
            try { r=backend.Snapshot(out native); }
            catch (Exception e) { return Fault("Backend exception: "+e.GetType().Name); }
            r=Validate(r);
            if (!r.Ok) return r; // Drop any spurious output; never return an old frame.
            if (native==null || !native.ValidFor(id,Tick)) return Fault("Invalid or stale native snapshot.");
            snapshot=native;
            return r;
        }

        public Reply Reset()
        {
            if (State!=Phase.Running || !hasInput || Epoch==int.MaxValue) return Invalid("Nothing to reset or invalid epoch.");
            Reply r=Checked(backend.Reset);
            if (r.Ok) { Epoch++; Tick=0; lastSequence=0; hasInput=false; }
            return r;
        }

        public Reply Dispose()
        {
            if (State==Phase.Disposed) return Invalid("Session already disposed.");
            if (State==Phase.New) { State=Phase.Disposed; return Reply.Accept(); }
            Reply r=Checked(backend.Dispose);
            State=Phase.Disposed; // A failed release must not invoke native free a second time.
            return r;
        }
    }
}
