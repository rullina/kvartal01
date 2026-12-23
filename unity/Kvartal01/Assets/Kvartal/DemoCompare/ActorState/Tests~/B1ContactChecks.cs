using System;
using System.Globalization;
using Kvartal.DemoCompare.ActorState;
using Kvartal.DemoCompare.Contracts;

// Offline compatibility probe for B1 1.0. The Unity player never compiles Tests~.
// All backend replies here are deliberately fake test inputs, not ARSA/Open observations.
internal static class B1ContactChecks
{
    sealed class Backend : IDemoBackend
    {
        public string BackendId => "d1-check";
        public Reply Next;
        public Reply Init(SessionConfig _) => Reply.Accept();
        public Reply Step(long _) => Reply.Accept();
        public Reply Contact(ContactCommand _) => Next;
        public Reply Reset() => Reply.Accept();
        public Reply Dispose() => Reply.Accept();
        public Reply Snapshot(out NativeSnapshot snapshot)
        {
            snapshot = null;
            return Reply.Reject(Status.Unsupported, "Not used by this probe");
        }
    }

    // The host must additionally check the current session/generation before delivery.
    // For accepted contacts only, supply the event ID shared by presentation and capture.
    // B1 v1.0 supplies neither this ID nor detached-element evidence.
    static IntegrityResult Present(ActorIntegrity state, Reply reply, string eventId, IntegrityMode mode)
    {
        if (!reply.Ok || !reply.Event.HasValue)
            return state.Apply(null, null, false, mode, false, false, false, reply.Status == Status.Unsupported);
        string part = reply.Event.Value.PartId.ToString(CultureInfo.InvariantCulture);
        return state.Apply(eventId, part, true, mode, false, false, true);
    }

    static int checks;
    static void Eq<T>(T expected, T value)
    {
        checks++;
        if (!object.Equals(expected, value)) throw new Exception($"Expected {expected}, got {value}");
    }

    static void Main()
    {
        var state = new ActorIntegrity();
        state.ConfigureOptions(true, true);
        var fake = new Backend();
        var session = new DemoSession(fake);
        Eq(Status.Accepted, session.Init(new SessionConfig(60, 1, "room", "native", "visual")).Status);
        long seq = 0;
        Reply Contact(Reply reply)
        {
            fake.Next = reply;
            return session.Contact(new ContactCommand(session.Epoch, session.Tick, ++seq,
                new Vec3(0,0,0), new Vec3(1,0,0), 1));
        }

        Eq(IntegrityResult.Rejected, Present(state, Contact(Reply.Reject(Status.Miss, "miss")), null, IntegrityMode.VisualOnly));
        Eq(IntegrityResult.Unsupported, Present(state, Contact(Reply.Reject(Status.Unsupported, "operation unavailable")), null, IntegrityMode.NativeDetachment));
        Eq(false, state.GetPartState("2").HasVisualVariant);
        var accepted = Contact(Reply.Hit(new ContactEvent(2)));
        Eq(IntegrityResult.VisualApplied, Present(state, accepted, "test-event-1", IntegrityMode.VisualOnly));
        Eq(IntegrityResult.Duplicate, Present(state, accepted, "test-event-1", IntegrityMode.VisualOnly));
        Eq(Status.Accepted, session.Step(1).Status);
        Eq("test-event-1", state.GetPartState("2").VisualEventId);
        Eq(IntegrityResult.Unsupported, Present(state, Contact(Reply.Hit(new ContactEvent(2))), "test-event-2", IntegrityMode.NativeDetachment));
        Eq(false, state.GetPartState("2").HasNativeDetachment);
        Eq(Status.Accepted, session.Reset().Status);
        state.ResetState();
        Eq(false, state.GetPartState("2").HasVisualVariant);
        Eq(Status.Accepted, session.Dispose().Status);
        Console.WriteLine($"B1 candidate / D1: {checks} checks passed (test backend, not native).");
    }
}
