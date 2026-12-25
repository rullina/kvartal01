using System;
using System.Globalization;
using Kvartal.DemoCompare.Contracts;
using Kvartal.DemoCompare.Host;
using Kvartal.DemoCompare.ActorState;
using Kvartal.DemoCompare.AudioView;

// The only backend implementation in this executable is a test double.
// No invented event-ID convention in shipping code. This test fixture supplies an explicit
// stable event ID independent of body-part IDs, B1 command sequence, tick and view serial.
sealed class BackendDouble : IDemoBackend
{
    public string BackendId { get; }
    public int PartId { get; }
    public int Releases;
    long tick;
    public BackendDouble(BackendChoice choice)
    {
        BackendId = "TEST-" + choice;
        PartId = choice == BackendChoice.Arsa ? 7 : 19;
    }
    public Reply Init(SessionConfig config) => Reply.Accept();
    public Reply Step(long n) { tick = n; return Reply.Accept(); }
    public Reply Contact(ContactCommand c) => c.Sequence == 2 ?
        Reply.Reject(Status.Miss, "test miss") : Reply.Hit(new ContactEvent(PartId));
    public Reply Snapshot(out NativeSnapshot snapshot)
    {
        snapshot = new NativeSnapshot(BackendId, "TEST", tick,
            new[] { new PartPose(PartId, new Vec3(PartId, 0, 0)) });
        return Reply.Accept();
    }
    public Reply Reset() { tick = 0; return Reply.Accept(); }
    public Reply Dispose() { Releases++; return Reply.Accept(); }
}

sealed class SoundDouble : IDemoAudioOutput
{
    public int Played;
    public AudioDecision TryIssue(AudioTone tone) { Played++; return AudioDecision.Issued; }
    public void StopVoices() { }
}

sealed class Probe : IDisposable
{
    public readonly BackendDouble Backend;
    public readonly DemoSession Session;
    public readonly ActorIntegrity Actor = new ActorIntegrity();
    public readonly SoundDouble Output = new SoundDouble();
    public readonly AudioEventRouter Audio;
    public readonly ulong OwnerToken;
    public ulong AudioToken { get; private set; }
    public int Changed;
    public Probe(BackendChoice choice, ulong ownerToken)
    {
        OwnerToken = ownerToken;
        Backend = new BackendDouble(choice);
        Session = new DemoSession(Backend);
        if (!Session.Init(new SessionConfig(60, 17, "test", "test", "same")).Ok) throw new Exception("init");
        Audio = new AudioEventRouter(Output);
        AudioToken = Audio.BeginSession();
        Actor.ConfigureOptions(true, false);
    }
    public void Dispatch(HostSelection host, ulong token, int epoch, Reply reply, ulong fixtureEventId)
    {
        if (!host.Accepts(token) || token != OwnerToken || epoch != Session.Epoch ||
            !reply.Ok || !reply.Event.HasValue) return;
        string part = reply.Event.Value.PartId.ToString(CultureInfo.InvariantCulture);
        var visual = Actor.Apply(fixtureEventId.ToString(CultureInfo.InvariantCulture), part, true,
            IntegrityMode.VisualOnly, false, false, true);
        if (visual == IntegrityResult.VisualApplied) Changed++;
        Audio.Submit(AudioToken, fixtureEventId, AudioCueKind.Contact);
    }
    public void ResetConfirmed()
    {
        if (!Session.Reset().Ok) throw new Exception("unexpected reset refusal");
        AudioToken = Audio.BeginSession();
        Actor.ResetState();
        Changed = 0;
    }
    public void Dispose()
    {
        Audio.EndSession();
        Actor.ResetState();
        if (!Session.Dispose().Ok) throw new Exception("release rejected");
    }
}
static class Program
{
    static int n;
    static void Check(bool v, string note)
    {
        if (!v) throw new Exception(note); n++;
    }
    static ContactCommand Command(int epoch, long sequence) =>
        new ContactCommand(epoch, 0, sequence, new Vec3(0, 1, -1), new Vec3(0, 1, 1), 1f);
    static void Main()
    {
        Probe active = null;
        using var host = new HostSelection((choice, token) =>
        {
            active = new Probe(choice, token);
            return new RoomLease(choice, "TEST", "TEST", active);
        }, () => {});
        Check(host.Select(BackendChoice.Arsa), "A opened");
        var a = active; var cmd = Command(0, 1);
        var hitA = a.Session.Contact(cmd);
        Check(hitA.Ok && hitA.Event?.PartId == 7, "A real contract + double output");
        a.Dispatch(host, a.OwnerToken, 0, hitA, 42);
        a.Dispatch(host, a.OwnerToken, 0, hitA, 42);
        Check(a.Changed == 1 && a.Actor.GetPartState("7").HasVisualVariant &&
            !a.Actor.GetPartState("7").HasNativeDetachment, "persistent cosmetic-only state");
        Check(a.Output.Played == 1 && a.Audio.Counts.Duplicates == 1 && a.Audio.Counts.ActionIssued == 0,
            "one contact, no invented action sound");
        var duplicateCommand = a.Session.Contact(cmd);
        Check(duplicateCommand.Status == Status.Invalid, "B1 rejected duplicate input");
        a.Dispatch(host, a.OwnerToken, 0, duplicateCommand, 43);
        var miss = a.Session.Contact(Command(0, 2));
        Check(miss.Status == Status.Miss && !miss.Event.HasValue, "test miss is not a contact");
        a.Dispatch(host, a.OwnerToken, 0, miss, 44);
        a.Dispatch(host, a.OwnerToken, 0, Reply.Accept(), 45);
        Check(a.Output.Played == 1 && a.Changed == 1, "miss + no-event produce neither effect");
        Check(a.Session.Snapshot(out var poseA).Ok && poseA.Parts[0].PartId == 7, "A native-shaped snapshot");
        var oldAudioToken = a.AudioToken;
        a.ResetConfirmed();
        Check(!a.Actor.GetPartState("7").HasVisualVariant && a.Session.Epoch == 1, "clear after acknowledged reset");
        a.Dispatch(host, a.OwnerToken, 0, hitA, 42);
        Check(a.Audio.Counts.ContactIssued == 0 && a.Changed == 0, "old epoch rejected");
        Check(a.Audio.Submit(oldAudioToken, 42, AudioCueKind.Contact) == AudioDecision.WrongSession, "old audio token");
        Check(a.Session.Contact(cmd).Status == Status.Invalid, "old command after reset");
        var newHit = a.Session.Contact(Command(1, 1));
        a.Dispatch(host, a.OwnerToken, 1, newHit, 42);
        Check(a.Audio.Counts.ContactIssued == 1 && a.Changed == 1, "fixture ID reusable only in fresh epoch");
        Check(host.Select(BackendChoice.Open) && a.Backend.Releases == 1, "release before switch");
        var b = active;
        b.Dispatch(host, a.OwnerToken, 0, hitA, 46);
        Check(b.Output.Played == 0 && b.Changed == 0 && !a.Actor.GetPartState("7").HasVisualVariant, "old callback isolated");
        var hitB = b.Session.Contact(cmd);
        b.Dispatch(host, b.OwnerToken, 0, hitB, 42);
        Check(hitB.Ok && hitB.Event?.PartId == 19 && b.Actor.GetPartState("19").HasVisualVariant, "same input, different response");
        Check(b.Output.Played == 1 && b.Changed == 1, "same presentation rules for B");
        Check(b.Session.Snapshot(out var poseB).Ok && poseA.Parts[0].Position.X != poseB.Parts[0].Position.X,
            "independent snapshots");
        host.Dispose();
        Check(b.Backend.Releases == 1 && !host.Accepts(b.OwnerToken), "B cleanup");
        Console.WriteLine($"PASS: {n} B1+D1+D2+D3 assertions; TEST backends and TEST output, no native SDK or audio device.");
    }
}
