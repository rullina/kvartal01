using System;
using System.Collections.Generic;

namespace Kvartal.DemoCompare.AudioView
{
    // The host translates only authoritative game events, never raw input or collision guesses.
    public enum AudioCueKind { None, Action, Contact }
    public enum AudioTone { Action, ContactDefault, ContactWood, ContactMetal }
    public enum AudioDecision { Issued, Duplicate, Paused, Busy, Unavailable, Unsupported, WrongSession, SessionFull }

    public interface IDemoAudioOutput
    {
        // Issued means a request was sent, not that the device produced audible sound.
        AudioDecision TryIssue(AudioTone tone);
        void StopVoices();
    }

    public struct AudioEventCounts
    {
        public long Received, Unique, Duplicates, WhilePaused, NoVoice, Unavailable, Unsupported,
            WrongSession, SessionFull, ActionIssued, ContactIssued, GenericContacts;
    }

    public sealed class AudioEventRouter
    {
        private readonly IDemoAudioOutput output;
        private readonly int maxEvents;
        private readonly HashSet<ulong> ids = new HashSet<ulong>();
        private ulong generation;
        private bool active, paused;
        private AudioEventCounts counts;

        public AudioEventRouter(IDemoAudioOutput output, int maxEvents = 131072)
        {
            this.output = output ?? throw new ArgumentNullException(nameof(output));
            if (maxEvents <= 0) throw new ArgumentOutOfRangeException(nameof(maxEvents));
            this.maxEvents = maxEvents;
        }

        public AudioEventCounts Counts => counts;

        public ulong BeginSession()
        {
            EndSession();
            generation = checked(generation + 1);
            counts = default;
            active = true;
            return generation;
        }

        public void EndSession()
        {
            active = false;
            paused = false;
            ids.Clear();
            output.StopVoices();
        }

        public void SetPaused(bool value)
        {
            if (!active || paused == value) return;
            paused = value;
            if (value) output.StopVoices(); // one-shots never resume late
        }

        public AudioDecision Submit(ulong session, ulong eventId, AudioCueKind kind, string material = null)
        {
            counts.Received++;
            if (!active || session != generation) { counts.WrongSession++; return AudioDecision.WrongSession; }
            if (ids.Contains(eventId)) { counts.Duplicates++; return AudioDecision.Duplicate; }
            // Fail closed instead of evicting old IDs (an evicted replay would make a second sound).
            if (ids.Count >= maxEvents) { counts.SessionFull++; return AudioDecision.SessionFull; }
            ids.Add(eventId);
            counts.Unique++;
            if (kind != AudioCueKind.Action && kind != AudioCueKind.Contact)
            { counts.Unsupported++; return AudioDecision.Unsupported; }
            if (paused) { counts.WhilePaused++; return AudioDecision.Paused; }

            AudioTone tone = AudioTone.Action;
            if (kind == AudioCueKind.Contact)
            {
                if (string.Equals(material, "wood", StringComparison.OrdinalIgnoreCase)) tone = AudioTone.ContactWood;
                else if (string.Equals(material, "metal", StringComparison.OrdinalIgnoreCase)) tone = AudioTone.ContactMetal;
                else { tone = AudioTone.ContactDefault; counts.GenericContacts++; }
            }
            AudioDecision disposition = output.TryIssue(tone);
            if (disposition == AudioDecision.Issued)
            {
                if (kind == AudioCueKind.Contact) counts.ContactIssued++;
                else counts.ActionIssued++;
            }
            else if (disposition == AudioDecision.Busy) counts.NoVoice++;
            else { counts.Unavailable++; disposition = AudioDecision.Unavailable; }
            return disposition;
        }
    }
}
