using System;
using System.Collections.Generic;
using Kvartal.DemoCompare.AudioView;

internal static class Program
{
    private sealed class Output : IDemoAudioOutput
    {
        internal readonly List<AudioTone> Requests = new List<AudioTone>();
        internal AudioDecision Next = AudioDecision.Issued;
        internal int Stops;
        public AudioDecision TryIssue(AudioTone tone) { Requests.Add(tone); return Next; }
        public void StopVoices() { Stops++; }
    }

    private static int checks;
    private static void Eq<T>(T expected, T actual)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new Exception($"expected {expected}, actual {actual} (check {checks + 1})");
        checks++;
    }

    private static void Main()
    {
        var output = new Output();
        var route = new AudioEventRouter(output);
        Eq(AudioDecision.WrongSession, route.Submit(0, 1, AudioCueKind.Action));
        ulong s = route.BeginSession();
        Eq(AudioDecision.Issued, route.Submit(s, 0, AudioCueKind.Action));
        Eq(1, output.Requests.Count); Eq(AudioTone.Action, output.Requests[0]);
        Eq(0L, route.Counts.ContactIssued); // action without contact
        Eq(AudioDecision.Duplicate, route.Submit(s, 0, AudioCueKind.Contact, "metal"));
        Eq(AudioDecision.Issued, route.Submit(s, 9, AudioCueKind.Contact, "novel"));
        Eq(AudioTone.ContactDefault, output.Requests[1]);
        Eq(AudioDecision.Issued, route.Submit(s, 2, AudioCueKind.Contact)); // out of order, material absent
        Eq(AudioTone.ContactDefault, output.Requests[2]);
        Eq(AudioDecision.Issued, route.Submit(s, 15, AudioCueKind.Contact, "WOOD"));
        Eq(AudioTone.ContactWood, output.Requests[3]);
        Eq(AudioDecision.Issued, route.Submit(s, 16, AudioCueKind.Contact, "metal"));
        Eq(AudioTone.ContactMetal, output.Requests[4]);
        Eq(AudioDecision.Unsupported, route.Submit(s, 19, (AudioCueKind)777));
        Eq(AudioDecision.Duplicate, route.Submit(s, 19, AudioCueKind.Action));
        route.SetPaused(true); route.SetPaused(true); Eq(2, output.Stops);
        Eq(AudioDecision.Paused, route.Submit(s, 21, AudioCueKind.Contact));
        route.SetPaused(false);
        Eq(AudioDecision.Duplicate, route.Submit(s, 21, AudioCueKind.Contact));
        output.Next = AudioDecision.Busy;
        Eq(AudioDecision.Busy, route.Submit(s, 22, AudioCueKind.Action));
        output.Next = AudioDecision.Unavailable;
        Eq(AudioDecision.Unavailable, route.Submit(s, 23, AudioCueKind.Contact));
        Eq(AudioDecision.Duplicate, route.Submit(s, 23, AudioCueKind.Contact));
        Eq(7, output.Requests.Count);
        var c = route.Counts;
        Eq(13L, c.Received); Eq(9L, c.Unique); Eq(4L, c.Duplicates); Eq(1L, c.WhilePaused);
        Eq(1L, c.NoVoice); Eq(1L, c.Unavailable); Eq(1L, c.Unsupported); Eq(1L, c.ActionIssued);
        Eq(4L, c.ContactIssued); Eq(3L, c.GenericContacts);
        route.EndSession(); Eq(AudioDecision.WrongSession, route.Submit(s, 99, AudioCueKind.Action));
        ulong s2 = route.BeginSession(); Eq(false, s == s2);
        Eq(AudioDecision.WrongSession, route.Submit(s, 100, AudioCueKind.Action));
        output.Next = AudioDecision.Issued;
        Eq(AudioDecision.Issued, route.Submit(s2, 0, AudioCueKind.Action));
        Eq(1L, route.Counts.WrongSession); Eq(1L, route.Counts.Unique);
        var bounded = new AudioEventRouter(output, 2); ulong b = bounded.BeginSession();
        Eq(AudioDecision.Issued, bounded.Submit(b, 1, AudioCueKind.Action));
        Eq(AudioDecision.Issued, bounded.Submit(b, 2, AudioCueKind.Action));
        Eq(AudioDecision.SessionFull, bounded.Submit(b, 3, AudioCueKind.Action));
        Eq(AudioDecision.Duplicate, bounded.Submit(b, 1, AudioCueKind.Action));
        Eq(1L, bounded.Counts.SessionFull);
        foreach (AudioTone cue in Enum.GetValues(typeof(AudioTone)))
        {
            var pcm = DemoCueSignal.Render(cue);
            Eq(0f, pcm[0]); Eq(0f, pcm[pcm.Length - 1]);
            Eq(true, Array.TrueForAll(pcm, sample => !float.IsNaN(sample) && Math.Abs(sample) < 1));
            Eq(true, Array.Exists(pcm, sample => Math.Abs(sample) > 0.1));
        }
        Console.WriteLine($"PASS {checks} assertions (C# routing and synthesized PCM; not audio output)");
    }
}
