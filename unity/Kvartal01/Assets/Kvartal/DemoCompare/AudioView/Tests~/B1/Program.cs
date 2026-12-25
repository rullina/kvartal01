using System;
using Kvartal.DemoCompare.AudioView;
using Kvartal.DemoCompare.Contracts;

// Offline seam verification against the actual B1 candidate, not a runtime reference.
// One router/generation is bound to one backend instance and epoch. Never synthesize
// an action, material or event ID from a ContactEvent. Pass the shared stream's ID.
internal static class Program
{
    private sealed class Output : IDemoAudioOutput
    {
        internal int Issued;
        public AudioDecision TryIssue(AudioTone tone)
        {
            if (tone != AudioTone.ContactDefault) throw new Exception("Unexpected tone");
            Issued++;
            return AudioDecision.Issued;
        }
        public void StopVoices() { }
    }
    private static AudioDecision? Forward(AudioEventRouter router, ulong generation, int boundEpoch,
        ContactCommand cmd, Reply contactReply, ulong? stableEventId)
    {
        if (cmd.Epoch != boundEpoch || !contactReply.Ok || !contactReply.Event.HasValue ||
            !stableEventId.HasValue) return null;
        return router.Submit(generation, stableEventId.Value, AudioCueKind.Contact);
    }
    private static void Expect(bool success) { if (!success) throw new Exception("B1/D2 boundary failed."); }
    private static void Main()
    {
        var sink = new Output();
        var router = new AudioEventRouter(sink);
        ulong s = router.BeginSession();
        var cmd = new ContactCommand(0, 1, 1, new Vec3(0, 0, 0), new Vec3(0, 0, 1), 1);
        var confirmed = Reply.Hit(new ContactEvent(3)); // no point, material, or event ID
        Expect(Forward(router, s, 0, cmd, Reply.Reject(Status.Miss, "no contact"), 17) == null);
        Expect(Forward(router, s, 0, cmd, Reply.Reject(Status.Unsupported, "no capability"), 17) == null);
        Expect(Forward(router, s, 0, cmd, Reply.Accept(), 17) == null);
        Expect(Forward(router, s, 0, cmd, confirmed, null) == null);
        Expect(Forward(router, s, 0, cmd, confirmed, 17) == AudioDecision.Issued);
        Expect(Forward(router, s, 0, cmd, confirmed, 17) == AudioDecision.Duplicate);
        ulong fresh = router.BeginSession();
        Expect(Forward(router, fresh, 1, cmd, confirmed, 17) == null);
        Expect(Forward(router, s, 0, cmd, confirmed, 17) == AudioDecision.WrongSession);
        Expect(sink.Issued == 1 && router.Counts.ActionIssued == 0);
        Console.WriteLine("PASS 9 B1/D2 seam assertions (actual candidate types; offline, no backend or audio device).");
    }
}
